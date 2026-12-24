using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SmithMod
{
    /// <summary>
    /// 进程级 **Trace 转发器（安全版）** —— 把 .NET `Trace` 的输出转写进游戏运行日志
    /// （`logs\rgl_log_&lt;pid&gt;.txt`），让"**装了却静默失败**"这类问题变成可诊断。
    ///
    /// 【为什么需要它（2026-10-07 玩家日志实证）】
    ///   Bannerlord.ModuleLoader 的 `LoaderHelper` 用 `Trace.TraceError/TraceInformation` 报错，
    ///   而 **`Trace` 默认没有任何 listener ⇒ 输出只走 OutputDebugString、不落 rgl_log**。
    ///   实测：某玩家启用了 MountMod，引擎加载了它的加载器 dll（`Assembly load result: SUCCESS`），
    ///   但**整份日志里没有一行 MountMod** —— 因为 `LoaderHelper` 的**每一条失败路径都是
    ///   `Trace.TraceError(...) + yield break`**（共 5 条：「Assembly directory does not exists!」/
    ///   「No implementations found.」/「Failed to get Game version!」/「No compatible implementations were found!」/
    ///   「implementationFile == null」），**既不抛异常、也不留痕** ⇒ 游戏照常跑、日志一片安静。
    ///   挂上本转发器后，这些行会出现在 rgl_log 里（`Loading implementation X for game Y` 也会一起落盘，
    ///   能直接看出加载器到底选了哪个版本 dll）。
    ///
    /// 【⭐⭐ 为什么不覆写 `Fail` —— 这是本项目踩过的坑，别改回去】
    ///   `MountMod` 早先那版转发器覆写了 `TraceListener.Fail` 且**不调用 base**，
    ///   结果**吞掉了原版与其它 mod 的断言**：原版在异常状态下会靠断言中断/回退某些流程，
    ///   断言被吞 ⇒ 流程照常继续、状态停在错误结果上 ⇒ 玩家实测「人物模型折叠」从偶发**变成常驻**
    ///   （`MountMod_C#\内部经验记录` / `内部开发规范` 有完整记录）。
    ///   ⇒ 本实现**只覆写 `Write` / `WriteLine`**：
    ///     · `Trace.TraceError` / `TraceWarning` / `TraceInformation` 走的正是 `WriteHeader` + `WriteLine`
    ///       ⇒ **不碰 `Fail` 也能拿到加载器的全部报错**；
    ///     · 不覆写 `Fail` = **完全不改变断言行为** ⇒ 零副作用。
    ///   ⛔ 另：**不要**想在 `Fail` 里"顺手记一行"——那正是上面那次事故的形态。
    ///
    /// 【三条自我保护】
    ///   ① **进程级唯一**：用 `AppDomain` 数据当跨程序集判据（本项目是"一包多版本"，
    ///      静态 bool 只能挡住同一程序集内的重复；不同版本的 dll 是**两个程序集**、静态字段互不可见）。
    ///      多个自家 mod 都调用 `TryInstall` 时，**谁先到谁挂**（最早加载的那个最合适——
    ///      因为 `Trace` 是进程级的，先挂的能捕获**之后**所有加载器/子系统的报错）。
    ///   ② **去重**：同一条文本只写一次（引擎某些子系统会重复 Trace）。
    ///   ③ **硬上限**：整场最多写 <see cref="MaxLines"/> 行，超了补一行说明就闭麦
    ///      （防某个子系统刷屏把 rgl_log 撑爆）。
    ///
    /// 【挂在哪】各 mod 的 `OnSubModuleLoad` **一次性守卫之后、最靠前的位置**（越早越能兜住后面的加载器）。
    ///   调用形态：`TraceRelay.TryInstall(msg =&gt; LogInfo(msg));`（sink 用各 mod 自己"永远输出"的日志入口）。
    /// </summary>
    internal sealed class TraceRelay : TraceListener
    {
        /// <summary>进程级认领键（跨程序集共享；值 = 认领者名字，便于日志归因）。</summary>
        private const string ClaimKey = "DSH.TraceRelay.Owner";

        /// <summary>整场最多转写多少行（去重后计数）。</summary>
        private const int MaxLines = 400;

        private static readonly HashSet<string> SeenLines = new HashSet<string>();

        private static Action<string> _sink;
        private static int _written;
        private static bool _cappedNotified;

        /// <summary>
        /// 尝试挂载。**可以重复调用**：同一进程里只有第一个调用者能挂上，其余直接返回。
        /// ⚠️ 全程 try-catch：日志/转发绝不把加载流程带崩。
        /// </summary>
        public static void TryInstall(Action<string> sink)
        {
            try
            {
                if (sink == null) return;

                object owner = null;
                try { owner = AppDomain.CurrentDomain.GetData(ClaimKey); }
                catch { /* AppDomain 出问题就当作没被认领 */ }

                if (owner != null)
                {
                    // 已经被别的自家 mod 挂了 ⇒ 让位，但**留一句**（否则"没挂"与"让位"同形）
                    try { sink("[TraceRelay] 本进程已有转发器（认领者 = " + owner + "）⇒ 本 mod 让位"); }
                    catch { }
                    return;
                }

                try { AppDomain.CurrentDomain.SetData(ClaimKey, "SmithMod"); }
                catch { /* 写不进去就退化成"可能被挂两次"，可接受 */ }

                _sink = sink;
                Trace.Listeners.Add(new TraceRelay { Name = "DSH.TraceRelay" });

                sink("[TraceRelay] 已挂载（本进程之后所有 Trace 输出都会转写到这里；上限 " + MaxLines + " 行，去重）");
            }
            catch (Exception ex)
            {
                try { if (sink != null) sink("[TraceRelay] 挂载失败：" + ex.GetType().Name + "：" + ex.Message); }
                catch { }
            }
        }

        public override void Write(string message)
        {
            Emit(message);
        }

        public override void WriteLine(string message)
        {
            Emit(message);
        }

        // ⛔ 刻意**不覆写** Fail / Fail(string,string) —— 见类注释「为什么不覆写 Fail」。

        private static void Emit(string message)
        {
            try
            {
                if (string.IsNullOrEmpty(message)) return;

                string line = message.Trim();
                if (line.Length == 0) return;

                if (_written >= MaxLines)
                {
                    if (!_cappedNotified)
                    {
                        _cappedNotified = true;
                        Action<string> sink0 = _sink;
                        if (sink0 != null) sink0("[TraceRelay] 已达上限 " + MaxLines + " 行，后续不再转写");
                    }
                    return;
                }

                if (!SeenLines.Add(line)) return;   // 去重：同一条只写一次

                _written++;

                Action<string> sink = _sink;
                if (sink != null) sink("[TraceRelay] " + line);
            }
            catch
            {
                // Trace 转发绝不能影响主流程
            }
        }
    }
}
