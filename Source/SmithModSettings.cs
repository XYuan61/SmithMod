using System;
using System.Collections.Generic;
using System.ComponentModel;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v1;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;
using SmithMod;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod
{
    public sealed class SmithModSettings : AttributeGlobalSettings<SmithModSettings>
    {
        public override string Id => "SmithMod_GlobalSettings";
        public override string DisplayName => "W-SmithMod 锻造扩展";
        public override string FolderName => "SmithMod";
        public override string FormatType => "json";

        public SmithModSettings()
        {
            UnlockAllParts = FunFeatures.UnlockAllCraftingParts;
            // 2026-09-26：修「传奇的传奇的传奇的XXXX」——扫描并剥掉重复的品质词前缀
            RepairStackedItemNames = () => ItemNameRepairService.Run(true);
        }

        // ===== 模块开关 =====
        // 重铸 / 装备制作各自一个总闸。顶部标签栏由 Prefab 生成时读这里决定生成几个标签，
        // 所以两项都 RequireRestart = true（改完必须重启游戏，标签栏才会重建）。
        // ⚠️ 属性名 = JSON 键 ⇒ 定了就别改；老玩家 JSON 没有这两个键 ⇒ 自动取默认「开」= 与旧行为一致，
        //    不需要重置 / 迁移 / 换键名（那三条路都会动到玩家的配置，未授权不许做）。
        [SettingPropertyBool(
            "{=str_smithmod_EnableRecastModule}Recast module",
            Order = 1,
            RequireRestart = true,
            HintText = "{=str_smithmod_EnableRecastModule_hint}Disables the Recast tab and its panel in the smithy; already-recast items are unaffected. Restart the game to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_ModuleSwitches}Module switches", GroupOrder = 1)]
        public bool EnableRecastModule { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableEquipmentCraftModule}Equipment crafting module",
            Order = 2,
            RequireRestart = true,
            HintText = "{=str_smithmod_EnableEquipmentCraftModule_hint}Disables the Equipment Crafting tab, equipment list, material bar, difficulty bar and 3D preview in the smithy; already-crafted items are unaffected. Restart the game to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_ModuleSwitches}Module switches", GroupOrder = 1)]
        public bool EnableEquipmentCraftModule { get; set; } = true;

        // 语言：**没有 MCM 语言开关** —— 界面语言直接跟随游戏语言
        // （维护者定：这样最舒服，玩家不必在两个地方各设一次，也不会出现"改了开关没反应"）。
        // 取值入口唯一 = ModText.RefreshFromGameLanguage()，调用点在 SmithModSubModule。
        // 批量操作
        [SettingPropertyBool(
            "{=str_smithmod_EnableBatchSmelting}Batch smelting panel",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableBatchSmelting_hint}When enabled, clicking Smelt opens a quantity panel so you can smelt several selected items at once; when disabled, a single click smelts once. Enabling this turns off the shortcut option.")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public bool EnableBatchSmelting
        {
            get => _enableBatchSmelting;
            set
            {
                if (_enableBatchSmelting != value)
                {
                    _enableBatchSmelting = value;
                    if (value) _enableBatchShortcut = false;
                    OnPropertyChanged(nameof(EnableBatchSmelting));
                    OnPropertyChanged(nameof(EnableBatchShortcut));
                }
            }
        }
        private bool _enableBatchSmelting = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableBatchRefining}Batch refining panel",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableBatchRefining_hint}When enabled, clicking Refine opens a quantity panel so you can refine several times at once; when disabled, a single click refines once. Enabling this turns off the shortcut option.")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public bool EnableBatchRefining
        {
            get => _enableBatchRefining;
            set
            {
                if (_enableBatchRefining != value)
                {
                    _enableBatchRefining = value;
                    if (value) _enableBatchShortcut = false;
                    OnPropertyChanged(nameof(EnableBatchRefining));
                    OnPropertyChanged(nameof(EnableBatchShortcut));
                }
            }
        }
        private bool _enableBatchRefining = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableBulkForging}Batch forging panel",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableBulkForging_hint}When enabled, clicking Forge opens a quantity panel so you can forge several copies of the same weapon at once; when disabled, a single click forges once. Enabling this turns off the shortcut option.")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public bool EnableBulkForging
        {
            get => _enableBulkForging;
            set
            {
                if (_enableBulkForging != value)
                {
                    _enableBulkForging = value;
                    if (value) _enableBatchShortcut = false;
                    OnPropertyChanged(nameof(EnableBulkForging));
                    OnPropertyChanged(nameof(EnableBatchShortcut));
                }
            }
        }
        private bool _enableBulkForging = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableBatchShortcut}Batch shortcut keys",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableBatchShortcut_hint}Hold Shift and click the main button to perform a fixed number of actions; hold Ctrl to perform the maximum (limited by stamina and materials). Enabling this turns off the three quantity panel options above.")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public bool EnableBatchShortcut
        {
            get => _enableBatchShortcut;
            set
            {
                if (_enableBatchShortcut != value)
                {
                    _enableBatchShortcut = value;
                    // 开启快捷键时自动关闭三个数量面板开关（互斥）
                    if (value)
                    {
                        EnableBatchSmelting = false;
                        EnableBatchRefining = false;
                        EnableBulkForging = false;
                    }
                    OnPropertyChanged(nameof(EnableBatchShortcut));
                }
            }
        }
        private bool _enableBatchShortcut = false;

        [SettingPropertyInteger(
            "{=str_smithmod_ShortcutShiftCount}Shift repeat count",
            1,
            50,
            RequireRestart = false,
            HintText = "{=str_smithmod_ShortcutShiftCount_hint}Number of actions performed when holding Shift and clicking the main button; range 1-50, default 10")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public int ShortcutShiftCount { get; set; } = 10;

        // 按种类批量熔炼（原为熔炼界面上的开关，2026-09-23 按要求移到 MCM）
        // ⚠️ 默认值取**代码事实**：原界面开关 `_batchByType` 的初值是 false（按钮初始未选中 = 跨种类连续熔炼）
        [SettingPropertyBool(
            "{=str_smithmod_BatchSmeltByType}Batch smelt by type",
            RequireRestart = false,
            HintText = "{=str_smithmod_BatchSmeltByType_hint}When enabled, batch smelting only smelts the currently selected type and stops when it runs out or the type changes; when disabled, it smelts continuously across types in list order. Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_BatchOperations}Batch operations")]
        public bool BatchSmeltByType { get; set; } = false;

        // 锻造辅助
        [SettingPropertyBool(
            "{=str_smithmod_EnableQualityProbabilityTooltip}Forging quality chance tooltip",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableQualityProbabilityTooltip_hint}Shows the real forging chance for each quality of the current weapon design when hovering the Forge button")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool EnableQualityProbabilityTooltip { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_StackSameCraftedWeapons}Stack identical crafted weapons",
            RequireRestart = false,
            HintText = "{=str_smithmod_StackSameCraftedWeapons_hint}Crafted weapons with the same name, quality and parts stack automatically, saving inventory space")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool StackSameCraftedWeapons { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_ShowWeaponValueStat}Show weapon value bar in design screen",
            RequireRestart = false,
            HintText = "{=str_smithmod_ShowWeaponValueStat_hint}Shows the base value of the current design in the forging design screen; updates live with parts and size")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool ShowWeaponValueStat { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_ShowPlayerGoldInRecast}Show gold in recast/craft screens",
            RequireRestart = false,
            HintText = "{=str_smithmod_ShowPlayerGoldInRecast_hint}Shows the player's current gold above the main button in the Recast and Equipment Crafting screens. On by default")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool ShowPlayerGoldInRecast { get; set; } = true;

        // 订单功能（2026-09-23：从「锻造辅助」独立成组）
        [SettingPropertyBool(
            "{=str_smithmod_EnableAutoCompleteOrder}Auto-complete orders",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableAutoCompleteOrder_hint}Shows an \"Auto-complete order\" button in order mode that picks parts satisfying the order requirements")]
        [SettingPropertyGroup("{=str_smithmod_group_OrderFeatures}Order features")]
        public bool EnableAutoCompleteOrder { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_AutoOrderAllowLockedParts}Auto order: allow locked parts",
            RequireRestart = false,
            HintText = "{=str_smithmod_AutoOrderAllowLockedParts_hint}When enabled, combinations may include parts you have not unlocked if unlocked parts cannot satisfy the order; when disabled only unlocked parts are used, falling back to the closest combination")]
        [SettingPropertyGroup("{=str_smithmod_group_OrderFeatures}Order features")]
        public bool AutoOrderAllowLockedParts { get; set; } = true;

        // ⚠️ 搜索空间 = 配件组合 × 3 的（有效槽位数）次方；4 槽约 81 倍。
        //    分帧执行（每帧 10 万组合）⇒ 界面不卡，但总耗时会相应变长。
        [SettingPropertyBool(
            "{=str_smithmod_OrderFullCombinationSweep}Order sweep incl. part scaling",
            RequireRestart = false,
            HintText = "{=str_smithmod_OrderFullCombinationSweep_hint}When enabled, auto-complete also tries part scales 0.9 / 1.0 / 1.1, making it easier to find a lower-tier combination that exactly satisfies the order; takes about 3^(slot count) times longer. When disabled only 100% scale is tried (identical to the old behavior)")]
        [SettingPropertyGroup("{=str_smithmod_group_OrderFeatures}Order features")]
        public bool OrderFullCombinationSweep { get; set; } = false;

        [SettingPropertyBool(
            "{=str_smithmod_EnableSmeltingYieldTooltip}Show smelting yield in shops",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableSmeltingYieldTooltip_hint}Shows which materials a crafted weapon yields when smelted, when hovering it in shops and inventory")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool EnableSmeltingYieldTooltip { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_ShowItemCultureTooltip}Show item culture",
            RequireRestart = false,
            HintText = "{=str_smithmod_ShowItemCultureTooltip_hint}Adds a culture line to equipment/shop item tooltips. On by default")]
        [SettingPropertyGroup("{=str_smithmod_group_CultureDisplay}Culture display")]
        public bool ShowItemCultureTooltip { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_ShowPartCultureTooltip}Show part culture",
            RequireRestart = false,
            HintText = "{=str_smithmod_ShowPartCultureTooltip_hint}Adds a culture line to crafting-part tooltips. On by default")]
        [SettingPropertyGroup("{=str_smithmod_group_CultureDisplay}Culture display")]
        public bool ShowPartCultureTooltip { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableCraftedQualityName}Quality name on crafted weapons",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableCraftedQualityName_hint}When enabled, crafted weapon names automatically get a quality prefix (for example \"Fine\"); when disabled, only the recipe name is shown")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool EnableCraftedQualityName { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_EnableItemRename}Item rename button",
            RequireRestart = false,
            HintText = "{=str_smithmod_EnableItemRename_hint}Adds a \"Rename\" button to the inventory/equipment screen for crafted weapons (only your own crafted weapons; changes are saved). When disabled the button is hidden and renaming is unavailable. Reopen the inventory to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool EnableItemRename { get; set; } = true;

        [SettingPropertyButton(
            "{=str_smithmod_RepairStackedItemNames}Fix stacked quality names",
            RequireRestart = false,
            HintText = "{=str_smithmod_RepairStackedItemNames_hint}Recasting can stack quality words into the name (for example \"Legendary Legendary Legendary XXX\"). Click to scan the inventory and all party heroes and strip duplicate quality prefixes, leaving one layer per name. Use inside a campaign save")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public Action RepairStackedItemNames { get; set; }

        [SettingPropertyBool(
            "{=str_smithmod_ShowBannerAndMiscCategories}Equipment crafting: banners & misc",
            RequireRestart = false,
            HintText = "{=str_smithmod_ShowBannerAndMiscCategories_hint}Off by default (hidden): the equipment category popup shows 9 entries. When enabled, two more appear: Banners (craftable from materials: hardwood + cloth + leather) and Misc (melee/thrown weapons and mounts, denars only). Reopen the category popup to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_ForgingHelpers}Forging helpers")]
        public bool ShowBannerAndMiscCategories { get; set; } = false;

        [SettingPropertyButton(
            "{=str_smithmod_UnlockAllParts}Unlock all crafting parts",
            RequireRestart = false,
            HintText = "{=str_smithmod_UnlockAllParts_hint}Immediately unlocks every crafting part in the game. Must be used inside a campaign save")]
        [SettingPropertyGroup("{=str_smithmod_group_Cheats}Cheats")]
        public Action UnlockAllParts { get; set; }

        [SettingPropertyBool(
            "{=str_smithmod_CheatNoStaminaCost}No stamina cost",
            RequireRestart = false,
            HintText = "{=str_smithmod_CheatNoStaminaCost_hint}Forging/smelting/refining cost no stamina; batch and shortcut maximum is 100. Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_Cheats}Cheats")]
        public bool CheatNoStaminaCost { get; set; } = false;

        [SettingPropertyBool(
            "{=str_smithmod_CheatNoMaterialCost}No material cost",
            RequireRestart = false,
            HintText = "{=str_smithmod_CheatNoMaterialCost_hint}Forging/refining consume no materials; batch and shortcut maximum is 100. Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_Cheats}Cheats")]
        public bool CheatNoMaterialCost { get; set; } = false;

        // ⭐ 体力恢复（2026-10-20 维护者要求：野外也能恢复锻造体力 + 满体力提示）
        //   原生只在 `Hero.CurrentSettlement != null`（聚落内）时才每小时恢复；本组两项控制
        //   我们补的那一轮「野外」恢复（实现在 `Source\CraftingStaminaOutdoor.cs`）。
        //   ⚠️ 属性名 = MCM 的 JSON 键 ⇒ 定了就别改（改名会让老玩家的开关静默退回默认值）。
        //   ⚠️ 两项**互不依赖**：关掉提示不影响恢复，关掉恢复也就不会有提示。

        [SettingPropertyBool(
            "{=str_smithmod_FieldStaminaRecovery}Recover crafting stamina outdoors",
            RequireRestart = false,
            HintText = "{=str_smithmod_FieldStaminaRecovery_hint}Recovers crafting stamina hourly even outside settlements, at the same rate and cap as in town. On by default")]
        [SettingPropertyGroup("{=str_smithmod_group_StaminaRecovery}Stamina recovery")]
        public bool FieldStaminaRecovery { get; set; } = true;

        [SettingPropertyBool(
            "{=str_smithmod_StaminaFullHint}Full stamina hint",
            RequireRestart = false,
            HintText = "{=str_smithmod_StaminaFullHint_hint}Shows one green message in the lower-left corner when your crafting stamina is refilled to maximum outdoors. On by default")]
        [SettingPropertyGroup("{=str_smithmod_group_StaminaRecovery}Stamina recovery")]
        public bool StaminaFullHint { get; set; } = true;

        // 特殊功能

        [SettingPropertyBool(
            "{=str_smithmod_UnlockPartScaleLimit}Unlock part size limits",
            RequireRestart = true,
            HintText = "{=str_smithmod_UnlockPartScaleLimit_hint}Unlocks the part size slider range so you can set a custom maximum scale. Restart the game to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_SpecialFeatures}Special features")]
        public bool UnlockPartScaleLimit { get; set; } = false;

        [SettingPropertyInteger(
            "{=str_smithmod_PartScaleMultiplier}Size limit multiplier",
            1,
            10,
            HintText = "{=str_smithmod_PartScaleMultiplier_hint}Maximum part scale multiplier; default 2 = 200%. Restart the game to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_SpecialFeatures}Special features")]
        public int PartScaleMultiplier { get; set; } = 2;

        [SettingPropertyBool(
            "{=str_smithmod_AllowShrinkToZero}Allow shrinking to 0",
            RequireRestart = true,
            HintText = "{=str_smithmod_AllowShrinkToZero_hint}Allows shrinking parts to 0% to make extremely small weapons. Restart the game to apply")]
        [SettingPropertyGroup("{=str_smithmod_group_SpecialFeatures}Special features")]
        public bool AllowShrinkToZero { get; set; } = false;

        // ===== 开发者选项 =====
        // 说明：本组只控制「日志/诊断输出」，不影响任何游戏功能。
        // [错误] 级日志与加载/卸载摘要永远输出，不受本组任何开关影响 —— 保证出问题时有据可查。

        [SettingPropertyBool(
            "{=str_smithmod_DebugLogMaster}Debug log master switch",
            RequireRestart = false,
            HintText = "{=str_smithmod_DebugLogMaster_hint}Enables the diagnostic log categories below; when disabled only errors and load/unload summaries are written. Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_DeveloperOptions}Developer options")]
        public bool DebugLogMaster { get; set; } = false;



        [SettingPropertyBool(
            "{=str_smithmod_DebugLogUiTrace}UI interaction diagnostics",
            RequireRestart = false,
            HintText = "{=str_smithmod_DebugLogUiTrace_hint}Outputs detailed logs for each UI mixin (panel visibility, selection state, cache hits, shortcut handling; requires the debug log master switch). Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_DeveloperOptions}Developer options")]
        public bool DebugLogUiTrace { get; set; } = false;

        [SettingPropertyBool(
            "{=str_smithmod_DebugLogVerbose}High-frequency trace log",
            RequireRestart = false,
            HintText = "{=str_smithmod_DebugLogVerbose_hint}Additionally outputs per-refresh/per-loop logs; only enable when diagnosing log spam. Generates a lot of output (requires the debug log master switch and UI interaction diagnostics). Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_DeveloperOptions}Developer options")]
        public bool DebugLogVerbose { get; set; } = false;

        [SettingPropertyBool(
            "{=str_smithmod_DebugDumpPrefabXml}Export Prefab XML (Dumps)",
            RequireRestart = true,
            HintText = "{=str_smithmod_DebugDumpPrefabXml_hint}Exports every UI prefab processed by this mod to the module folder Dumps subdirectory. Only enable when diagnosing UI issues. Off by default")]
        [SettingPropertyGroup("{=str_smithmod_group_DeveloperOptions}Developer options")]
        public bool DebugDumpPrefabXml { get; set; } = false;

        [SettingPropertyBool(
            "{=str_smithmod_GameDebugMessages}In-game debug messages",
            RequireRestart = false,
            HintText = "{=str_smithmod_GameDebugMessages_hint}Whether to show the in-game debug banner (orange text). On by default; not affected by the debug log master switch")]
        [SettingPropertyGroup("{=str_smithmod_group_DeveloperOptions}Developer options")]
        public bool GameDebugMessages { get; set; } = true;

        // ⚠️ 词缀系统的 3 个设置开关（启用词缀系统 / 允许负面词缀 / 用评分作为前缀名）
        //    已于 2026-09-23 **随词缀系统一起搬到附属 mod `SmithModAffix`**：
        //    那边有自己的一份 `SmithModSettings`（MCM 面板「W-SmithMod 附属 · 传奇锻造词缀」），
        //    `Id` = `SmithModAffix_GlobalSettings`、`FolderName` = `SmithModAffix` ⇒ 不共用设置文件。
        //    ⭐ 本工程若保留同名开关，玩家会看到"两个词缀开关、其中一个点了没反应"⇒ 故删除。
        //    ⚠️ 旧配置文件里（`ModSettings\SmithMod\SmithMod_GlobalSettings.json`）的同名键
        //       由 MCM 自行忽略、无需迁移；玩家需要在新面板里重新打开总闸。
    }

    /// <summary>
    /// 两个大模块的总闸（重铸 / 装备制作各自可关）。
    /// ⚠️ 唯一真源 = SmithModSettings 的两个开关；这里只做「读 + 默认开」的收口，
    ///    供 Mixin / Prefab 补丁 / 每帧驱动统一判断，避免各处各写一遍 try-catch。
    /// ⚠️ 读设置失败按「开」处理（= 保持旧行为）：门控本身不该成为「功能莫名消失」的新原因；
    ///    关闭只能由 MCM 明确表达，异常只可能是加载早期设置实例还没就绪。
    /// </summary>
    internal static class SmithModuleSwitches
    {
        internal static bool RecastEnabled
        {
            get
            {
                try
                {
                    SmithModSettings settings = SmithModSettings.Instance;
                    return settings == null || settings.EnableRecastModule;
                }
                catch { return true; }
            }
        }

        internal static bool EquipmentCraftEnabled
        {
            get
            {
                try
                {
                    SmithModSettings settings = SmithModSettings.Instance;
                    return settings == null || settings.EnableEquipmentCraftModule;
                }
                catch { return true; }
            }
        }

        /// <summary>加载期状态行（验收量具：不用开调试开关也能看到）。</summary>
        internal static string Describe()
        {
            return "重铸=" + (RecastEnabled ? "开" : "关")
                 + "，装备制作=" + (EquipmentCraftEnabled ? "开" : "关");
        }
    }
}
