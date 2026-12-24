using System;
using System.IO;
using TaleWorlds.Library;

namespace SmithMod
{
    /// <summary>
    /// SmithMod 统一文件路径管理。
    /// 优先用游戏自身的 Common.PlatformFileHelper 定位文档根目录，
    /// 100%与游戏一致，支持玩家迁移文档到D盘等任意重定向。
    /// 数据根目录：文档\Mount and Blade II Bannerlord\Configs\SmithMod\
    /// </summary>
    public static class SmithPaths
    {
        private const string GameDocsFolder = "Mount and Blade II Bannerlord";
        private const string ModFolder = "SmithMod";

        /// <summary>数据根目录：文档\...\Configs\SmithMod</summary>
        public static string RootDir { get; }

        /// <summary>用户配方文件：Root\user_recipes.json</summary>
        public static string UserRecipeFile { get; }

        static SmithPaths()
        {
            try
            {
                string gameDocsRoot = GetGameDocumentsRoot();
                RootDir = Path.Combine(gameDocsRoot, "Configs", ModFolder);
                UserRecipeFile = Path.Combine(RootDir, "user_recipes.json");
                Directory.CreateDirectory(RootDir);
            }
            catch (Exception)
            {
                // 极端兜底：游戏安装目录
                string fallback = Path.Combine(BasePath.Name, "Modules", ModFolder);
                RootDir = fallback;
                UserRecipeFile = Path.Combine(fallback, "user_recipes.json");
            }
        }

        /// <summary>通过游戏 Common.PlatformFileHelper 获取文档根目录，失败回退 SpecialFolder.Personal</summary>
        private static string GetGameDocumentsRoot()
        {
            try
            {
                IPlatformFileHelper helper = Common.PlatformFileHelper;
                if (helper != null)
                {
                    var dir = new PlatformDirectoryPath(PlatformFileType.User, "");
                    var file = new PlatformFilePath(dir, "");
                    string full = helper.GetFileFullPath(file);
                    if (!string.IsNullOrEmpty(full))
                    {
                        string root = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        if (!string.IsNullOrEmpty(root))
                            return root;
                    }
                }
            }
            catch { /* 游戏API不可用时走兜底 */ }

            string docs = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            return Path.Combine(docs, GameDocsFolder);
        }
    }
}
