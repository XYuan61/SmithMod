using System;
using TaleWorlds.MountAndBlade;

namespace SmithMod
{
    /// <summary>
    /// Mod文本本地化管理器。中文为默认值，英文在ModText.en.cs中。
    /// 界面语言**跟随游戏语言**（没有 MCM 语言开关）：中文系游戏语言 ⇒ 中文，其余 ⇒ 英文。
    /// 写入口唯一 = RefreshFromGameLanguage()；语言变化后重新打开界面即生效。
    /// </summary>
    public static partial class ModText
    {
        /// <summary>
        /// 是否使用英文。**不由 MCM 开关控制**：界面语言直接跟随游戏语言
        /// （维护者定：取消语言开关，切游戏语言即切界面语言）。唯一写入口 = <see cref="RefreshFromGameLanguage"/>。
        /// </summary>
        public static bool UseEnglish { get; private set; } = false;

        /// <summary>
        /// 按**游戏当前语言**刷新界面语言：中文系语言（简体 / 繁体）⇒ 中文，其余一律英文。
        /// 返回 true 表示这次调用真的改变了取值（调用方据此打日志 / 提示玩家重开界面）。
        /// ⚠️ 只读 <c>BannerlordConfig.Language</c> 的静态字段，可在 Tick 里高频调用；异常时保持原值。
        /// </summary>
        public static bool RefreshFromGameLanguage()
        {
            bool english;
            try
            {
                string lang = BannerlordConfig.Language ?? string.Empty;
                bool chinese = lang.IndexOf("中文", StringComparison.Ordinal) >= 0
                            || lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                            || lang.IndexOf("Chinese", StringComparison.OrdinalIgnoreCase) >= 0;
                english = !chinese;
            }
            catch
            {
                return false;
            }

            if (english == UseEnglish)
                return false;

            UseEnglish = english;
            return true;
        }

        /// <summary>当前游戏语言名（只用于日志；读不到时返回 "?"）。</summary>
        public static string CurrentGameLanguage
        {
            get
            {
                try { return BannerlordConfig.Language ?? "?"; }
                catch { return "?"; }
            }
        }

        // ================================================================
        //  通用
        // ================================================================

        /// <summary>确定</summary>
        public static string Common_OK => UseEnglish ? En_Common_OK : "确定";
        /// <summary>取消</summary>
        public static string Common_Cancel => UseEnglish ? En_Common_Cancel : "取消";
        /// <summary>删除</summary>
        public static string Common_Delete => UseEnglish ? En_Common_Delete : "删除";
        /// <summary>导入</summary>
        public static string Common_Import => UseEnglish ? En_Common_Import : "导入";
        /// <summary>导出</summary>
        public static string Common_Export => UseEnglish ? En_Common_Export : "导出";
        /// <summary>加载</summary>
        public static string Common_Load => UseEnglish ? En_Common_Load : "加载";
        /// <summary>重命名</summary>
        public static string Common_Rename => UseEnglish ? En_Common_Rename : "重命名";
        /// <summary>第纳尔（货币单位）</summary>
        public static string Common_Denars => UseEnglish ? En_Common_Denars : "第纳尔";
        /// <summary>未命名配方</summary>
        public static string Common_UnnamedRecipe => UseEnglish ? En_Common_UnnamedRecipe : "未命名配方";
        /// <summary>导入的配方</summary>
        public static string Common_ImportedRecipe => UseEnglish ? En_Common_ImportedRecipe : "导入的配方";
        /// <summary>配方分享码</summary>
        public static string Common_RecipeShareCode => UseEnglish ? En_Common_RecipeShareCode : "配方分享码";
        /// <summary>成功</summary>
        public static string Common_Success => UseEnglish ? En_Common_Success : "成功";
        /// <summary>失败</summary>
        public static string Common_Fail => UseEnglish ? En_Common_Fail : "失败";

        // ================================================================
        //  MCM设置页
        // ================================================================

        public static string Settings_Language => UseEnglish ? En_Settings_Language : "语言";
        public static string Settings_LanguageHint => UseEnglish ? En_Settings_LanguageHint : "切换Mod界面语言，重新打开铁匠铺生效";
        public static string Settings_LangCN => UseEnglish ? En_Settings_LangCN : "中文";
        public static string Settings_LangEN => UseEnglish ? En_Settings_LangEN : "English";

        // ================================================================
        //  批量熔炼
        // ================================================================

        public static string Smelt_SelectItem => UseEnglish ? En_Smelt_SelectItem : "请先选择要熔炼的物品";
        public static string Smelt_Success => UseEnglish ? En_Smelt_Success : "成功熔炼 {0} 个物品";
        public static string Smelt_Failed => UseEnglish ? En_Smelt_Failed : "熔炼失败：";
        /// <summary>批量熔炼时因物品处于"锁定"状态而被跳过（锁定即保护）。{0} = 跳过的件数</summary>
        public static string Smelt_SkippedLocked => UseEnglish ? En_Smelt_SkippedLocked : "已跳过 {0} 件锁定武器（锁定即保护，不解锁则不参与批量熔炼）";
        public static string UI_BatchSmelt => UseEnglish ? En_UI_BatchSmelt : "批量熔炼";
        public static string UI_StartSmelting => UseEnglish ? En_UI_StartSmelting : "开始熔炼";
        public static string UI_SmeltHint => UseEnglish ? En_UI_SmeltHint : "最大数量受背包堆叠、体力与木炭数量限制";
        /// <summary>传奇锻造模式开关（关）</summary>
        public static string Legendary_Off => UseEnglish ? En_Legendary_Off : "传奇锻造：关";
        /// <summary>传奇锻造模式开关（开）</summary>
        public static string Legendary_On => UseEnglish ? En_Legendary_On : "传奇锻造：开";
        /// <summary>传奇模式下尝试批量操作时的提示</summary>
        public static string Legendary_BatchBlocked => UseEnglish ? En_Legendary_BatchBlocked : "传奇锻造模式：批量功能已关闭，只能单次制作";

        // ================================================================
        //  词缀评分（悬浮面板里显示为一行属性）
        // ================================================================

        /// <summary>词缀评分在悬浮面板里的属性名</summary>
        public static string Affix_ScoreLabel => UseEnglish ? En_Affix_ScoreLabel : "评分";
        /// <summary>相对评分评价在悬浮面板里的属性名</summary>
        public static string Affix_GradeLabel => UseEnglish ? En_Affix_GradeLabel : "评价";
        /// <summary>相对评分评价：第 1 档（最差）</summary>
        public static string Affix_GradeTrash => UseEnglish ? En_Affix_GradeTrash : "绝世废铁";
        /// <summary>相对评分评价：第 2 档</summary>
        public static string Affix_GradePoor => UseEnglish ? En_Affix_GradePoor : "废铁";
        /// <summary>相对评分评价：第 3 档（中位）</summary>
        public static string Affix_GradeCommon => UseEnglish ? En_Affix_GradeCommon : "平平无奇";
        /// <summary>相对评分评价：第 4 档</summary>
        public static string Affix_GradeGood => UseEnglish ? En_Affix_GradeGood : "可堪一用";
        /// <summary>相对评分评价：第 5 档（最好）</summary>
        public static string Affix_GradeLegendary => UseEnglish ? En_Affix_GradeLegendary : "绝世神兵";

        // ================================================================
        //  批量精炼
        // ================================================================

        public static string Refine_SelectRecipe => UseEnglish ? En_Refine_SelectRecipe : "请先选择可用的精炼配方";
        public static string Refine_Success => UseEnglish ? En_Refine_Success : "成功精炼 {0} 次";
        public static string Refine_Failed => UseEnglish ? En_Refine_Failed : "精炼失败：";
        public static string UI_BatchRefine => UseEnglish ? En_UI_BatchRefine : "批量精炼";
        public static string UI_StartRefining => UseEnglish ? En_UI_StartRefining : "开始精炼";
        public static string UI_RefineHint => UseEnglish ? En_UI_RefineHint : "最大数量受体力与材料库存限制";

        // ================================================================
        //  批量锻造
        // ================================================================

        public static string Forge_CompleteDesign => UseEnglish ? En_Forge_CompleteDesign : "请先完成武器设计";
        public static string Forge_Success => UseEnglish ? En_Forge_Success : "成功锻造 {0} 次";
        public static string Forge_Failed => UseEnglish ? En_Forge_Failed : "锻造失败：";
        public static string UI_BatchForge => UseEnglish ? En_UI_BatchForge : "批量锻造";
        public static string UI_StartForging => UseEnglish ? En_UI_StartForging : "开始锻造";
        public static string UI_ForgeHint => UseEnglish ? En_UI_ForgeHint : "最大数量受体力与材料库存限制";

        // ================================================================
        //  配方管理
        // ================================================================

        public static string UI_RecipeManagement => UseEnglish ? En_UI_RecipeManagement : "配方管理";
        public static string UI_SaveCurrentRecipe => UseEnglish ? En_UI_SaveCurrentRecipe : "保存当前配方";
        public static string UI_RecipePanelTitle => UseEnglish ? En_UI_RecipePanelTitle : "锻造配方管理";
        public static string Recipe_Saved => UseEnglish ? En_Recipe_Saved : "配方已保存：{0}";
        public static string Recipe_SelectFirst => UseEnglish ? En_Recipe_SelectFirst : "请先选中一个配方";
        public static string Recipe_DataCorrupt => UseEnglish ? En_Recipe_DataCorrupt : "配方数据损坏";
        public static string Recipe_TemplateMissing => UseEnglish ? En_Recipe_TemplateMissing : "目标武器类型不存在";
        public static string Recipe_PartMissing => UseEnglish ? En_Recipe_PartMissing : "部件不存在：{0}";
        public static string Recipe_NativeMethodMissing => UseEnglish ? En_Recipe_NativeMethodMissing : "找不到原生加载方法";
        public static string Recipe_Loaded => UseEnglish ? En_Recipe_Loaded : "已加载配方：{0}";
        public static string Recipe_LoadFailed => UseEnglish ? En_Recipe_LoadFailed : "加载失败：";
        public static string Recipe_DeleteTitle => UseEnglish ? En_Recipe_DeleteTitle : "删除配方";
        public static string Recipe_DeleteConfirm => UseEnglish ? En_Recipe_DeleteConfirm : "确定要删除该配方吗？此操作无法撤销。";
        public static string Recipe_Deleted => UseEnglish ? En_Recipe_Deleted : "配方已删除";
        public static string Recipe_CannotDeletePreset => UseEnglish ? En_Recipe_CannotDeletePreset : "删除失败：内置预设配方不可删除";
        public static string Recipe_ShareCodeFailed => UseEnglish ? En_Recipe_ShareCodeFailed : "生成分享码失败";
        public static string Recipe_ShareCodeSaved => UseEnglish ? En_Recipe_ShareCodeSaved : "分享码已保存到桌面：{0}";
        public static string Recipe_ExportFailed => UseEnglish ? En_Recipe_ExportFailed : "导出失败：";
        public static string Recipe_RenameTitle => UseEnglish ? En_Recipe_RenameTitle : "重命名配方";
        public static string Recipe_RenamePrompt => UseEnglish ? En_Recipe_RenamePrompt : "请输入新的配方名称";
        public static string Recipe_NameEmpty => UseEnglish ? En_Recipe_NameEmpty : "配方名称不能为空";
        public static string Recipe_Renamed => UseEnglish ? En_Recipe_Renamed : "已重命名为：{0}";
        public static string Recipe_CannotRenamePreset => UseEnglish ? En_Recipe_CannotRenamePreset : "重命名失败：内置预设配方不可修改";
        public static string Recipe_ImportTitle => UseEnglish ? En_Recipe_ImportTitle : "导入配方分享码";
        public static string Recipe_ImportPrompt => UseEnglish ? En_Recipe_ImportPrompt : "请粘贴配方分享码";
        public static string Recipe_ImportConfirm => UseEnglish ? En_Recipe_ImportConfirm : "确认导入";
        public static string Recipe_ShareCodeEmpty => UseEnglish ? En_Recipe_ShareCodeEmpty : "分享码不能为空";
        public static string Recipe_ImportFailed => UseEnglish ? En_Recipe_ImportFailed : "导入失败：";
        public static string Recipe_AlreadyExists => UseEnglish ? En_Recipe_AlreadyExists : "该配方已存在于列表中";
        public static string Recipe_Imported => UseEnglish ? En_Recipe_Imported : "成功导入配方：{0}";
        public static string Recipe_ManagerNotInit => UseEnglish ? En_Recipe_ManagerNotInit : "配方管理器未初始化";
        public static string Recipe_PresetLoadFailed => UseEnglish ? En_Recipe_PresetLoadFailed : "内置配方加载失败: ";
        public static string Recipe_UserLoadFailed => UseEnglish ? En_Recipe_UserLoadFailed : "用户配方加载失败: ";
        public static string Recipe_SaveFailed => UseEnglish ? En_Recipe_SaveFailed : "配方保存失败: ";
        public static string Recipe_Exported => UseEnglish ? En_Recipe_Exported : "配方已导出到桌面：{0}";
        public static string Recipe_ExportFail => UseEnglish ? En_Recipe_ExportFail : "导出失败: ";
        public static string Recipe_ImportCount => UseEnglish ? En_Recipe_ImportCount : "成功导入 {0} 个配方";
        public static string Recipe_ImportFail => UseEnglish ? En_Recipe_ImportFail : "导入失败: ";
        public static string Recipe_NoTemplate => UseEnglish ? En_Recipe_NoTemplate : "无法获取当前武器模板";
        public static string Recipe_NoDesign => UseEnglish ? En_Recipe_NoDesign : "无法获取当前武器设计";

        // ================================================================
        //  分享码错误
        // ================================================================

        public static string Share_Empty => UseEnglish ? En_Share_Empty : "分享码不能为空";
        public static string Share_Corrupt => UseEnglish ? En_Share_Corrupt : "分享码格式损坏";
        public static string Share_Version => UseEnglish ? En_Share_Version : "不支持的分享码版本";
        public static string Share_TemplateMissing => UseEnglish ? En_Share_TemplateMissing : "找不到武器模板：{0}，可能未安装对应Mod";
        public static string Share_PartDataError => UseEnglish ? En_Share_PartDataError : "部件数据格式错误：{0}";
        public static string Share_SlotInvalid => UseEnglish ? En_Share_SlotInvalid : "槽位类型无效：{0}";
        public static string Share_ScaleInvalid => UseEnglish ? En_Share_ScaleInvalid : "部件缩放值无效：{0}";
        public static string Share_PartMissing => UseEnglish ? En_Share_PartMissing : "找不到部件：{0}，可能未安装对应武器Mod";
        public static string Share_ParseFailed => UseEnglish ? En_Share_ParseFailed : "解析失败：";

        // ================================================================
        //  重铸
        // ================================================================

        public static string UI_Recast => UseEnglish ? En_UI_Recast : "重铸";
        public static string UI_RecastTarget => UseEnglish ? En_UI_RecastTarget : "目标";
        public static string UI_RecastCivilian => UseEnglish ? En_UI_RecastCivilian : "平民";
        public static string UI_RecastBattle => UseEnglish ? En_UI_RecastBattle : "战斗";
        public static string UI_RecastStealth => UseEnglish ? En_UI_RecastStealth : "潜行";
        public static string UI_EquipmentList => UseEnglish ? En_UI_EquipmentList : "装备列表";
        public static string UI_SelectQuality => UseEnglish ? En_UI_SelectQuality : "选择重铸品质";
        public static string UI_ConfirmRecast => UseEnglish ? En_UI_ConfirmRecast : "确认重铸";
        public static string Recast_ButtonClicked => UseEnglish ? En_Recast_ButtonClicked : "重铸按钮被点击";
        public static string Recast_NoEquipment => UseEnglish ? En_Recast_NoEquipment : "错误：未选中装备";
        public static string Recast_NoCraftsman => UseEnglish ? En_Recast_NoCraftsman : "未找到当前工匠";
        public static string Recast_NoItemData => UseEnglish ? En_Recast_NoItemData : "错误：无法获取物品数据";
        public static string Recast_UnsupportedType => UseEnglish ? En_Recast_UnsupportedType : "当前装备类型不支持重铸";
        public static string Recast_NoQuality => UseEnglish ? En_Recast_NoQuality : "错误：没有可用品质选项";
        public static string Recast_PopupOpened => UseEnglish ? En_Recast_PopupOpened : "品质选择弹窗已打开";
        public static string Recast_OpenPanelFailed => UseEnglish ? En_Recast_OpenPanelFailed : "打开重铸面板失败：";
        public static string Recast_NotEnoughGold => UseEnglish ? En_Recast_NotEnoughGold : "第纳尔不足，无法重铸";
        public static string Recast_AlreadyQuality => UseEnglish ? En_Recast_AlreadyQuality : "装备已经是该品质";
        public static string Recast_Success => UseEnglish ? En_Recast_Success : "重铸成功！消耗{0}第纳尔";
        public static string Recast_Failed => UseEnglish ? En_Recast_Failed : "重铸失败：";
        public static string Recast_SwitchFailed => UseEnglish ? En_Recast_SwitchFailed : "切换重铸模式失败：";
        public static string Recast_SelectFirst => UseEnglish ? En_Recast_SelectFirst : "请先选择要重铸的装备";
        public static string Recast_OnlyCrafted => UseEnglish ? En_Recast_OnlyCrafted : "该装备无法重铸（仅支持玩家锻造的装备）";
        public static string Recast_Done => UseEnglish ? En_Recast_Done : "重铸成功！";
        public static string Recast_Selected => UseEnglish ? En_Recast_Selected : "[SmithMod] 已选中：{0}";
        public static string Recast_ItemInfo => UseEnglish ? En_Recast_ItemInfo : "[SmithMod] 选中物品：{0}，类型：{1}";
        public static string Recast_TierInfo => UseEnglish ? En_Recast_TierInfo : "[SmithMod] 锻造武器平均配件等级{0:F1}，最高可出品质：{1}";
        public static string Recast_CostText => UseEnglish ? En_Recast_CostText : "{0} 第纳尔";
        public static string Recast_StatusCurrent => UseEnglish ? En_Recast_StatusCurrent : "当前";
        public static string Recast_StatusAvailable => UseEnglish ? En_Recast_StatusAvailable : "可用";
        public static string Recast_StatusPoor => UseEnglish ? En_Recast_StatusPoor : "没钱";

        // ================================================================
        //  一键订单
        // ================================================================

        public static string UI_AutoCompleteOrder => UseEnglish ? En_UI_AutoCompleteOrder : "自动完成订单";
        public static string UI_ShowLockedWeapons => UseEnglish ? En_UI_ShowLockedWeapons : "显示锁定武器";
        public static string UI_ShowCraftedWeapons => UseEnglish ? En_UI_ShowCraftedWeapons : "显示锻造武器";
        public static string UI_BatchByTypeSmelt => UseEnglish ? En_UI_BatchByTypeSmelt : "按种类批量";
        public static string UI_EquipNoItem => UseEnglish ? En_UI_EquipNoItem : "未选择物品";
        public static string UI_EquipNotEnoughMaterial => UseEnglish ? En_UI_EquipNotEnoughMaterial : "材料不足";
        public static string UI_EquipNotEnoughGold => UseEnglish ? En_UI_EquipNotEnoughGold : "第纳尔不足";
        public static string UI_EquipNotEnoughEnergy => UseEnglish ? En_UI_EquipNotEnoughEnergy : "体力不足";
        public static string UI_EquipGoldOnly => UseEnglish ? En_UI_EquipGoldOnly : "该装备只能用第纳尔定制";
        public static string Order_SelectOrder => UseEnglish ? En_Order_SelectOrder : "请先选择一个订单";
        public static string Order_NoOrderData => UseEnglish ? En_Order_NoOrderData : "无法获取订单数据";
        public static string Order_NoCrafting => UseEnglish ? En_Order_NoCrafting : "无法获取锻造数据";
        public static string Order_NoBehavior => UseEnglish ? En_Order_NoBehavior : "无法获取锻造行为";
        public static string Order_NoHero => UseEnglish ? En_Order_NoHero : "无法获取当前锻造英雄";
        public static string Order_NoTemplate => UseEnglish ? En_Order_NoTemplate : "无法获取当前武器模板";
        public static string Order_TemplateInvalid => UseEnglish ? En_Order_TemplateInvalid : "订单武器模板无效";
        public static string Order_NoValidSlots => UseEnglish ? En_Order_NoValidSlots : "订单模板无有效槽位";
        public static string Order_Complete => UseEnglish ? En_Order_Complete : "已找到满足订单的配件组合，总配件等级：{0}（未证明全局最优）";
        public static string Order_EmptySlots => UseEnglish ? En_Order_EmptySlots : "（空槽位{0}个）";
        public static string Order_ApplyFailed => UseEnglish ? En_Order_ApplyFailed : "应用配装失败: ";
        public static string Order_LowerBetter => UseEnglish ? En_Order_LowerBetter : "(越低越好)";
        public static string Order_ClosestMatch => UseEnglish ? En_Order_ClosestMatch : "未确认满足订单，已应用近似/兜底候选（总配件等级：{0}，未证明最优）";
        public static string Order_Calculating => UseEnglish ? En_Order_Calculating : "正在用近似模型搜索满足订单的配件组合...";
        public static string Order_NoCombination => UseEnglish ? En_Order_NoCombination : "未找到任何可用组合";

        // ================================================================
        //  品质概率Tooltip
        // ================================================================

        public static string Tip_QualityProbability => UseEnglish ? En_Tip_QualityProbability : "锻造品质概率";
        public static string Tip_DataNotReady => UseEnglish ? En_Tip_DataNotReady : "数据未就绪";
        public static string Tip_CalcFailed => UseEnglish ? En_Tip_CalcFailed : "计算失败";
        public static string Tip_CalcError => UseEnglish ? En_Tip_CalcError : "概率计算异常";
        public static string Tip_DebugField => UseEnglish ? En_Tip_DebugField : "调试1 反射字段";
        public static string Tip_DebugCrafting => UseEnglish ? En_Tip_DebugCrafting : "调试2 Crafting实例";
        public static string Tip_DebugDesign => UseEnglish ? En_Tip_DebugDesign : "调试3 武器设计";
        public static string Tip_NotFound => UseEnglish ? En_Tip_NotFound : "未找到";
        public static string Tip_Empty => UseEnglish ? En_Tip_Empty : "空";
        public static string Tip_CraftingBehavior => UseEnglish ? En_Tip_CraftingBehavior : "锻造行为";
        public static string Tip_Craftsman => UseEnglish ? En_Tip_Craftsman : "工匠角色";
        public static string Tip_ProbMethod => UseEnglish ? En_Tip_ProbMethod : "概率方法";
        public static string Tip_SmithingModel => UseEnglish ? En_Tip_SmithingModel : "锻造模型";
        public static string Quality_Common => UseEnglish ? En_Quality_Common : "普通";
        public static string Quality_CommonPrefix => UseEnglish ? En_Quality_CommonPrefix : "普通的";
        public static string Quality_NoModifier => UseEnglish ? En_Quality_NoModifier : "[无对应修饰符:{0}]";
        public static string Quality_NameNull => UseEnglish ? En_Quality_NameNull : "[修饰符名为空:{0}]";
        public static string Quality_TextError => UseEnglish ? En_Quality_TextError : "[文本错误:{0}]";
        public static string Quality_TextEmpty => UseEnglish ? En_Quality_TextEmpty : "[文本为空:{0}]";
        public static string Quality_ReadError => UseEnglish ? En_Quality_ReadError : "[读取异常:{0}]";

        // ================================================================
        //  武器价值
        // ================================================================

        public static string UI_Value => UseEnglish ? En_UI_Value : "价值";

        // ================================================================
        //  商店Tooltip熔炼产物
        // ================================================================

        public static string Tip_SmeltingYield => UseEnglish ? En_Tip_SmeltingYield : "熔炼产物: ";
        public static string Tip_ItemCulture => UseEnglish ? En_Tip_ItemCulture : "文化: ";
        public static string Culture_None => UseEnglish ? En_Culture_None : "无文化";
        public static string Tip_PartCulture => UseEnglish ? En_Tip_PartCulture : "文化: ";

        // ================================================================
        //  解锁配件
        // ================================================================

        public static string Unlock_EnterCampaign => UseEnglish ? En_Unlock_EnterCampaign : "请先进入战役存档再使用此功能";
        public static string Unlock_NotSupported => UseEnglish ? En_Unlock_NotSupported : "当前存档不支持锻造功能";
        public static string Unlock_MethodMissing => UseEnglish ? En_Unlock_MethodMissing : "找不到解锁方法";
        public static string Unlock_Error => UseEnglish ? En_Unlock_Error : "解锁配件时出错（已解锁{0}个）: ";
        public static string Unlock_Done => UseEnglish ? En_Unlock_Done : "已解锁全部 {0} 个锻造配件！";

        // ================================================================
        //  预览助手
        // ================================================================

        public static string Preview_TemplateMissing => UseEnglish ? En_Preview_TemplateMissing : "武器模板不存在：{0}";
        public static string Preview_PartSkipped => UseEnglish ? En_Preview_PartSkipped : "部件失效已跳过：{0}";
        public static string Preview_MissingPart => UseEnglish ? En_Preview_MissingPart : "配方缺少必填部件：{0}";

        // ================================================================
        //  SubModule
        // ================================================================

        public static string Sub_ModLoaded => UseEnglish ? En_Sub_ModLoaded : "[{0} v{1}] 锻造模组已成功加载！";

        // ================================================================
        //  体力恢复（野外）
        // ================================================================

        /// <summary>野外体力恢复到满值时的提示。{0} = 当前体力，{1} = 上限</summary>
        public static string Stamina_OutdoorFull => UseEnglish ? En_Stamina_OutdoorFull : "锻造体力已恢复满（{0}/{1}）";

        // ================================================================
        //  屏幕提示 / 弹窗
        // ================================================================

        /// <summary>物品重命名：MCM 里关掉了该功能</summary>
        public static string Rename_DisabledByMcm => UseEnglish ? En_Rename_DisabledByMcm : "物品重命名已在 MCM（锻造辅助）中关闭";
        /// <summary>物品重命名：目标不是玩家锻造武器</summary>
        public static string Rename_NotCrafted => UseEnglish ? En_Rename_NotCrafted : "当前不是锻造武器";
        /// <summary>物品重命名：弹窗标题</summary>
        public static string Rename_Title => UseEnglish ? En_Rename_Title : "重命名锻造武器";
        /// <summary>物品重命名：弹窗输入提示</summary>
        public static string Rename_Prompt => UseEnglish ? En_Rename_Prompt : "请输入新的武器名称：";
        /// <summary>物品重命名：输入为空时的校验提示</summary>
        public static string Rename_NameEmpty => UseEnglish ? En_Rename_NameEmpty : "名称不能为空";
        /// <summary>物品重命名：失败前缀</summary>
        public static string Rename_Failed => UseEnglish ? En_Rename_Failed : "重命名失败：";
        /// <summary>物品重命名：成功提示。{0} = 新名字</summary>
        public static string Rename_Done => UseEnglish ? En_Rename_Done : "已重命名为：{0}";

        /// <summary>装备制作：名字检索弹窗标题</summary>
        public static string Search_Title => UseEnglish ? En_Search_Title : "按名字检索装备";
        /// <summary>装备制作：名字检索弹窗正文</summary>
        public static string Search_Prompt => UseEnglish ? En_Search_Prompt : "输入关键词，只显示名字里含它的装备。\n留空并确定 = 取消检索。\n（只在当前种类「{0}」里查找）";
        /// <summary>装备制作：检索框打开失败</summary>
        public static string Search_OpenFailed => UseEnglish ? En_Search_OpenFailed : "[SmithMod] 检索框打开失败：";
        /// <summary>装备制作：已取消名字检索。{0} = 列表件数</summary>
        public static string Search_Cancelled => UseEnglish ? En_Search_Cancelled : "[SmithMod] 已取消名字检索（共 {0} 件）";
        /// <summary>装备制作：当前种类无匹配。{0} = 种类名，{1} = 关键词</summary>
        public static string Search_NoMatch => UseEnglish ? En_Search_NoMatch : "[SmithMod] 当前种类「{0}」里没有名字含「{1}」的装备（检索仍生效，再点按钮清空即可恢复）";
        /// <summary>装备制作：名字检索已应用。{0} = 关键词，{1} = 件数</summary>
        public static string Search_Applied => UseEnglish ? En_Search_Applied : "[SmithMod] 名字检索：{0}（共 {1} 件）";

        /// <summary>装备制作：第纳尔不足（详情）。{0} = 需要，{1} = 当前持有</summary>
        public static string Equip_GoldNotEnough => UseEnglish ? En_Equip_GoldNotEnough : "第纳尔不足：需要 {0}，当前 {1}";
        /// <summary>装备制作：金币定制成功。{0} = 物品名，{1} = 花费</summary>
        public static string Equip_CraftedWithGold => UseEnglish ? En_Equip_CraftedWithGold : "制作成功：{0}，消耗 {1} 第纳尔";
        /// <summary>装备制作：材料不足已取消</summary>
        public static string Equip_MaterialShort => UseEnglish ? En_Equip_MaterialShort : "材料不足，已取消制作（未扣除任何材料与体力）";
        /// <summary>装备制作：未生成独立实例（按无词缀产出）</summary>
        public static string Equip_NoAffixInstance => UseEnglish ? En_Equip_NoAffixInstance : "本件未能生成独立实例，已按「无词缀」产出（装备本身不受影响）";
        /// <summary>装备制作：材料锻造成功。{0} = 物品名，{1} = 品质名，{2} = 体力消耗</summary>
        public static string Equip_CraftedWithMaterial => UseEnglish ? En_Equip_CraftedWithMaterial : "锻造成功：{0}（{1}），消耗 {2} 体力";
        /// <summary>装备制作：制作失败前缀</summary>
        public static string Equip_CraftFailed => UseEnglish ? En_Equip_CraftFailed : "制作失败：";
        /// <summary>装备制作：模式切换失败</summary>
        public static string Equip_SwitchFailed => UseEnglish ? En_Equip_SwitchFailed : "[SmithMod] 装备制作切换失败: ";

        /// <summary>重铸：一键全部升满——确认框标题</summary>
        public static string Recast_MaxAllTitle => UseEnglish ? En_Recast_MaxAllTitle : "一键全部升满";
        /// <summary>重铸：一键全部升满——确认框正文。{0} = 件数，{1} = 总价</summary>
        public static string Recast_MaxAllConfirm => UseEnglish ? En_Recast_MaxAllConfirm : "将 {0} 件装备升至各自最高品质，共花费 {1} 第纳尔。是否确认？";
        /// <summary>重铸：所有装备已最高品质</summary>
        public static string Recast_AllMaxQuality => UseEnglish ? En_Recast_AllMaxQuality : "[SmithMod] 全部装备均已达到最高品质（或暂无可重铸装备）";
        /// <summary>重铸：一键升满时第纳尔不足</summary>
        public static string Recast_MaxAllNoGold => UseEnglish ? En_Recast_MaxAllNoGold : "[SmithMod] 第纳尔不足，无法全部升满";
        /// <summary>重铸：一键升满完成。{0} = 件数，{1} = 总花费</summary>
        public static string Recast_MaxAllDone => UseEnglish ? En_Recast_MaxAllDone : "[SmithMod] 已将 {0} 件装备升至最高品质，花费 {1} 第纳尔";
        /// <summary>重铸：一键升满失败前缀</summary>
        public static string Recast_MaxAllFailed => UseEnglish ? En_Recast_MaxAllFailed : "[SmithMod] 一键升满失败：";

        // ================================================================
        //  铁匠铺界面文本
        // ================================================================

        /// <summary>装备制作：未选择装备时的难度文本</summary>
        public static string Equip_NoSelection => UseEnglish ? En_Equip_NoSelection : "未选择装备";
        /// <summary>装备制作：全部种类</summary>
        public static string Equip_AllCategories => UseEnglish ? En_Equip_AllCategories : "全部";
        /// <summary>装备制作：名字检索按钮（未检索时）</summary>
        public static string Equip_SearchButton => UseEnglish ? En_Equip_SearchButton : "按名字检索";
        /// <summary>装备制作：名字检索按钮（已检索时）。{0} = 关键词</summary>
        public static string Equip_SearchButtonActive => UseEnglish ? En_Equip_SearchButtonActive : "检索: {0}";
        /// <summary>重铸/装备制作：主按钮文本——金币定制</summary>
        public static string Equip_MainActionGold => UseEnglish ? En_Equip_MainActionGold : "制作";
        /// <summary>重铸/装备制作：主按钮文本——材料锻造</summary>
        public static string Equip_MainActionMaterial => UseEnglish ? En_Equip_MainActionMaterial : "锻造";
        /// <summary>装备制作：金币定制开关（开）</summary>
        public static string Equip_GoldToggleOn => UseEnglish ? En_Equip_GoldToggleOn : "使用第纳尔定制：开";
        /// <summary>装备制作：金币定制开关（关）</summary>
        public static string Equip_GoldToggleOff => UseEnglish ? En_Equip_GoldToggleOff : "使用第纳尔定制：关";
        /// <summary>装备制作：体力文本。{0} = 当前，{1} = 消耗</summary>
        public static string Equip_EnergyText => UseEnglish ? En_Equip_EnergyText : "体力：{0} / {1}";
        /// <summary>装备制作：技能值文本。{0} = 技能值</summary>
        public static string Equip_SkillText => UseEnglish ? En_Equip_SkillText : "技能 {0}";
        /// <summary>装备制作：锻造难度文本。{0} = 当前难度，{1} = 最大难度，{2} = 技能值</summary>
        public static string Equip_DifficultyText => UseEnglish ? En_Equip_DifficultyText : "锻造难度 {0}/{1}（技能 {2}）";

        /// <summary>等阶筛选按钮：全部。{0} = 等阶标签（如 T3）</summary>
        public static string Sort_TierAll => UseEnglish ? En_Sort_TierAll : "等阶: 全部";
        /// <summary>等阶筛选按钮：指定等阶。{0} = 等阶标签（如 T3）</summary>
        public static string Sort_TierValue => UseEnglish ? En_Sort_TierValue : "等阶: {0}";
        /// <summary>价格排序按钮：默认</summary>
        public static string Sort_PriceDefault => UseEnglish ? En_Sort_PriceDefault : "价格: 默认";
        /// <summary>价格排序按钮：升序</summary>
        public static string Sort_PriceAsc => UseEnglish ? En_Sort_PriceAsc : "价格: 升序";
        /// <summary>价格排序按钮：降序</summary>
        public static string Sort_PriceDesc => UseEnglish ? En_Sort_PriceDesc : "价格: 降序";
        /// <summary>排序按钮：属性降序</summary>
        public static string Sort_StatDesc => UseEnglish ? En_Sort_StatDesc : "属性: 降序";

        /// <summary>装备制作：种类——头盔</summary>
        public static string Cat_HeadArmor => UseEnglish ? En_Cat_HeadArmor : "头盔";
        /// <summary>装备制作：种类——护甲</summary>
        public static string Cat_BodyArmor => UseEnglish ? En_Cat_BodyArmor : "护甲";
        /// <summary>装备制作：种类——护腿</summary>
        public static string Cat_LegArmor => UseEnglish ? En_Cat_LegArmor : "护腿";
        /// <summary>装备制作：种类——护手</summary>
        public static string Cat_HandArmor => UseEnglish ? En_Cat_HandArmor : "护手";
        /// <summary>装备制作：种类——披风</summary>
        public static string Cat_Cape => UseEnglish ? En_Cat_Cape : "披风";
        /// <summary>装备制作：种类——弓弩</summary>
        public static string Cat_Bow => UseEnglish ? En_Cat_Bow : "弓弩";
        /// <summary>装备制作：种类——箭矢弩矢</summary>
        public static string Cat_Ammo => UseEnglish ? En_Cat_Ammo : "箭矢弩矢";
        /// <summary>装备制作：种类——盾牌</summary>
        public static string Cat_Shield => UseEnglish ? En_Cat_Shield : "盾牌";
        /// <summary>装备制作：种类——马铠</summary>
        public static string Cat_HorseHarness => UseEnglish ? En_Cat_HorseHarness : "马铠";
        /// <summary>装备制作：种类——旗帜</summary>
        public static string Cat_Banner => UseEnglish ? En_Cat_Banner : "旗帜";
        /// <summary>装备制作：种类——杂项</summary>
        public static string Cat_Misc => UseEnglish ? En_Cat_Misc : "杂项";

        // ================================================================
        //  装备制作界面：排序选项 / 属性名 / 类型名
        // ================================================================

        /// <summary>等阶筛选下拉：全部等阶</summary>
        public static string Sort_AllTiersOption => UseEnglish ? En_Sort_AllTiersOption : "全部等阶";
        /// <summary>价格排序下拉：默认排序</summary>
        public static string Sort_DefaultOption => UseEnglish ? En_Sort_DefaultOption : "默认排序";
        /// <summary>价格排序下拉：属性降序</summary>
        public static string Sort_StatDescOption => UseEnglish ? En_Sort_StatDescOption : "属性降序";
        /// <summary>价格排序下拉：价格升序</summary>
        public static string Sort_PriceAscOption => UseEnglish ? En_Sort_PriceAscOption : "价格升序";
        /// <summary>价格排序下拉：价格降序</summary>
        public static string Sort_PriceDescOption => UseEnglish ? En_Sort_PriceDescOption : "价格降序";

        public static string Stat_Price => UseEnglish ? En_Stat_Price : "价格";
        public static string Stat_Weight => UseEnglish ? En_Stat_Weight : "重量";
        public static string Stat_Tier => UseEnglish ? En_Stat_Tier : "等阶";
        public static string Stat_Damage => UseEnglish ? En_Stat_Damage : "伤害";
        public static string Stat_SwingSpeed => UseEnglish ? En_Stat_SwingSpeed : "挥击速度";
        public static string Stat_ThrustSpeed => UseEnglish ? En_Stat_ThrustSpeed : "戳击速度";
        public static string Stat_WeaponLength => UseEnglish ? En_Stat_WeaponLength : "武器长度";
        public static string Stat_Handling => UseEnglish ? En_Stat_Handling : "操控性";
        public static string Stat_MissileDamage => UseEnglish ? En_Stat_MissileDamage : "弹药伤害";
        public static string Stat_MissileSpeed => UseEnglish ? En_Stat_MissileSpeed : "弹速";
        public static string Stat_Accuracy => UseEnglish ? En_Stat_Accuracy : "精度";
        public static string Stat_Ammo => UseEnglish ? En_Stat_Ammo : "弹药量";
        public static string Stat_StackCount => UseEnglish ? En_Stat_StackCount : "数量";
        public static string Stat_HeadArmor => UseEnglish ? En_Stat_HeadArmor : "头部护甲";
        public static string Stat_BodyArmor => UseEnglish ? En_Stat_BodyArmor : "身体护甲";
        public static string Stat_LegArmor => UseEnglish ? En_Stat_LegArmor : "腿部护甲";
        public static string Stat_ArmArmor => UseEnglish ? En_Stat_ArmArmor : "手臂护甲";
        public static string Stat_SpeedPenalty => UseEnglish ? En_Stat_SpeedPenalty : "速度惩罚";
        public static string Stat_HitPoints => UseEnglish ? En_Stat_HitPoints : "生命值";
        public static string Stat_ArmorValue => UseEnglish ? En_Stat_ArmorValue : "护甲值";
        public static string Stat_Resistance => UseEnglish ? En_Stat_Resistance : "抗击打";
        public static string Stat_BannerLevel => UseEnglish ? En_Stat_BannerLevel : "旗帜等级";
        public static string Stat_BannerEffect => UseEnglish ? En_Stat_BannerEffect : "旗帜效果";
        public static string Stat_EffectDesc => UseEnglish ? En_Stat_EffectDesc : "效果描述";

        public static string Type_OneHanded => UseEnglish ? En_Type_OneHanded : "单手武器";
        public static string Type_TwoHanded => UseEnglish ? En_Type_TwoHanded : "双手武器";
        public static string Type_Polearm => UseEnglish ? En_Type_Polearm : "长杆武器";
        public static string Type_Bow => UseEnglish ? En_Type_Bow : "弓";
        public static string Type_Crossbow => UseEnglish ? En_Type_Crossbow : "弩";
        public static string Type_Arrows => UseEnglish ? En_Type_Arrows : "箭矢";
        public static string Type_Bolts => UseEnglish ? En_Type_Bolts : "弩矢";
        public static string Type_Horse => UseEnglish ? En_Type_Horse : "坐骑";
        public static string Type_HorseHarness => UseEnglish ? En_Type_HorseHarness : "马甲";
        public static string Type_Thrown => UseEnglish ? En_Type_Thrown : "投掷武器";

        /// <summary>装备重量文本。{0} = 重量值</summary>
        public static string Equip_WeightText => UseEnglish ? En_Equip_WeightText : "{0} 重量";

        // ================================================================
        //  品质名 / 金币精炼 / 角色排序 / 命名修复
        // ================================================================

        /// <summary>顶栏标签：装备制作</summary>
        public static string UI_EquipmentCraft => UseEnglish ? En_UI_EquipmentCraft : "装备制作";
        /// <summary>装备制作：金币定制标签（不带开关状态）</summary>
        public static string Equip_GoldCustomizeLabel => UseEnglish ? En_Equip_GoldCustomizeLabel : "使用第纳尔定制";
        /// <summary>装备制作：选择装备种类弹窗标题</summary>
        public static string Equip_SelectCategory => UseEnglish ? En_Equip_SelectCategory : "选择装备种类";
        /// <summary>难度柱顶部标签</summary>
        public static string Equip_DifficultyLabel => UseEnglish ? En_Equip_DifficultyLabel : "难度";

        /// <summary>品质名：破损</summary>
        public static string Quality_Poor => UseEnglish ? En_Quality_Poor : "破损";
        /// <summary>品质名：劣质</summary>
        public static string Quality_Inferior => UseEnglish ? En_Quality_Inferior : "劣质";
        /// <summary>品质名：精良</summary>
        public static string Quality_Fine => UseEnglish ? En_Quality_Fine : "精良";
        /// <summary>品质名：极品</summary>
        public static string Quality_Masterwork => UseEnglish ? En_Quality_Masterwork : "极品";
        /// <summary>品质名：传奇</summary>
        public static string Quality_Legendary => UseEnglish ? En_Quality_Legendary : "传奇";

        /// <summary>金币精炼 / 主按钮：购买</summary>
        public static string UI_Buy => UseEnglish ? En_UI_Buy : "购买";
        /// <summary>金币精炼开关（开）</summary>
        public static string Refine_GoldToggleOn => UseEnglish ? En_Refine_GoldToggleOn : "使用第纳尔：开";
        /// <summary>金币精炼开关（关）</summary>
        public static string Refine_GoldToggleOff => UseEnglish ? En_Refine_GoldToggleOff : "使用第纳尔：关";

        /// <summary>工匠排序：锻造等级升序</summary>
        public static string HeroSort_Asc => UseEnglish ? En_HeroSort_Asc : "锻造等级升序";
        /// <summary>工匠排序：锻造等级降序</summary>
        public static string HeroSort_Desc => UseEnglish ? En_HeroSort_Desc : "锻造等级降序";

        /// <summary>命名修复：需要先进入战役存档</summary>
        public static string NameFix_EnterCampaign => UseEnglish ? En_NameFix_EnterCampaign : "[SmithMod] 需要先进入战役存档再使用该按钮";
        /// <summary>命名修复：已修复。{0} = 修复件数，{1} = 检查件数</summary>
        public static string NameFix_Done => UseEnglish ? En_NameFix_Done : "[SmithMod] 已修复 {0} 件装备的重复品质前缀（共检查 {1} 件）";
        /// <summary>命名修复：未发现重复。{0} = 检查件数</summary>
        public static string NameFix_None => UseEnglish ? En_NameFix_None : "[SmithMod] 未发现重复品质前缀（共检查 {0} 件）";
        /// <summary>命名修复：失败前缀</summary>
        public static string NameFix_Failed => UseEnglish ? En_NameFix_Failed : "[SmithMod] 修复装备名层叠失败：";

        /// <summary>装备制作成功提示里的品质描述：有词缀时显示评分。{0} = 评分</summary>
        public static string Equip_AffixQualityText => UseEnglish ? En_Equip_AffixQualityText : "词缀 评分 {0}";

        /// <summary>左下角金额行前缀（普通模式）。{0} = 当前金额</summary>
        public static string Gold_PlayerPrefix => UseEnglish ? En_Gold_PlayerPrefix : "玩家的金额：{0}";
        /// <summary>
        /// 把 prefab XML 里写死的中文换成**当前界面语言**的文本。
        /// ⚠️ prefab 的 `Text` 属性**不解析** `{=key}`（写 `{=str_xx}English` 会原样显示花括号）
        /// ⇒ prefab 文本只能在生成时求值：UIExtenderEx 每个界面重新打开都会重新生成 XML，
        /// 所以「打开界面那一刻读一次」就够；切换语言后重开该界面即生效。
        /// ⚠️ 长词必须先替换：先替「重铸」会把「确认重铸 / 选择重铸品质」拆成「确认Recast」。
        /// </summary>
        public static string LocalizeXml(string xml)
        {
            if (string.IsNullOrEmpty(xml))
                return xml;

            xml = xml.Replace("选择重铸品质", UI_SelectQuality);
            xml = xml.Replace("确认重铸", UI_ConfirmRecast);
            xml = xml.Replace("一键全部升满", Recast_MaxAllTitle);
            xml = xml.Replace("选择装备种类", Equip_SelectCategory);
            xml = xml.Replace("使用第纳尔定制", Equip_GoldCustomizeLabel);
            xml = xml.Replace("装备列表", UI_EquipmentList);
            xml = xml.Replace("装备制作", UI_EquipmentCraft);
            xml = xml.Replace("目标", UI_RecastTarget);
            xml = xml.Replace("平民", UI_RecastCivilian);
            xml = xml.Replace("战斗", UI_RecastBattle);
            xml = xml.Replace("潜行", UI_RecastStealth);
            xml = xml.Replace("重铸", UI_Recast);
            xml = xml.Replace("取消", Common_Cancel);
            xml = xml.Replace("难度", Equip_DifficultyLabel);
            xml = xml.Replace("重命名", Common_Rename);
            return xml;
        }

        /// <summary>左下角金额行（金币精炼模式）。{0} = 本次消耗，{1} = 当前金额</summary>
        public static string Gold_BuyCost => UseEnglish ? En_Gold_BuyCost : "购买消耗：{0}    玩家的金额：{1}";
    }
}
