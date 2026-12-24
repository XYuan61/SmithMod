using System.Runtime.InteropServices;

namespace SmithMod
{
    /// <summary>
    /// 独立键盘输入检测，直接调用Windows API，不依赖游戏输入系统
    /// </summary>
    public static class KeyboardInput
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        // 虚拟键码
        private const int VK_RETURN = 0x0D;
        private const int VK_SPACE = 0x20;
        private const int VK_ESCAPE = 0x1B;

        /// <summary>
        /// 检测按键是否按下
        /// </summary>
        private static bool IsKeyPressed(int vKey)
        {
            return (GetAsyncKeyState(vKey) & 0x8000) != 0;
        }

        /// <summary>
        /// 回车键按下
        /// </summary>
        public static bool IsEnterPressed() => IsKeyPressed(VK_RETURN);

        /// <summary>
        /// 空格键按下
        /// </summary>
        public static bool IsSpacePressed() => IsKeyPressed(VK_SPACE);

        /// <summary>
        /// ESC键按下
        /// </summary>
        public static bool IsEscPressed() => IsKeyPressed(VK_ESCAPE);
    }
}
