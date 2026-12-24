using System;
using TaleWorlds.Library;

namespace SmithMod
{
    /// <summary>
    /// 统一日志门面（开发者选项总入口）。
    ///
    /// 分级约定：
    /// - Error ：「永远输出」，不受任何开关影响 —— 保证出了问题时日志里一定有据可查。
    /// - Warn  ：同上，永远输出（降级/兜底/被阻断等值得注意但不致命的情况）。
    /// - Info  ：状态级日志（面板打开、缓存初始化、流程关键节点），受「调试日志总开关」+ 分类子开关控制。
    /// - Trace ：流程级日志（选中状态、每一步判定），受总开关 + 分类子开关 + 「高频 Trace 日志」控制。
    ///
    /// 分类开关：
    /// - UiTrace  ：界面交互诊断（各 Mixin 的流程日志）
    /// - Verbose  ：高频 Trace（每次刷新/循环级）
    /// - Prompt   ：游戏内调试提示横幅（**不**受总开关控制，由「游戏内调试提示」单独控制）
    ///
    /// 安全：任何读取设置的行为都包在 try/catch 里；设置实例尚未就绪时按“关闭”处理并缓存，
    /// 不会因为读设置而抛异常影响主流程。
    /// </summary>
    public static class DebugLog
    {
        // ---------- 设置读取（带缓存，避免热路径反复反射取值） ----------

        private static bool _settingsResolved;
        private static bool _master;
        private static bool _uiTrace;
        private static bool _verbose;
        private static bool _dumpXml;
        private static bool _gameMessages = true;

        private static void Resolve()
        {
            if (_settingsResolved) return;
            try
            {
                SmithModSettings s = SmithModSettings.Instance;
                if (s == null) return;   // 尚未就绪，下次再试
                _master = s.DebugLogMaster;
                _uiTrace = s.DebugLogUiTrace;
                _verbose = s.DebugLogVerbose;
                _dumpXml = s.DebugDumpPrefabXml;
                _gameMessages = s.GameDebugMessages;
                _settingsResolved = true;
            }
            catch
            {
                // 读取失败：保持默认（全关），不缓存，下次调用再试
            }
        }

        /// <summary>设置变更后调用，让下次读取重新取值。</summary>
        public static void InvalidateCache()
        {
            _settingsResolved = false;
        }

        // ---------- 门控判定 ----------

        /// <summary>调试日志总开关（只影响日志输出，不影响任何功能）。</summary>
        public static bool MasterEnabled
        {
            get { Resolve(); return _master; }
        }



        /// <summary>界面交互诊断输出是否开启。</summary>
        public static bool UiTraceEnabled
        {
            get { Resolve(); return _master && _uiTrace; }
        }

        /// <summary>高频 Trace 是否开启（需总开关 + 界面交互 + 高频三项同时开）。</summary>
        public static bool VerboseEnabled
        {
            get { Resolve(); return _master && _uiTrace && _verbose; }
        }

        /// <summary>是否导出 Prefab XML（该项独立，不受总开关控制）。</summary>
        public static bool DumpPrefabXmlEnabled
        {
            get { Resolve(); return _dumpXml; }
        }

        /// <summary>是否显示游戏内调试提示横幅（该项独立，不受总开关控制，默认开）。</summary>
        public static bool GameMessagesEnabled
        {
            get { Resolve(); return _gameMessages; }
        }

        // ---------- 日志输出 API ----------

        /// <summary>Error 级：永远输出（不受任何开关控制）。</summary>
        public static void Error(string message)
        {
            try { SmithModLogFile.WriteError("[SmithMod][错误] " + message); }
            catch { }
        }

        /// <summary>Error 级：带异常链的完整输出（消息 + 堆栈 + 内部异常），永远输出。</summary>
        public static void Error(string message, Exception ex)
        {
            try
            {
                if (ex == null)
                {
                    Error(message);
                    return;
                }
                SmithModLogFile.WriteError("[SmithMod][错误] " + message + ": " + ex.Message);
                SmithModLogFile.WriteError("[SmithMod][错误] 异常堆栈: " + ex.StackTrace);
                if (ex.InnerException != null)
                {
                    SmithModLogFile.WriteError("[SmithMod][错误] 内部异常: " + ex.InnerException.Message);
                    SmithModLogFile.WriteError("[SmithMod][错误] 内部异常堆栈: " + ex.InnerException.StackTrace);
                }
            }
            catch { }
        }

        /// <summary>Warn 级：永远输出（降级、兜底、被阻断等）。</summary>
        public static void Warn(string message)
        {
            try { SmithModLogFile.WriteWarn("[SmithMod][警告] " + message); }
            catch { }
        }

        /// <summary>Info 级：受「调试日志总开关」+ 对应分类开关控制。</summary>
        public static void Info(string message)
        {
            if (!UiTraceEnabled) return;
            try { SmithModLogFile.WriteTrace(message); }
            catch { }
        }



        /// <summary>Trace 级：流程细节，受总开关 + 界面交互诊断控制。</summary>
        public static void Trace(string message)
        {
            if (!UiTraceEnabled) return;
            try { SmithModLogFile.WriteTrace(message); }
            catch { }
        }

        /// <summary>Trace 级（高频）：额外要求「高频 Trace 日志」打开，避免刷屏。</summary>
        public static void TraceVerbose(string message)
        {
            if (!VerboseEnabled) return;
            try { SmithModLogFile.WriteTrace(message); }
            catch { }
        }

        /// <summary>
        /// 生命周期摘要：**只写运行日志**（模组开始加载 / 会话启动 / 卸载等约十行，排错价值高）。
        /// 默认输出、不受开发者选项开关影响，但**不进局内日志消息** —— 避免进游戏时在屏幕上刷一堆。
        /// </summary>
        public static void RuntimeOnly(string message)
        {
            try { SmithModLogFile.WriteInfo("[SmithMod][摘要] " + message); }
            catch { }
        }

        /// <summary>
        /// 给玩家看的进度提示：**同时写运行日志与局内日志消息**。
        /// 适用于"玩家需要知道过程进度"的场景（当前仅：游戏内切换语言后的提示）。
        /// 不要用它写排错信息 —— 那类请用 RuntimeOnly。
        /// </summary>
        public static void Summary(string message)
        {
            RuntimeOnly(message);
            try
            {
                // 局内日志消息用项目统一的成功绿（与其它功能反馈一致）
                InformationManager.DisplayMessage(new InformationMessage(message, Color.FromUint(0xFF00C853)));
            }
            catch { }
        }

        /// <summary>
        /// 游戏内调试提示横幅（橙色）。由「游戏内调试提示」开关控制，默认开；不受总开关影响。
        /// 正常的功能反馈提示（绿色成功/红色失败）请继续用 InformationManager 直接显示，不要走这里。
        /// </summary>
        public static void GameMessage(string message)
        {
            if (!GameMessagesEnabled) return;
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(message, Color.FromUint(0xFFFF9800)));
            }
            catch { }
        }

        /// <summary>游戏内调试提示横幅的开/关（供调用方在构造提示前做短路，避免无谓的字符串拼接）。</summary>
        public static bool GameMessageEnabled
        {
            get { return GameMessagesEnabled; }
        }
    }
}
