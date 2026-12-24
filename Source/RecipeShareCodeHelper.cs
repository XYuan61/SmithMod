using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using SmithMod.Data;

namespace SmithMod.Helpers
{
    /// <summary>
    /// 配方分享码编解码工具
    /// 原始格式：版本号|模板ID|槽位类型:部件ID:缩放|槽位类型:部件ID:缩放|...|配方名称
    /// 输出URL安全Base64字符串，兼容聊天/文档复制粘贴
    /// </summary>
    public static class RecipeShareCodeHelper
    {
        private const char Separator = '|';
        private const char PieceSeparator = ':';
        private const int CurrentVersion = 1;

        /// <summary>
        /// 将配方数据编码为分享码字符串
        /// </summary>
        public static string EncodeRecipe(CraftingRecipeData recipe)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.WeaponTemplateId) || recipe.Pieces == null || recipe.Pieces.Count == 0)
                return string.Empty;

            List<string> pieceParts = new List<string>();
            foreach (CraftingPieceSlotData slot in recipe.Pieces)
            {
                // 编码格式：槽位类型:部件ID:缩放值
                pieceParts.Add($"{slot.PieceType}{PieceSeparator}{slot.PieceId}{PieceSeparator}{slot.Scale}");
            }

            string pieceStr = string.Join(Separator.ToString(), pieceParts);
            string recipeName = string.IsNullOrWhiteSpace(recipe.RecipeName) ? ModText.Common_UnnamedRecipe : recipe.RecipeName.Trim();

            // 拼接原始明文
            string raw = string.Join(Separator.ToString(),
                CurrentVersion,
                recipe.WeaponTemplateId,
                pieceStr,
                recipeName);

            // 转为URL安全Base64，去除填充符避免复制截断
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(raw);
            string base64 = Convert.ToBase64String(bytes);
            return base64.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>
        /// 从分享码解码还原配方数据
        /// 解码后直接兼容 CraftingRecipeData 结构，可直接传入 RecipeManager.AddRecipe
        /// </summary>
        public static bool TryDecodeRecipe(string shareCode, out CraftingRecipeData recipe, out string errorMessage)
        {
            recipe = null;
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(shareCode))
            {
                errorMessage = ModText.Share_Empty;
                return false;
            }

            try
            {
                // 还原标准Base64格式
                string code = shareCode.Trim().Replace('-', '+').Replace('_', '/');
                int padding = 4 - (code.Length % 4) % 4;
                if (padding < 4)
                    code += new string('=', padding);

                byte[] bytes = Convert.FromBase64String(code);
                string raw = System.Text.Encoding.UTF8.GetString(bytes);
                string[] parts = raw.Split(Separator);

                // 基础格式校验：版本 + 模板 + 至少1个部件段 + 名称
                if (parts.Length < 4)
                {
                    errorMessage = ModText.Share_Corrupt;
                    return false;
                }

                // 版本校验
                if (!int.TryParse(parts[0], out int version) || version != CurrentVersion)
                {
                    errorMessage = ModText.Share_Version;
                    return false;
                }

                string templateId = parts[1];
                // 校验武器模板是否存在（兼容第三方Mod）
                CraftingTemplate template = MBObjectManager.Instance.GetObject<CraftingTemplate>(templateId);
                if (template == null)
                {
                    errorMessage = string.Format(ModText.Share_TemplateMissing, templateId);
                    return false;
                }

                // 解析部件列表（第2位到倒数第2位为部件段）
                List<CraftingPieceSlotData> pieces = new List<CraftingPieceSlotData>();
                for (int i = 2; i < parts.Length - 1; i++)
                {
                    string piecePart = parts[i];
                    string[] pieceInfo = piecePart.Split(PieceSeparator);
                    if (pieceInfo.Length < 3)
                    {
                        errorMessage = string.Format(ModText.Share_PartDataError, piecePart);
                        return false;
                    }

                    // 解析槽位类型
                    if (!int.TryParse(pieceInfo[0], out int pieceType))
                    {
                        errorMessage = string.Format(ModText.Share_SlotInvalid, pieceInfo[0]);
                        return false;
                    }

                    string pieceId = pieceInfo[1];

                    // 解析缩放值
                    if (!int.TryParse(pieceInfo[2], out int scale))
                    {
                        errorMessage = string.Format(ModText.Share_ScaleInvalid, pieceInfo[2]);
                        return false;
                    }

                    // 校验部件是否存在
                    CraftingPiece piece = MBObjectManager.Instance.GetObject<CraftingPiece>(pieceId);
                    if (piece == null)
                    {
                        errorMessage = string.Format(ModText.Share_PartMissing, pieceId);
                        return false;
                    }

                    // 缩放范围安全校验（兼容C# 7.3，无Math.Clamp），支持0%-1000%缩放
                    int safeScale = scale < 0 ? 0 : (scale > 1000 ? 1000 : scale);

                    pieces.Add(new CraftingPieceSlotData
                    {
                        PieceType = pieceType,
                        PieceId = pieceId,
                        Scale = safeScale
                    });
                }

                string recipeName = parts[parts.Length - 1];
                if (string.IsNullOrWhiteSpace(recipeName))
                    recipeName = ModText.Common_ImportedRecipe;

                // 组装为你现有体系的配方数据
                // 不设置RecipeId，交给RecipeManager.AddRecipe自动生成，确保作为用户配方持久化
                recipe = new CraftingRecipeData
                {
                    RecipeName = recipeName,
                    WeaponTemplateId = templateId,
                    WeaponName = recipeName,
                    Pieces = pieces,
                    SchemaVersion = 2
                };

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ModText.Share_ParseFailed + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// 导出分享码到桌面文本文件
        /// </summary>
        public static string ExportToDesktop(CraftingRecipeData recipe)
        {
            string code = EncodeRecipe(recipe);
            if (string.IsNullOrEmpty(code))
                return string.Empty;

            // 清理文件名非法字符，防止保存失败
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string safeName = string.Join("_", recipe.RecipeName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(safeName))
                safeName = ModText.Common_RecipeShareCode;

            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string suffix = ModText.UseEnglish ? "_sharecode.txt" : "_分享码.txt";
            string fileName = safeName + suffix;
            string fullPath = Path.Combine(desktopPath, fileName);

            File.WriteAllText(fullPath, code);
            return fullPath;
        }
    }
}