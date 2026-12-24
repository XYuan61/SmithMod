using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using TaleWorlds.Library;
using SmithMod.Data;

namespace SmithMod.Managers
{
    public class RecipeManager
    {
        #region 单例与初始化
        public static RecipeManager Instance { get; private set; }

        /// <summary>
        /// 全局初始化入口，在模组启动时调用一次
        /// </summary>
        public static void Initialize()
        {
            Instance = new RecipeManager();
            Instance.LoadAllRecipes();
        }
        #endregion

        #region 内部字段与路径配置
        public IReadOnlyList<CraftingRecipeData> LoadedRecipes => _loadedRecipes;
        private readonly List<CraftingRecipeData> _loadedRecipes = new List<CraftingRecipeData>();

        private readonly string _userConfigDir;
        private readonly string _userRecipeFile;
        private readonly string _modPresetFile;

        private static readonly JsonSerializerSettings _jsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            DefaultValueHandling = DefaultValueHandling.Include
        };

        /// <summary>
        /// 私有构造函数，初始化所有路径配置
        /// </summary>
        private RecipeManager()
        {
            // 用户可写目录：统一走 SmithPaths（优先游戏API定位文档，支持迁移到D盘）
            _userConfigDir = SmithPaths.RootDir;
            _userRecipeFile = SmithPaths.UserRecipeFile;

            // MOD内置预设目录：只读，随模组分发，永不写入
            string modPath = BasePath.Name;
            _modPresetFile = Path.Combine(modPath, "Modules", "SmithMod", "Presets", "default_recipes.json");
        }
        #endregion

        #region 核心持久化读写
        /// <summary>
        /// 全量加载所有配方（内置预设 + 用户自定义）
        /// 双文件独立读取，互不干扰，自动去重
        /// 按创建时间倒序排列
        /// </summary>
        public void LoadAllRecipes()
        {
            _loadedRecipes.Clear();

            // 1. 加载内置预设配方（只读，仅从MOD目录读取）
            if (File.Exists(_modPresetFile))
            {
                try
                {
                    string json = File.ReadAllText(_modPresetFile);
                    RecipeSaveRoot data = JsonConvert.DeserializeObject<RecipeSaveRoot>(json, _jsonSettings);
                    if (data != null && data.Recipes != null)
                    {
                        // 代码兜底：强制给所有预设配方加上PRESET_前缀，确保过滤绝对生效
                        foreach (CraftingRecipeData recipe in data.Recipes)
                        {
                            if (!recipe.RecipeId.StartsWith("PRESET_"))
                            {
                                recipe.RecipeId = "PRESET_" + recipe.RecipeId;
                            }
                        }
                        _loadedRecipes.AddRange(data.Recipes);
                    }
                }
                catch (Exception ex)
                {
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recipe_PresetLoadFailed + ex.Message, Colors.Red));
                }
            }

            // 2. 加载用户自定义配方（仅从我的文档目录读取）
            if (File.Exists(_userRecipeFile))
            {
                try
                {
                    string json = File.ReadAllText(_userRecipeFile);
                    RecipeSaveRoot data = JsonConvert.DeserializeObject<RecipeSaveRoot>(json, _jsonSettings);
                    if (data != null && data.Recipes != null)
                        _loadedRecipes.AddRange(data.Recipes);
                }
                catch (Exception ex)
                {
                    InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recipe_UserLoadFailed + ex.Message, Colors.Red));
                }
            }

            // ========== 新增：按ID去重，兼容历史遗留的旧存档 ==========
            // 防止旧版本把预设复制进用户文件导致重复
            List<CraftingRecipeData> distinct = _loadedRecipes
                .GroupBy(r => r.RecipeId)
                .Select(g => g.First())
                .ToList();
            _loadedRecipes.Clear();
            _loadedRecipes.AddRange(distinct);
            // ========================================================

            // 3. 按创建时间倒序排序
            _loadedRecipes.Sort((a, b) => b.CreateTimestamp.CompareTo(a.CreateTimestamp));
        }

        /// <summary>
        /// 将用户配方持久化到本地文件
        /// 仅保存用户自定义配方，绝对不包含内置预设
        /// </summary>
        private void SaveUserRecipes()
        {
            try
            {
                if (!Directory.Exists(_userConfigDir))
                    Directory.CreateDirectory(_userConfigDir);

                // 双重过滤：只保留非预设前缀的用户配方，确保永不写入预设
                List<CraftingRecipeData> userOnly = _loadedRecipes
                    .Where(r => !r.RecipeId.StartsWith("PRESET_"))
                    .ToList();

                RecipeSaveRoot root = new RecipeSaveRoot();
                root.Recipes = userOnly;
                string json = JsonConvert.SerializeObject(root, _jsonSettings);
                File.WriteAllText(_userRecipeFile, json);
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage("[SmithMod] " + ModText.Recipe_SaveFailed + ex.Message, Colors.Red));
            }
        }
        #endregion

        #region 配方增删改查
        /// <summary>
        /// 新增配方并自动持久化
        /// 自动生成唯一ID与时间戳，插入到列表最前
        /// </summary>
        public void AddRecipe(CraftingRecipeData recipe)
        {
            recipe.RecipeId = Guid.NewGuid().ToString("N");
            recipe.CreateTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _loadedRecipes.Insert(0, recipe);
            SaveUserRecipes();
        }

        /// <summary>
        /// 删除指定配方并持久化保存
        /// 内置预设配方不可删除
        /// </summary>
        public bool DeleteRecipe(string recipeId)
        {
            CraftingRecipeData recipe = GetRecipeById(recipeId);

            // 校验：不存在、是预设配方，都不允许删除
            if (recipe == null || recipe.RecipeId.StartsWith("PRESET_"))
            {
                return false;
            }

            _loadedRecipes.Remove(recipe);
            SaveUserRecipes();
            return true;
        }

        /// <summary>
        /// 根据ID获取配方数据
        /// </summary>
        public CraftingRecipeData GetRecipeById(string recipeId)
        {
            return _loadedRecipes.FirstOrDefault(r => r.RecipeId == recipeId);
        }

        /// <summary>
        /// 更新指定配方的名称并持久化保存
        /// 内置预设配方不可修改
        /// </summary>
        public bool UpdateRecipeName(string recipeId, string newName)
        {
            CraftingRecipeData recipe = GetRecipeById(recipeId);

            // 校验：配方不存在、是预设配方，都不允许修改
            if (recipe == null || recipe.RecipeId.StartsWith("PRESET_"))
            {
                return false;
            }

            recipe.RecipeName = newName;
            SaveUserRecipes();
            return true;
        }
        #endregion

        #region 导入导出功能
        /// <summary>
        /// 导出单个配方到桌面
        /// 自动清理文件名非法字符，带时间戳命名
        /// </summary>
        public void ExportSingleToDesktop(CraftingRecipeData recipe)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                // 清理配方名里的文件名非法字符
                char[] invalidChars = Path.GetInvalidFileNameChars();
                string safeName = string.Join("_", recipe.RecipeName.Split(invalidChars));
                string fileName = "recipe_" + safeName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json";
                string fullPath = Path.Combine(desktop, fileName);

                // 统一用根结构包装，和存档格式完全一致，方便导入
                RecipeSaveRoot root = new RecipeSaveRoot();
                root.Recipes = new List<CraftingRecipeData> { recipe };
                string json = JsonConvert.SerializeObject(root, _jsonSettings);
                File.WriteAllText(fullPath, json);

                InformationManager.DisplayMessage(new InformationMessage(
                    ModText.Recipe_Exported + fileName, Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    ModText.Recipe_ExportFail + ex.Message, Colors.Red));
            }
        }

        /// <summary>
        /// 从指定路径导入配方
        /// </summary>
        /// <param name="overwrite">是否覆盖同名ID的配方</param>
        public void ImportRecipes(string path, bool overwrite = false)
        {
            try
            {
                if (!File.Exists(path)) return;

                string json = File.ReadAllText(path);
                RecipeSaveRoot importData = JsonConvert.DeserializeObject<RecipeSaveRoot>(json, _jsonSettings);
                if (importData == null || importData.Recipes == null) return;

                int added = 0;
                foreach (CraftingRecipeData recipe in importData.Recipes)
                {
                    bool exists = _loadedRecipes.Any(r => r.RecipeId == recipe.RecipeId);
                    if (exists && !overwrite) continue;

                    if (exists)
                        _loadedRecipes.RemoveAll(r => r.RecipeId == recipe.RecipeId);

                    _loadedRecipes.Add(recipe);
                    added++;
                }

                SaveUserRecipes();
                _loadedRecipes.Sort((a, b) => b.CreateTimestamp.CompareTo(a.CreateTimestamp));
                InformationManager.DisplayMessage(new InformationMessage(string.Format(ModText.Recipe_ImportCount, added), Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(new InformationMessage(ModText.Recipe_ImportFail + ex.Message, Colors.Red));
            }
        }
        #endregion
    }
}