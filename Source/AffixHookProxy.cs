using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace SmithMod
{
    /// <summary>
    /// **SmithMod 侧的适配器**：反射调用附属 mod（`SmithModAffix`）的约定类型
    /// `SmithModAffix.Api.AffixHook`，把"词缀系统"当作可选能力来用。
    ///
    /// ⚠️⚠️ 为什么必须走反射：SmithMod 的实现 dll 是**版本化命名**（`SmithMod.v1.4.X.dll`），
    ///     两边无法互相编译期引用 ⇒ 约定"附属 mod 提供公开静态类、SmithMod 反射查找"。
    ///
    /// ⭐ 关键行为（对应验收项"**停用附属 mod 时 SmithMod 本体功能正常**"）：
    ///     附属 mod 不在位 / 任一方法解析失败 ⇒ **一律安全回退**
    ///     （`IsEnabled`→false、`TryGenerateModifier`→null、`ShouldMarkName`→false、前缀→null）
    ///     ⇒ SmithMod 自动回到"没有词缀"的原生行为，**不崩、不刷屏**。
    ///
    /// ⚠️ 性能：这些方法会被**锻造/命名/界面刷新**调用（非每帧），且全部走**缓存好的 `MethodInfo.Invoke`**。
    ///     解析成功后的结果是缓存的；只有"还没找到"时才会重新遍历程序集（并只打一条日志）。
    /// </summary>
    internal static class AffixHookProxy
    {
        /// <summary>约定类型的全名（**双方契约，改动必须两边同步**）</summary>
        private const string HookTypeName = "SmithModAffix.Api.AffixHook";

        private static bool _resolved;
        private static bool _loggedMissing;
        private static Type _hookType;
        private static MethodInfo _mIsEnabled, _mTryGenerate, _mShouldMarkName, _mBuildPrefix, _mBindPendingItem;
        private static MethodInfo _mIsLegendaryEnabled, _mIsLegendaryActive, _mIsFeatureAvailable;
        private static MethodInfo _mToggleLegendary, _mResetOnScreenOpen, _mResetLegendary;

        // ── ⚠️⚠️ 「没有附属 mod 就严重卡顿」的修复（2026-09-25 实测）────────────────────────
        //
        //  现象：**只装 SmithMod、不装/禁用 SmithModAffix** 时严重卡顿，切换武器种类会卡住数秒。
        //  根因：`Resolve()` 失败时 `_resolved` 保持 false ⇒ **每次调用都要重来一遍**，
        //        而它下调用的 `AccessTools.TypeByName` 会**遍历所有已加载程序集的所有类型**；
        //        偏偏本类的代理方法被 `WeaponDesignVMMixin` 的 **3 个 DataSource 属性**
        //        （`IsLegendaryMode` / `LegendaryToggleText` / `IsLegendaryToggleVisible`）**每帧**查询
        //        （它们直接绑在铁匠铺预制体上：`IsSelected=` / `Text=` / `IsVisible=`）
        //        ⇒ 没有附属 mod 时 = **每帧 3 次全程序集类型扫描**；切换武器种类要重建整套设计界面
        //        （属性刷新次数暴增）⇒ 直接卡死数秒。
        //
        //  修法（三层，都是"让失败路径也廉价"）：
        //   ① **廉价预检**：先只看「附属 mod 的实现程序集在不在」（按程序集名，每 `AssemblyCheckIntervalMs`
        //      才真正枚举一次程序集并缓存）⇒ 不在位就直接返回，**绝不去扫类型**；
        //   ② 预检通过（程序集在）才走昂贵的 `TypeByName` ⇒ 正常情况仍是一瞬间就接上；
        //   ③ **负缓存**：程序集在但约定类型对不上（版本不匹配 / 还没加载完）时，`TypeRetryIntervalMs`
        //      内不重复扫；`_resolved` 仍保持 false ⇒ 之后照样能自动接上。
        private const string AffixAssemblyNamePrefix = "SmithModAffix";
        private const int AssemblyCheckIntervalMs = 500;
        private const int TypeRetryIntervalMs = 10000;

        private static bool _affixAssemblySeen;
        private static int _assemblyCheckTick;
        private static int _typeRetryTick;

        /// <summary>附属 mod 是否在位且已解析出全部入口</summary>
        public static bool IsAvailable
        {
            get { Resolve(); return _hookType != null; }
        }

        /// <summary>
        /// 附属 mod 的**实现程序集**是否已加载（廉价预检；每 `AssemblyCheckIntervalMs` 才真正枚举一次）。
        /// ⚠️ 只认**以 `SmithModAffix` 开头**且**不含 `ModuleLoader`** 的程序集：
        ///   实现 dll 是 `SmithModAffix.v1.4.8.dll`；而 loader 那份叫
        ///   `Bannerlord.ModuleLoader.SmithModAffix`（**不含**我们的类型，必须排除）。
        /// </summary>
        private static bool IsAffixAssemblyLoaded()
        {
            if (_affixAssemblySeen) return true;
            int now = Environment.TickCount;
            int elapsed = now - _assemblyCheckTick;
            if (_assemblyCheckTick != 0 && elapsed >= 0 && elapsed < AssemblyCheckIntervalMs) return false;
            _assemblyCheckTick = now == 0 ? 1 : now;
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    try
                    {
                        AssemblyName an = asms[i].GetName();
                        string n = an != null ? an.Name : null;
                        if (string.IsNullOrEmpty(n)) continue;
                        if (n.StartsWith(AffixAssemblyNamePrefix, StringComparison.Ordinal)
                            && n.IndexOf("ModuleLoader", StringComparison.Ordinal) < 0)
                        {
                            _affixAssemblySeen = true;
                            return true;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// 解析约定类型（成功一次即永久缓存）。
        /// ⚠️ 失败路径**也必须廉价**：附属 mod 不在位时每次调用只做一次"程序集名预检"就走，
        ///    **绝不重复扫全程序集的类型**（这就是"没有附属 mod 时卡顿"的修复，见上方长注释）。
        /// </summary>
        private static void Resolve()
        {
            if (_resolved) return;

            // ① 廉价预检：附属 mod 压根不在位 ⇒ 直接返回
            if (!IsAffixAssemblyLoaded())
            {
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    DebugLog.Warn("[SmithMod][词缀桥] 附属 mod（SmithModAffix）不在位 ⇒ 词缀功能不可用"
                        + "（SmithMod 本体功能不受影响；若想用词缀，请安装并启用 SmithModAffix）");
                }
                return;
            }

            // ③ 负缓存：程序集在但类型对不上时，10 秒内不重复扫
            int now = Environment.TickCount;
            int elapsed = now - _typeRetryTick;
            if (_typeRetryTick != 0 && elapsed >= 0 && elapsed < TypeRetryIntervalMs) return;
            _typeRetryTick = now == 0 ? 1 : now;

            try
            {
                // ⚠️ 不能用 `Type.GetType(全名, 程序集名)`：附属 mod 的实现 dll 名带版本号
                //    （`SmithModAffix.v1.4.X.dll`）⇒ 硬编码版本会在换版本后失效。
                //    `AccessTools.TypeByName` 会遍历所有已加载程序集 ⇒ 版本无关。
                Type t = AccessTools.TypeByName(HookTypeName);
                if (t == null)
                {
                    if (!_loggedMissing)
                    {
                        _loggedMissing = true;
                        DebugLog.Warn($"[SmithMod][词缀桥] 已找到 SmithModAffix 程序集，但里面没有约定类型 {HookTypeName}"
                            + " ⇒ 词缀功能不可用；请确认 **SmithModAffix 与本 mod 版本匹配**");
                    }
                    return;   // 不置 _resolved ⇒ 之后仍会重试（但受上面的负缓存节流）
                }

                const BindingFlags SF = BindingFlags.Static | BindingFlags.Public;
                _mIsEnabled = t.GetMethod("IsEnabled", SF);
                _mTryGenerate = t.GetMethod("TryGenerateModifier", SF);
                _mShouldMarkName = t.GetMethod("ShouldMarkName", SF);
                _mBuildPrefix = t.GetMethod("BuildAffixPrefix", SF);
                _mBindPendingItem = t.GetMethod("BindPendingItem", SF);
                _mIsLegendaryEnabled = t.GetMethod("IsLegendaryEnabled", SF);
                _mIsLegendaryActive = t.GetMethod("IsLegendaryActive", SF);
                _mIsFeatureAvailable = t.GetMethod("IsFeatureAvailable", SF);
                _mToggleLegendary = t.GetMethod("ToggleLegendary", SF);
                _mResetOnScreenOpen = t.GetMethod("ResetLegendaryOnScreenOpen", SF);
                _mResetLegendary = t.GetMethod("ResetLegendary", SF);

                _hookType = t;
                _resolved = true;
                DebugLog.Info($"[SmithMod][词缀桥] 已接入附属 mod 的词缀系统（{HookTypeName}）");
            }
            catch (Exception ex)
            {
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    DebugLog.Error("[SmithMod][词缀桥] 解析约定类型异常（词缀功能将不可用）", ex);
                }
            }
        }

        // ── 词缀核心 ──────────────────────────────────────────────

        /// <summary>词缀系统是否启用（附属 mod 不在位 ⇒ false）</summary>
        public static bool IsEnabled()
        {
            return InvokeBool(_mIsEnabled, null);
        }

        /// <summary>为一件新锻出的武器生成词缀 modifier（不可用 ⇒ null ⇒ 回退原生品质）</summary>
        public static ItemModifier TryGenerateModifier(WeaponDesign weaponDesign, Hero weaponsmith)
        {
            Resolve();
            if (_mTryGenerate == null) return null;
            try
            {
                return _mTryGenerate.Invoke(null, new object[] { weaponDesign, weaponsmith }) as ItemModifier;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] TryGenerateModifier 调用异常（本件回退原生）", ex);
                return null;
            }
        }

        /// <summary>命名链是否要加词缀前缀（不可用 ⇒ false ⇒ 名字保持原生）</summary>
        public static bool ShouldMarkName()
        {
            return InvokeBool(_mShouldMarkName, null);
        }

        /// <summary>
        /// 这个物品是不是**附属 mod 运行时自建的独立实例**（装备制作候选池必须跳过它们）。
        ///
        /// ⚠️ 这里**不走反射**、直接按 id 前缀判断：前缀 `smithmod_equipcraft_` 是两边共同遵守的约定
        ///    （附属 mod 的 `AffixIndependentItemFactory.IdPrefix`），而"前缀判断"正是这条判据的本质。
        ///    好处：候选池过滤在**装备制作界面刷新时**会被调用，省掉一次反射 + 一次跨程序集调用。
        /// ⚠️ 若将来改了 IdPrefix，**两边必须同时改**（这也是契约的一部分）。
        /// </summary>
        public static bool IsOurRuntimeItem(ItemObject item)
        {
            if (item == null || string.IsNullOrEmpty(item.StringId)) return false;
            return item.StringId.StartsWith(OurRuntimeItemIdPrefix, StringComparison.Ordinal);
        }

        /// <summary>附属 mod 自建独立实例的 id 前缀（**双方契约**，与那边 `IdPrefix` 保持一致）</summary>
        private const string OurRuntimeItemIdPrefix = "smithmod_equipcraft_";

        /// <summary>
        /// **把"本件待绑定词缀"落到物品上**（2026-09-25 新增，**批量锻造路径专用**）。
        ///
        /// ⚠️ 为什么批量路径必须显式调它：锻造武器**唯一**的绑定点是 `ItemObject.SetCraftedWeaponName` 上的
        ///    注解补丁（`AffixPatches.ItemObject_SetCraftedWeaponName_Affix`），而**批量路径自己写物品名、
        ///    不经过那个方法**（见 `WeaponDesignVMMixin.WriteItemName` 的注释）⇒ 解除"传奇模式不能批量"的
        ///    限制后必须补这一刀，否则批量产出的是"有名字、有 modifier、但**没有词缀记录**"的装备
        ///    （面板无括号、数值不乘算、读档也救不回来 —— 2026-09-24 那把坏掉的双手斧正是这个成因）。
        ///
        /// 不可用 / 调用异常 ⇒ false（调用方按"未绑定"处理并留日志）。
        /// </summary>
        public static bool BindPendingItem(ItemObject item)
        {
            Resolve();
            if (_mBindPendingItem == null || item == null) return false;
            try
            {
                object r = _mBindPendingItem.Invoke(null, new object[] { item });
                return r is bool && (bool)r;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] BindPendingItem 调用异常（本件将没有词缀记录）", ex);
                return false;
            }
        }

        /// <summary>取特化前缀（不可用 ⇒ null ⇒ 不加前缀）</summary>
        public static string BuildAffixPrefix(int score)
        {
            Resolve();
            if (_mBuildPrefix == null) return null;
            try
            {
                return _mBuildPrefix.Invoke(null, new object[] { score }) as string;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] BuildAffixPrefix 调用异常（不加前缀）", ex);
                return null;
            }
        }

        // ── 传奇锻造模式（界面壳在 SmithMod，状态真源在附属 mod）──────

        public static bool IsLegendaryEnabled()
        {
            return InvokeBool(_mIsLegendaryEnabled, null);
        }

        public static bool IsLegendaryActive()
        {
            return InvokeBool(_mIsLegendaryActive, null);
        }

        public static bool IsFeatureAvailable()
        {
            return InvokeBool(_mIsFeatureAvailable, null);
        }

        public static void ToggleLegendary()
        {
            InvokeVoid(_mToggleLegendary, null, "ToggleLegendary");
        }

        public static void ResetLegendaryOnScreenOpen()
        {
            InvokeVoid(_mResetOnScreenOpen, null, "ResetLegendaryOnScreenOpen");
        }

        public static void ResetLegendary(string reason)
        {
            InvokeVoid(_mResetLegendary, null, "ResetLegendary");
        }

        // ── 内部小工具（统一处理"未解析/异常"两类失败）──────────────

        private static bool InvokeBool(MethodInfo mi, MethodInfo unused)
        {
            Resolve();
            if (mi == null) return false;
            try
            {
                object r = mi.Invoke(null, null);
                return r is bool && (bool)r;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] " + mi.Name + " 调用异常（按 false 处理）", ex);
                return false;
            }
        }

        private static void InvokeVoid(MethodInfo mi, MethodInfo unused, string name)
        {
            Resolve();
            if (mi == null) return;
            try
            {
                object[] args = name == "ResetLegendary" ? new object[] { "SmithMod 侧调用" } : null;
                mi.Invoke(null, args);
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][词缀桥] " + name + " 调用异常", ex);
            }
        }
    }
}
