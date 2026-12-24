using System;
using System.Collections.Generic;
using System.Xml.Serialization;
using TaleWorlds.Core;

namespace SmithMod.Data
{
    [Serializable]
    public class CraftingPieceSlotData
    {
        /// <summary>
        /// 槽位类型（对应官方 CraftingPiece.PieceTypes 枚举）
        /// </summary>
        public int PieceType { get; set; }

        /// <summary>
        /// 部件资源ID
        /// </summary>
        public string PieceId { get; set; }

        /// <summary>
        /// 部件缩放比例
        /// </summary>
        public int Scale { get; set; }
    }

    [Serializable]
    [XmlRoot("CraftingRecipe")]
    public class CraftingRecipeData
    {
        #region 基础标识信息
        /// <summary>
        /// 配方唯一ID
        /// 用户配方为GUID格式，内置预设以 PRESET_ 开头
        /// </summary>
        public string RecipeId { get; set; }

        /// <summary>
        /// 配方显示名称
        /// </summary>
        public string RecipeName { get; set; }

        /// <summary>
        /// 武器模板ID（如 Sword1H、Axe2H、Polearm 等）
        /// </summary>
        public string WeaponTemplateId { get; set; }

        /// <summary>
        /// 保存的武器自定义名称
        /// </summary>
        public string WeaponName { get; set; }
        #endregion

        #region 动态槽位配置（v2 主结构）
        /// <summary>
        /// 通用部件槽位列表
        /// 自动适配所有武器模板的任意槽位组合（刀剑、长杆、斧锤、匕首等）
        /// </summary>
        public List<CraftingPieceSlotData> Pieces { get; set; } = new List<CraftingPieceSlotData>();
        #endregion

        #region 旧版兼容字段（v1 遗留，仅用于存档迁移）
        /// <summary>
        /// 刀刃部件ID（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public string BladePieceId { get; set; }

        /// <summary>
        /// 护手部件ID（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public string GuardPieceId { get; set; }

        /// <summary>
        /// 手柄部件ID（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public string HandlePieceId { get; set; }

        /// <summary>
        /// 柄首/配重部件ID（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public string PommelPieceId { get; set; }

        /// <summary>
        /// 刀刃缩放比例（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public int BladeSize { get; set; }

        /// <summary>
        /// 护手缩放比例（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public int GuardSize { get; set; }

        /// <summary>
        /// 手柄缩放比例（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public int HandleSize { get; set; }

        /// <summary>
        /// 柄首缩放比例（v1遗留，迁移后使用 Pieces 替代）
        /// </summary>
        public int PommelSize { get; set; }
        #endregion

        #region 元数据与版本控制
        /// <summary>
        /// 创建时间（Unix时间戳，单位：秒）
        /// 用于列表倒序排序
        /// </summary>
        public long CreateTimestamp { get; set; }

        /// <summary>
        /// 数据结构版本号
        /// v1：固定4槽位结构；v2：动态槽位通用结构
        /// </summary>
        public int SchemaVersion { get; set; } = 2;
        #endregion

        #region 版本迁移与槽位查询
        /// <summary>
        /// v1 旧存档自动迁移到 v2 动态槽位结构
        /// 幂等设计，多次调用不会重复添加
        /// </summary>
        public void MigrateV1ToV2()
        {
            if (SchemaVersion >= 2)
                return;

            if (Pieces == null)
                Pieces = new List<CraftingPieceSlotData>();

            // 迁移旧字段到动态槽位
            AddSlotIfValid(CraftingPiece.PieceTypes.Blade, BladePieceId, BladeSize);
            AddSlotIfValid(CraftingPiece.PieceTypes.Guard, GuardPieceId, GuardSize);
            AddSlotIfValid(CraftingPiece.PieceTypes.Handle, HandlePieceId, HandleSize);
            AddSlotIfValid(CraftingPiece.PieceTypes.Pommel, PommelPieceId, PommelSize);

            SchemaVersion = 2;
        }

        /// <summary>
        /// 根据槽位类型查询部件ID
        /// </summary>
        public string GetPieceId(CraftingPiece.PieceTypes type)
        {
            if (Pieces == null)
                return null;

            foreach (CraftingPieceSlotData slot in Pieces)
            {
                if (slot.PieceType == (int)type)
                    return slot.PieceId;
            }
            return null;
        }

        /// <summary>
        /// 根据槽位类型查询缩放比例
        /// </summary>
        public int GetPieceScale(CraftingPiece.PieceTypes type)
        {
            if (Pieces == null)
                return 100;

            foreach (CraftingPieceSlotData slot in Pieces)
            {
                if (slot.PieceType == (int)type)
                    return slot.Scale;
            }
            return 100;
        }

        private void AddSlotIfValid(CraftingPiece.PieceTypes type, string pieceId, int scale)
        {
            if (!string.IsNullOrEmpty(pieceId))
            {
                Pieces.Add(new CraftingPieceSlotData
                {
                    PieceType = (int)type,
                    PieceId = pieceId,
                    Scale = scale
                });
            }
        }
        #endregion
    }

    [Serializable]
    [XmlRoot("RecipeSaveRoot")]
    internal class RecipeSaveRoot
    {
        #region 存档根结构
        /// <summary>
        /// 存档格式版本号
        /// </summary>
        public int SchemaVersion { get; set; } = 2;

        /// <summary>
        /// 配方列表容器
        /// </summary>
        [XmlArray("Recipes"), XmlArrayItem("Recipe")]
        public List<CraftingRecipeData> Recipes { get; set; } = new List<CraftingRecipeData>();
        #endregion
    }
}