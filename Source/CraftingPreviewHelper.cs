using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using SmithMod.Data;
using TaleWorlds.ObjectSystem;
using System;
using System.Collections.Generic;

namespace SmithMod.Helpers
{
    public static class CraftingPreviewHelper
    {
        // ==============================================
        // 核心：标准安全构造 WeaponDesign 方法
        // 配方加载、武器预览生成等所有需要原生WeaponDesign的场景统一调用
        // ==============================================
        /// <summary>
        /// 从存档DTO安全构造完整 WeaponDesign 原生实例
        /// 100% 通过原生API查找模板与部件，还原缩放比例，无任何反序列化原生对象操作
        /// </summary>
        public static WeaponDesign CreateSafeWeaponDesign(CraftingRecipeData recipe)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.WeaponTemplateId))
                return null;
            if (recipe.Pieces == null || recipe.Pieces.Count == 0)
                return null;

            CraftingTemplate template = MBObjectManager.Instance.GetObject<CraftingTemplate>(recipe.WeaponTemplateId);
            if (template == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Preview_TemplateMissing, recipe.WeaponTemplateId), Colors.Red));
                return null;
            }

            // 原生标准数组长度：取 PieceTypes 枚举总数（原生 CalculatePivotDistances 依赖这个长度），保持不动
            int totalEnumLength = (int)CraftingPiece.PieceTypes.NumberOfPieceTypes;
            int slotCount = totalEnumLength;
            WeaponDesignElement[] usedPieces = new WeaponDesignElement[slotCount];
            int validCount = 0;
            int maxPieceTypeValue = slotCount - 1;

            // 先给所有槽位填充默认空元素，彻底杜绝空引用异常
            for (int i = 0; i < slotCount; i++)
            {
                CraftingPiece.PieceTypes pieceType = (CraftingPiece.PieceTypes)i;
                usedPieces[i] = WeaponDesignElement.GetInvalidPieceForType(pieceType);
            }

            foreach (CraftingPieceSlotData slotData in recipe.Pieces)
            {
                // 范围校验：防止异常数据导致数组越界
                if (slotData.PieceType < 0 || slotData.PieceType > maxPieceTypeValue)
                    continue;

                CraftingPiece.PieceTypes pieceType = (CraftingPiece.PieceTypes)slotData.PieceType;
                if (!template.IsPieceTypeUsable(pieceType))
                    continue;

                CraftingPiece piece = MBObjectManager.Instance.GetObject<CraftingPiece>(slotData.PieceId);
                if (piece == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Preview_PartSkipped, slotData.PieceId), Colors.Yellow));
                    continue;
                }

                // 兼容C# 7.3，手动实现数值范围限制，支持0%-1000%缩放（覆盖MCM解锁范围）
                int scale = slotData.Scale < 0 ? 0 : (slotData.Scale > 1000 ? 1000 : slotData.Scale);
                usedPieces[(int)pieceType] = WeaponDesignElement.CreateUsablePiece(piece, scale);
                validCount++;
            }

            // 关键校验：模板所有可用槽位必须都有有效值，缺一不可
            foreach (CraftingPiece.PieceTypes type in Enum.GetValues(typeof(CraftingPiece.PieceTypes)))
            {
                if (template.IsPieceTypeUsable(type) && !usedPieces[(int)type].IsValid)
                {
                    InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Preview_MissingPart, type), Colors.Red));
                    return null;
                }
            }

            if (validCount == 0)
                return null;

            string weaponName = string.IsNullOrEmpty(recipe.WeaponName) ? recipe.RecipeName : recipe.WeaponName;
            WeaponDesign safeDesign = new WeaponDesign(
                template,
                new TextObject(weaponName),
                usedPieces,
                recipe.RecipeId);

            return safeDesign;
        }

        // ==============================================
        // 核心：标准安全导出 RecipeData 方法
        // 配方保存、存档写入等所有需要持久化配方的场景统一调用
        // ==============================================
        /// <summary>
        /// 从原生 WeaponDesign 安全导出存档DTO（外部传入名称与ID，稳定版）
        /// 动态遍历模板所有可用槽位，自动兼容2/3/4/5槽等任意武器类型
        /// 与 CreateSafeWeaponDesign 读写对称，保证槽位一一对应
        /// </summary>
        public static CraftingRecipeData CreateRecipeDataFromDesign(WeaponDesign design, string recipeName, string recipeId)
        {
            // 基础空值校验
            if (design == null || design.Template == null)
                return null;

            CraftingTemplate template = design.Template;

            CraftingRecipeData recipe = new CraftingRecipeData
            {
                RecipeId = recipeId,
                WeaponTemplateId = template.StringId,
                WeaponName = recipeName,
                RecipeName = recipeName,
                Pieces = new List<CraftingPieceSlotData>()
            };

            // 与调试统计完全一致的遍历规则：全枚举遍历 + 可用过滤
            foreach (CraftingPiece.PieceTypes pieceType in Enum.GetValues(typeof(CraftingPiece.PieceTypes)))
            {
                // 跳过模板不可用的槽位，不存入无效数据
                if (!template.IsPieceTypeUsable(pieceType))
                    continue;

                // 从原生设计数组中按枚举索引取对应槽位部件
                WeaponDesignElement element = design.UsedPieces[(int)pieceType];
                if (element == null || !element.IsValid || element.CraftingPiece == null)
                    continue;

                // 每条数据显式记录槽位类型，读取时按类型精准回填
                recipe.Pieces.Add(new CraftingPieceSlotData
                {
                    PieceType = (int)pieceType,
                    PieceId = element.CraftingPiece.StringId,
                    Scale = element.ScalePercentage
                });
            }

            return recipe;
        }
    }
}