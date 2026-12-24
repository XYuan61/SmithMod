using Bannerlord.UIExtenderEx.Attributes;
using SmithMod.Data;
using System;
using TaleWorlds.Library;
using SmithMod.Helpers;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;

namespace SmithMod.GUI.ViewModels
{
    /// <summary>
    /// 配方列表项视图模型
    /// 继承官方WeaponDesignSelectorVM，原生预览、选中逻辑直接复用
    /// </summary>
    public class RecipeItemVM : WeaponDesignSelectorVM
    {
        private readonly CraftingRecipeData _recipe;
        private string _recipeName;
        private string _templateId;
        private string _templateName;

        /// <summary>
        /// 底层配方数据对象（只读）
        /// </summary>
        public CraftingRecipeData Recipe => _recipe;

        /// <summary>
        /// 配方唯一ID（用于存档读写）
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// 构造函数：调用基类原生构造，自动生成武器预览
        /// </summary>
        public RecipeItemVM(CraftingRecipeData recipe, Action<WeaponDesignSelectorVM> onSelect)
            : base(CreateWeaponDesignWithLog(recipe), onSelect)
        {
            // 阶段2：基类构造执行完成，进入子类构造体
            DebugLog.Info("[SmithMod][RecipeItemVM] 阶段2: 基类WeaponDesignSelectorVM构造完成");

            // 步骤2.1 赋值底层配方数据
            _recipe = recipe;
            DebugLog.Info($"[SmithMod][RecipeItemVM] 步骤2.1: _recipe字段赋值完成，是否为空 = {_recipe == null}");

            // 步骤2.2 赋值配方ID
            Id = recipe.RecipeId;
            DebugLog.Info($"[SmithMod][RecipeItemVM] 步骤2.2: Id赋值完成 = {Id ?? "null"}");

            // 步骤2.3 赋值配方名称（同步基类Name）
            RecipeName = recipe.RecipeName;
            DebugLog.Info($"[SmithMod][RecipeItemVM] 步骤2.3: RecipeName赋值完成 = {RecipeName ?? "null"}");

            // 步骤2.4 赋值模板ID
            TemplateId = recipe.WeaponTemplateId;
            DebugLog.Info($"[SmithMod][RecipeItemVM] 步骤2.4: TemplateId赋值完成 = {TemplateId ?? "null"}");

            // 步骤2.5 赋值模板名称
            TemplateName = recipe.WeaponTemplateId;
            DebugLog.Info($"[SmithMod][RecipeItemVM] 步骤2.5: TemplateName赋值完成 = {TemplateName ?? "null"}");

            // 阶段3：全部构造完成
            DebugLog.Info($"[SmithMod][RecipeItemVM] 阶段3: 整体构造完成 - {recipe?.RecipeName ?? "null"}");
        }

        /// <summary>
        /// 带日志的WeaponDesign生成包装（基类参数计算阶段执行）
        /// 纯日志定位用，不修改原逻辑
        /// </summary>
        private static WeaponDesign CreateWeaponDesignWithLog(CraftingRecipeData recipe)
        {
            // 阶段1：进入基类参数计算
            DebugLog.Info($"[SmithMod][RecipeItemVM] 阶段1: 开始生成WeaponDesign，配方名 = {recipe?.RecipeName ?? "null"}, 模板ID = {recipe?.WeaponTemplateId ?? "null"}");

            // 调用原Helper方法
            WeaponDesign design = CraftingPreviewHelper.CreateSafeWeaponDesign(recipe);

            DebugLog.Info($"[SmithMod][RecipeItemVM] 阶段1: WeaponDesign生成完成，是否为空 = {design == null}");
            return design;
        }

        #region 自定义业务属性
        /// <summary>
        /// 配方显示名称，变更时自动同步UI绑定的Name属性
        /// </summary>
        [DataSourceProperty]
        public string RecipeName
        {
            get => _recipeName;
            set
            {
                if (_recipeName != value)
                {
                    _recipeName = value;
                    // 同步基类Name属性，保证UI绑定生效
                    base.Name = value;
                    OnPropertyChanged(nameof(RecipeName));
                    OnPropertyChanged(nameof(Name));
                }
            }
        }

        [DataSourceProperty]
        public string TemplateId
        {
            get => _templateId;
            set
            {
                if (_templateId != value)
                {
                    _templateId = value;
                    OnPropertyChanged(nameof(TemplateId));
                }
            }
        }

        [DataSourceProperty]
        public string TemplateName
        {
            get => _templateName;
            set
            {
                if (_templateName != value)
                {
                    _templateName = value;
                    OnPropertyChanged(nameof(TemplateName));
                }
            }
        }
        #endregion
    }
}