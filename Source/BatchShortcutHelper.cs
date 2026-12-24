using TaleWorlds.InputSystem;

namespace SmithMod.Utils
{
    /// <summary>
    /// 批量操作快捷键检测工具
    /// 检测 Shift/Ctrl 按键状态，用于批量操作快捷执行
    /// </summary>
    internal static class BatchShortcutHelper
    {
        /// <summary>
        /// 检测是否按住了 Shift 键（左Shift或右Shift）
        /// </summary>
        public static bool IsShiftPressed()
        {
            return Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
        }

        /// <summary>
        /// 检测是否按住了 Ctrl 键（左Ctrl或右Ctrl）
        /// </summary>
        public static bool IsControlPressed()
        {
            return Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
        }

        /// <summary>
        /// 获取快捷键请求的执行数量
        /// </summary>
        /// <param name="maxCount">资源允许的最大数量</param>
        /// <returns>0=无快捷键, 正数=请求执行的数量（已与maxCount取最小值）</returns>
        public static int GetShortcutExecuteCount(int maxCount)
        {
            if (!SmithModSettings.Instance.EnableBatchShortcut)
                return 0;

            // ⚠️ 2026-09-25 变更（维护者要求：「解除传奇锻造不能批量的限制，开启批量功能」）：
            //    原先这里（快捷键）与 `CraftingBulkForgeMixin.ExecuteShowForgeQuantityPanel`（面板）
            //    各堵一处，理由是"**传奇模式下批量路径不经过命名落点，词缀绑不上**"（会产出只在名字上
            //    带前缀、但没有词缀记录的装备）。现在批量路径自己补了绑定那一刀
            //    （`WeaponDesignVMMixin` 的 `WeaponDesign_CreateResultPopup_BulkSuppressPatch` 里调
            //    `AffixHookProxy.BindPendingItem`）⇒ 两处堵点一起撤掉，传奇模式下可以批量。
            //    ⚠️⚠️ **以后再改批量路径，务必确认那一刀还在**；不在了就会重演「有名字、没记录、
            //    读档救不回来」的事故（2026-09-24 那把坏掉的双手斧）。

            if (IsControlPressed())
            {
                // Ctrl + 点击：最大数量
                return maxCount > 0 ? maxCount : 0;
            }

            if (IsShiftPressed())
            {
                // Shift + 点击：使用MCM设置的次数，但不超过最大数量
                int count = SmithModSettings.Instance.ShortcutShiftCount;
                if (count < 1) count = 1;
                if (maxCount > 0 && count > maxCount)
                    count = maxCount;
                return count;
            }

            return 0;
        }
    }
}
