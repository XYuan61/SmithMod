using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using Bannerlord.UIExtenderEx;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using SmithMod.Managers;
using SmithMod.GUI.Mixins;

namespace SmithMod
{
    /// <summary>
    /// SmithMod 模组主入口类
    /// 管理模组全生命周期，负责 Harmony 补丁、UI 扩展与存档系统的初始化、资源清理
    /// 适配《骑马与砍杀2：霸主》v1.4.6 正式版 API
    /// </summary>
    public class SmithModSubModule : MBSubModuleBase
    {
        #region 常量与静态属性
        /// <summary>
        /// Harmony 补丁唯一所有者ID，反向域名格式避免冲突
        /// </summary>
        public const string ModUniqueId = "com.smithmod.core";

        /// <summary>
        /// 模组模块名称，必须与 SubModule.xml 中 <Id value="SmithMod" /> 完全一致
        /// 用于UI扩展器注册与日志输出
        /// </summary>
        public const string ModName = "SmithMod";

        /// <summary>
        /// 模组版本号，用于日志追踪与问题排查
        /// </summary>
        public const string ModVersion = "1.5.1";

        /// <summary>
        /// Harmony 全局实例，供所有补丁类统一使用
        /// </summary>
        public static Harmony HarmonyInstance { get; private set; }

        /// <summary>
        /// 模组主入口单例，全局唯一访问点
        /// </summary>
        public static SmithModSubModule Instance { get; private set; }

        /// <summary>
        /// 模组是否已成功完成加载
        /// 业务类可通过此字段判断模组状态，避免空引用
        /// </summary>
        public static bool IsLoaded { get; private set; }
        /// <summary>缓存的 SmithingModel 字段信息（整个进程只反射查找一次）</summary>
        private static FieldInfo _smithingModelField;
        /// <summary>上一次已完成替换的 GameModels 实例；新游戏/读档会产生新实例，据此重新替换</summary>
        private static GameModels _replacedModelsRef;
        #endregion

        #region 实例字段
        /// <summary>
        /// UI 扩展器实例，管理 Mixin、Prefab 扩展等 UI 注入逻辑
        /// </summary>
        private UIExtender _uiExtender;
        #endregion

        #region 核心生命周期
        /// <summary>
        /// 模组加载阶段触发，执行核心系统初始化
        /// 此时游戏核心程序集已加载，但游戏会话尚未启动
        /// </summary>
        /// <summary>
        /// 一次性初始化守卫。
        /// ⚠️ Bannerlord.ModuleLoader 的 SubModule 在 OnServiceRegistration 与 OnSubModuleLoad
        /// 两个阶段都会展开实现（OnServiceRegistration 侧没有去重），所以本方法可能被调用多次。
        /// 任何"只该做一次"的初始化都必须放在本守卫之后 —— 否则第二次执行时
        /// UIExtender.Register 被拒（不抛异常、只留 _runtime == null）⇒ Enable() ⇒ MessageUtils.Fail
        /// ⇒ Trace.Fail ⇒ Debugger.Break ⇒ 游戏崩溃（2026-09-18 事故，详见 内部经验记录）。
        /// </summary>
        private static bool _oneTimeInitDone;

        /// <summary>进程级"主份"标记键（跨程序集共享 ⇒ 静态字段挡不住两个程序集各来一份）。</summary>
        private const string PrimaryGuardKey = "SmithMod.PrimaryInstanceOwner";

        /// <summary>本程序集的主份实例（⚠️ 必须按**实例**判身份：单靠 static bool 挡不住同程序集 new 出的第二个实例）。</summary>
        private static object _primaryOwner;

        /// <summary>本实例是不是主份（回调与卸载一律用它判，不用 static bool）。</summary>
        private bool IsPrimaryHere { get { return ReferenceEquals(_primaryOwner, this); } }

        /// <summary>
        /// 认领主份 —— 先到先得。把**入口实例**存进 AppDomain 当令牌：同一实例重入
        /// （ModuleLoader 把本实例展开多次）仍算主份；另一个程序集来抢 ⇒ 让位。
        /// ⚠️ 兜底必须是 true：AppDomain 万一出问题，宁可两份都跑，也绝不能两份都不干活（mod 全废）。
        /// </summary>
        private bool ClaimPrimary()
        {
            try
            {
                // ⚠️ 认领必须**原子**：锁要用跨程序集共享的对象（各 dll 自己的 static lock 互相不认），
                //    这里锁 AppDomain 域对象本身；否则两个程序集可能同时读到空键、各自认领成功。
                lock (AppDomain.CurrentDomain)
                {
                    object owner = AppDomain.CurrentDomain.GetData(PrimaryGuardKey);
                    if (owner != null) return ReferenceEquals(owner, this);
                    AppDomain.CurrentDomain.SetData(PrimaryGuardKey, this);
                    return true;
                }
            }
            catch { return true; }
        }

        /// <summary>
        /// 已处理过的 GameStarter 引用。OnGameStart 每次开战役/读档都要执行（不能用"只做一次"的守卫），
        /// 这里只挡"同一次会话被重复展开"。
        /// </summary>
        private static object _lastGameStarter;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            // 【日志出口】本次运行清空重建（幂等；必须在任何一行日志之前）
            SmithModLogFile.Init();

            // 【诊断】本份程序集（loader 双加载排查的唯一判据；副份也要打）
            string asmLocation = "?";
            try { asmLocation = GetType().Assembly.Location; } catch { }
            LogInfo("OnSubModuleLoad：本份程序集 = " + asmLocation);

            // ⚠️ 幂等守卫：同程序集内重复展开（放最前，且**不碰任何状态** —— 重入时把 IsLoaded 捋回 false 会让模组永久报废）
            if (_oneTimeInitDone)
            {
                LogInfo("OnSubModuleLoad 被重复调用，跳过一次性初始化（ModuleLoader 多次展开）");
                return;
            }
            _oneTimeInitDone = true;

            // 【进程级】跨程序集"主份"判据 —— 静态字段看不见另一个程序集
            if (!ClaimPrimary())
            {
                // ⚠️ 让位必须留**永远可见**的日志：否则"没跑"与"跑了没用"在日志里同形
                DebugLog.Warn("[入口] 本份不是主份（另一程序集已接管）⇒ 整体让位：不挂补丁、不替换模型、不注册 UI｜本份程序集 = " + asmLocation);
                return;
            }
            _primaryOwner = this;

            // 确认是主份之后才写实例状态
            Instance = this;
            IsLoaded = false;

            // CrashDiag 2026-10-13: install global managed-exception hook + ownership verdict.
            //   Position matters: AFTER the idempotent guard (no double install), and as EARLY as possible.
            //   Only captures MANAGED (C#) exceptions; native (C++) crashes have no managed stack (dump only).
            //   Pass null -> auto-resolves to <this dll>/../../logs/ (= Modules\<Mod>\logs\).
            SmithModCrashDiag.Install(null);
            SmithModNativeCrashGuard.Install(null);

            // ⭐ 2026-10-13 新增：崩溃诊断（全局托管异常钩子 + 归属判定）


            // ⭐ 最早时机挂 Trace 转发器（2026-10-07 玩家日志实证后加）：
            //   Bannerlord.ModuleLoader 的失败路径全是 `Trace.TraceError + yield break`（不抛异常、默认无 listener
            //   ⇒ 不落 rgl_log），本 mod 是自家 mod 里**最先加载**的那个 ⇒ 挂在这里能捕获**之后**所有加载器
            //   （含 MountMod 那次"启用了却零日志"）的报错。细节与"绝不覆写 Fail"的原因见 TraceRelay.cs。
            TraceRelay.TryInstall(LogInfo);

            // 界面语言**不在这里判定**：OnSubModuleLoad 时 BannerlordConfig 还没读入配置文件，
            // 实测启动瞬间会报 English、约 1.5 秒后才变成真实的游戏语言 ⇒ 判定只在 OnGameStart + tick（战役内）。

            // 获取当前MOD的根目录路径
            // 初始化配方管理器（全局只执行一次，内部自动完成路径计算 + 配方加载）
            RecipeManager.Initialize();


            LogInfo("===== 模组开始加载 =====");

            // Prefab XML 导出：改为受「开发者选项 → 导出 Prefab XML（Dumps）」控制，默认关闭
            // （此前是硬编码 true，会持续往 模组目录/Dumps/ 写文件）
            try
            {
                bool dumpXml = false;
                try { dumpXml = DebugLog.DumpPrefabXmlEnabled; } catch { }
                if (dumpXml)
                {
                    var settings = UIExtenderExSettings.Instance;
                    settings.DumpXML = true;
                    LogInfo("已开启 Prefab XML 导出调试模式（Dumps 目录）");
                }
                else
                {
                    LogInfo("Prefab XML 导出未开启（开发者选项未启用）");
                }
            }
            catch (Exception ex)
            {
                LogError("设置 Prefab XML 导出开关失败", ex);
            }

            // 1. 初始化 Harmony 补丁系统
            try
            {
                HarmonyInstance = new Harmony(ModUniqueId);
                // 不信 `PatchAll`：它**一个补丁类失败就整批中断**（1.5.7 实测事故：某个目标方法
                // 变成抽象方法 ⇒ PatchAll 抛异常 ⇒ 同批后面的补丁类全部不挂，且只有一行错误）。
                PatchAllTolerant(HarmonyInstance, Assembly.GetExecutingAssembly());
                LogInfo("Harmony 补丁全部注册完成");

                // 【原生兜底】装备界面「切换角色 / 切换装备栏」的空引用拦截
                // （玩家实测日志一局 31 条 NRE：上一个角色 24 / 下一个角色 5 / 切战斗装 2；成因与边界见补丁文件头）
                try
                {
                    int guardOk = SmithMod.Patches.InventorySelectorGuardPatch.TryManualPatch(HarmonyInstance);
                    if (guardOk == 0)
                    {
                        // 一个都没挂上 ⇒ 兜底等于没做，必须显式留痕（失败路径绝不静默）
                        LogError("装备界面空引用兜底一个入口都没挂上（该兜底不生效，请把这一行发给维护者）", null);
                    }
                }
                catch (Exception exGuard)
                {
                    LogError("装备界面空引用兜底挂载失败", exGuard);
                }


                // ⚠️ 物品名写入窃听器（`SmithMod.Patches.ItemObjectNameSetProbe`）已随 `CraftedNameProbe.cs`
                //    一起剥离到附属 mod `SmithModAffix`（它是词缀命名链路的诊断探针）⇒ 这里不再挂载。
                // ⚠️ 词缀相关的 5 个补丁（补名前缀 / 武器属性乘算 / 物品详情 / 弩弹药上限 / 读值路径探针）
                //    已于 2026-09-23 **随整个词缀系统一起剥离到附属 mod `SmithModAffix`**：
                //    现在由那边的 `SmithModAffixSubModule.MountAffixPatches` 手动挂载。
                //    本工程**不再挂载任何词缀补丁，也不再持有词缀实现**（那 10 个 .cs 已删除）。
                //    ⭐ 附属 mod 不在位 ⇒ 词缀功能整体缺席，SmithMod 本体功能不受影响（验收项之一）。
            }
            catch (Exception ex)
            {
                LogError("Harmony 初始化失败", ex);
            }

            // 2. 初始化 UI 扩展系统（自动扫描当前程序集所有 Mixin 和 Prefab 扩展）
            try
            {
                // ⚠️ 双保险：Register 被拒时【不抛异常】，只会留下 _runtime == null，
                // 随后 Enable() 必然 MessageUtils.Fail ⇒ Trace.Fail ⇒ Debugger.Break（崩游戏）
                if (UIExtender.GetUIExtenderFor(ModName) != null)
                {
                    LogInfo("UIExtender 已存在同名实例，跳过重复注册（避免 Enable 失败导致崩溃）");
                }
                else
                {
                    _uiExtender = UIExtender.Create(ModName);
                    _uiExtender.Register(Assembly.GetExecutingAssembly());
                    _uiExtender.Enable();
                    LogInfo("UI 扩展系统初始化完成，Mixin与Prefab扩展已全部注册");
                }
            }
            catch (Exception ex)
            {
                LogError("UI 扩展初始化失败", ex);
            }

            IsLoaded = true;
            LogInfo("===== 模组加载流程结束 =====");
        }

        /// <summary>
        /// 进入存档/新游戏时触发，此时游戏UI环境与数据上下文已就绪
        /// 锻造存档数据的挂载与初始化在此处执行
        /// </summary>
        /// <summary>
        /// 逐类挂载 `[HarmonyPatch]` 补丁：**一个类挂不上只丢它一个**，不再整批失败。
        /// ⚠️ 起因：原生 `PatchAll` 处理到一个坏类就抛异常并中断整批，且只有一行错误日志
        ///    （1.5.7 实测：某目标方法变抽象 ⇒ 同批后面的补丁类与手动 Apply 一起静默消失）。
        /// </summary>
        private static void PatchAllTolerant(Harmony harmony, Assembly assembly)
        {
            int ok = 0;
            int failed = 0;
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = (ex.Types != null) ? Array.FindAll(ex.Types, t => t != null) : new Type[0];
                LogError("读取补丁类时部分类型加载失败（已跳过加载失败的）", ex);
            }
            catch (Exception ex)
            {
                LogError("读取补丁类失败 ⇒ 特性补丁全部未挂", ex);
                return;
            }

            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                if (t == null) continue;
                try
                {
                    if (t.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                    new PatchClassProcessor(harmony, t).Patch();
                    ok++;
                }
                catch (Exception ex)
                {
                    failed++;
                    LogError("补丁类挂载失败（已跳过该类，其余继续）：" + t.FullName, ex);
                }
            }

            LogInfo(string.Format("逐类补丁挂载完成：成功 {0} 个类、失败 {1} 个{2}",
                ok, failed, failed > 0 ? "（失败的类已在上面逐个点名，对应功能不生效）" : ""));
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);

            // 副份让位（OnSubModuleLoad 已打过让位日志）
            if (!IsPrimaryHere) return;

            if (!IsLoaded)
                return;

            // 同一次会话被重复展开时跳过（否则 Behavior / Model / Model 替换会被执行两遍）
            if (ReferenceEquals(_lastGameStarter, gameStarterObject))
                return;
            _lastGameStarter = gameStarterObject;

            try
            {
                // 重新读取游戏语言（用户可能在主菜单改过游戏语言）
                try
                {
                    ModText.RefreshFromGameLanguage();
                    DebugLog.RuntimeOnly("[语言] 游戏语言=" + ModText.CurrentGameLanguage
                        + " ⇒ 模组界面语言=" + (ModText.UseEnglish ? "英文" : "中文"));
                }
                catch { }

                // 游戏内加载提示，使用原生标准绿色
                InformationManager.DisplayMessage(
                    new InformationMessage(string.Format(ModText.Sub_ModLoaded, ModName, ModVersion), Colors.Green)
                );

                // TODO: 在此处注册存档数据类型、初始化锻造存档管理器
                // 示例：SmithSaveManager.Instance.Initialize(game);
                LogInfo("游戏会话启动，模组已在游戏内生效");

                // 模块总闸状态（验收量具）：走 RuntimeOnly ⇒ 只写运行日志、默认输出、不弹屏幕。
                // ⚠️ 放在 OnGameStart 而不是 OnSubModuleLoad：后者执行时 MCM 设置实例可能还没就绪，读出来会是默认值。
                DebugLog.RuntimeOnly("模块总闸（重铸 / 装备制作）：" + SmithModuleSwitches.Describe());

                // 切换游戏会话（读档/新战役）时清空材料物品缓存：
                // MBObjectManager 会 Destroy→Init 重建，旧的 ItemObject 引用会失效
                // （身份不匹配会让 roster.GetItemNumber 恒返回 0 → 材料栏显示 0）。
                try
                {
                    SmithMod.GUI.Mixins.EquipmentMaterialCalculator.ClearItemCache();
                }
                catch (Exception exCache)
                {
                    LogError("清空材料物品缓存失败", exCache);
                }

                // ⚠️ 词缀存档载体（`AffixSaveBehavior`）的注册**已随词缀系统搬到附属 mod**
                //    （那边在 `SmithModAffixSubModule.OnGameStart` 里注册）。
                //    本工程**不再注册** ⇒ 避免出现"两份全名相同、`SyncData` key 也相同"的 Behavior
                //    （那会让旧档词缀互相覆盖 / 静默丢失）。
                //    ⚠️ 注意：类型虽同名，但换了程序集 ⇒ **旧档能否读回词缀必须实测**（见验收项）。

                // ── 「装备名层叠」修复（2026-09-26 新增，修「传奇的传奇的传奇的XXXX」）────────────
                // ① 换档时重建品质词前缀表（新注册的 modifier 也要算进去）；
                // ② 登记**读档后**的静默修复：多层的坏名字已经写进原生存档字典，
                //    只有读档后扫一遍并写回字典，才能真正修好（详见 `ItemNameNormalizer` 的说明）。
                try
                {
                    // Custom Battle 等非战役 Game 没有 Campaign.Current；
                    // CampaignEvents 与 CampaignTime 都依赖它，缺失时跳过读档名修复注册即可。
                    if (Campaign.Current != null)
                    {
                        ItemNameNormalizer.ResetCache();
                        CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, OnGameLoadedRepairItemNames);
                    }
                }
                catch (Exception exName)
                {
                    LogError("装备名层叠修复注册失败（不影响其它功能）", exName);
                }
            }
            catch (Exception ex)
            {
                LogError("游戏启动阶段模组初始化失败", ex);
            }
        }

        /// <summary>
        /// 读档后静默修复「重铸叠出来的重复品质词前缀」（2026-09-26 新增）。
        /// ⚠️ 用 `OnGameLoadedEvent` 而不是 `OnGameStart`：锻造武器的名字是**读档过程中**按存档字典
        ///    （`CraftedItemInitializationData.ItemName`）复原的，必须等读档结束再扫。
        /// ⚠️ 幂等：干净的名字不会被改写（`ReduceToOneLayer` 对 0/1 层原样返回）。
        /// </summary>
        private void OnGameLoadedRepairItemNames(CampaignGameStarter starter)
        {
            try
            {
                ItemNameRepairService.Run(false);
            }
            catch (Exception ex)
            {
                LogError("读档后修复装备名层叠失败", ex);
            }
        }

        // ⚠️ `RegisterAffixSaveBehavior` 与 `_addBehaviorMethod` 已随词缀系统搬到附属 mod
        //    （见 `SmithModAffixSubModule.RegisterAffixSaveBehavior`）⇒ 本工程删除。
        //    那边仍按类型探测 `IGameStarter.AddBehavior` 并缓存反射元数据（各版本封装不同）。

        /// <summary>
        /// 替换原生 SmithingModel 为自定义模型，实现作弊功能
        /// 通过反射查找 GameModels 中类型为 SmithingModel 的字段并替换（FieldInfo 缓存只查一次）
        /// 返回 true 表示当前 models 已确保为自定义模型（本就是或本次替换成功）
        /// </summary>
        private static bool ReplaceSmithingModel(GameModels models)
        {
            if (models == null)
            {
                return false;
            }

            try
            {
                // 缓存字段信息，避免每帧反射查找（运行时 GameModels 具体类型固定）
                if (_smithingModelField == null)
                {
                    var modelsType = models.GetType();
                    DebugLog.Info("[SmithMod][Cheat] Models type: " + modelsType.FullName);
                    _smithingModelField = modelsType.GetFields(
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.FlattenHierarchy)
                        .FirstOrDefault(f => f.FieldType == typeof(SmithingModel));
                }

                if (_smithingModelField == null)
                {
                    DebugLog.Info("[SmithMod][Cheat] SmithingModel field not found");
                    return false;
                }

                var current = _smithingModelField.GetValue(models);
                if (current is CustomSmithingModel)
                {
                    // 同一 Campaign 内重复调用：已是自定义模型，幂等成功
                    return true;
                }

                DebugLog.Info("[SmithMod][Cheat] current type: " + (current?.GetType().Name ?? "null") + ", replacing...");
                _smithingModelField.SetValue(models, new CustomSmithingModel());
                DebugLog.Info("[SmithMod][Cheat] SmithingModel replaced successfully");
                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][Cheat] ReplaceSmithingModel failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 每帧游戏主线程调用，处理快捷键检测
        /// </summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            // ⚠️ 副份让位：否则两份 Tick 会各自去替换 SmithingModel，副份能顶掉主份
            if (!IsPrimaryHere) return;

            // 替换 SmithingModel：新游戏/读档都会产生新的 GameModels 实例，
            // 检测到实例变化即重新替换；同一存档内实例不变则跳过（FieldInfo已缓存、方法幂等）
            GameModels currentModels = Campaign.Current?.Models;
            if (currentModels != null && !ReferenceEquals(_replacedModelsRef, currentModels))
            {
                if (ReplaceSmithingModel(currentModels))
                {
                    _replacedModelsRef = currentModels;
                }
            }

            // 每帧调用两个Mixin的快捷键检测
            SmeltingVMMixin.TickShortcuts();
            RefinementVMMixin.TickShortcuts();
            // 每帧检测重铸模式下的铁匠切换
            RecastVMMixin.Tick();
            // 每帧驱动装备制作模式的 3D 台面预览（摆装备 + 走原生那套转动；不在装备制作模式时空操作）
            EquipmentScenePreview.Tick(dt);
            // 每帧检测配方设计是否被修改
            WeaponDesignVMMixin.Tick();
            // 每帧检测武器价值变化（包括改尺寸）
            WeaponDesignValueMixin.Tick();

            // 每帧检测批量锻造面板快捷键
            CraftingBulkForgeMixin.TickShortcuts();

            // 每帧推进「重命名察觉」探针的延迟复查（仅诊断开关开启时有效，关闭时立即返回）

            // 游戏内切换游戏语言后同步界面语言（只读静态字段 + 字符串比较，成本可忽略）
            // ⚠️ 只在战役内检测：主菜单/加载期 BannerlordConfig 可能还是默认值，会在启动瞬间来回抖一次
            try
            {
                if (Campaign.Current != null && ModText.RefreshFromGameLanguage())
                {
                    DebugLog.Summary("[语言] 游戏语言已切换为 " + ModText.CurrentGameLanguage
                        + "，界面语言=" + (ModText.UseEnglish ? "英文" : "中文") + "（重新打开铁匠铺生效）");
                }
            }
            catch { }
        }

        /// <summary>
        /// 模组卸载时执行，按初始化反向顺序清理所有资源
        /// 避免依赖项提前释放导致的卸载崩溃
        /// </summary>
        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();

            // ⚠️ 副份不许卸：否则会 UnpatchAll 掉主份的补丁、Disable 掉主份的 UI 扩展
            if (!IsPrimaryHere) return;

            // 允许下次加载重新做一次性初始化
            _oneTimeInitDone = false;
            _lastGameStarter = null;

            LogInfo("开始卸载模组，清理所有资源");

            // 1. 先禁用并释放 UI 扩展资源（依赖运行时环境，优先清理）
            if (_uiExtender != null)
            {
                try
                {
                    _uiExtender.Disable();
                    _uiExtender = null;
                    LogInfo("UI 扩展资源已释放");
                }
                catch (Exception ex)
                {
                    LogError("UI 扩展资源释放失败", ex);
                }
            }

            // 2. 清理 Harmony 所有补丁
            if (HarmonyInstance != null)
            {
                try
                {
                    // 先精确卸掉原生兜底那 4 个入口并复位统计（它的责任帧去重表也要跟着清）
                    SmithMod.Patches.InventorySelectorGuardPatch.Remove(HarmonyInstance);
                }
                catch (Exception exGuardRm)
                {
                    LogError("装备界面空引用兜底卸载异常", exGuardRm);
                }
                try
                {
                    HarmonyInstance.UnpatchAll(ModUniqueId);
                    HarmonyInstance = null;
                    LogInfo("Harmony 补丁已全部卸载");
                }
                catch (Exception ex)
                {
                    LogError("Harmony 补丁卸载失败", ex);
                }
            }

            // 3. 清理单例与全局状态
            IsLoaded = false;
            Instance = null;

            // ⚠️ 清键必须放最后：先清键会让另一份立刻认领并挂补丁，随后我们 Unpatch 就卸到它头上
            _primaryOwner = null;
            try { AppDomain.CurrentDomain.SetData(PrimaryGuardKey, null); } catch { }

            LogInfo("模组已完全卸载，所有资源已清理");
        }
        #endregion

        #region 公共日志工具
        /// <summary>
        /// 输出「加载/卸载摘要」级日志：**只写运行日志**（txt），不受开发者选项任何开关影响，
        /// **不进局内日志消息**（避免进游戏时在屏幕上刷一堆）。
        /// 仅用于模组生命周期节点（开始加载、补丁注册、UI 初始化、游戏会话启动、卸载），
        /// 一个会话只有十几行，对排查"模组到底有没有起来"价值很高。
        /// 功能流程类的日志请改用 DebugLog.Info / DebugLog.Trace（受开发者选项控制）；
        /// 需要玩家在游戏内看到进度的提示请用 DebugLog.Summary。
        /// </summary>
        /// <param name="message">日志内容</param>
        public static void LogInfo(string message)
        {
            try
            {
                DebugLog.RuntimeOnly($"[{ModName} v{ModVersion}] {message}");
            }
            catch { }
        }

        /// <summary>
        /// 输出错误级日志（**永远输出**，不受任何开关影响），自动打印完整异常链与堆栈。
        /// </summary>
        /// <param name="message">错误描述</param>
        /// <param name="ex">异常对象</param>
        public static void LogError(string message, Exception ex)
        {
            try
            {
                DebugLog.Error($"[{ModName} v{ModVersion}] {message}", ex);
            }
            catch { }
        }
        #endregion
    }
}