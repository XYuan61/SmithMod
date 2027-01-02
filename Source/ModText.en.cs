namespace SmithMod
{
    /// <summary>
    /// English translations for ModText.
    /// All constants are referenced by ModText.cs properties.
    /// </summary>
    public static partial class ModText
    {
        // Common
        private const string En_Common_OK = "OK";
        private const string En_Common_Cancel = "Cancel";
        private const string En_Common_Delete = "Delete";
        private const string En_Common_Import = "Import";
        private const string En_Common_Export = "Export";
        private const string En_Common_Load = "Load";
        private const string En_Common_Rename = "Rename";
        private const string En_Common_Denars = "denars";
        private const string En_Common_UnnamedRecipe = "Unnamed Recipe";
        private const string En_Common_ImportedRecipe = "Imported Recipe";
        private const string En_Common_RecipeShareCode = "Recipe Share Code";
        private const string En_Common_Success = "Success";
        private const string En_Common_Fail = "Failed";

        // Settings
        private const string En_Settings_Language = "Language";
        private const string En_Settings_LanguageHint = "Switch mod language. Reopen the smithy to apply.";
        private const string En_Settings_LangCN = "中文";
        private const string En_Settings_LangEN = "English";

        // Smelting
        private const string En_Smelt_SelectItem = "Please select an item to smelt first";
        private const string En_Smelt_Success = "Smelted {0} item(s) successfully";
        private const string En_Smelt_Failed = "Smelting failed: ";
        private const string En_Smelt_SkippedLocked = "Skipped {0} locked weapon(s) (locked = protected; unlock to include them)";
        private const string En_UI_BatchSmelt = "Batch Smelt";
        private const string En_UI_StartSmelting = "Start Smelting";
        private const string En_UI_SmeltHint = "Max quantity limited by inventory stack, stamina and charcoal";
        private const string En_Legendary_Off = "Legendary Forging: OFF";
        private const string En_Legendary_On = "Legendary Forging: ON";
        private const string En_Legendary_BatchBlocked = "Legendary Forging: batch actions are disabled, craft one at a time";

        // Affix score (rendered as one tooltip property line)
        private const string En_Affix_ScoreLabel = "Score";
        private const string En_Affix_GradeLabel = "Grade";
        private const string En_Affix_GradeTrash = "Utter Junk";
        private const string En_Affix_GradePoor = "Junk";
        private const string En_Affix_GradeCommon = "Unremarkable";
        private const string En_Affix_GradeGood = "Serviceable";
        private const string En_Affix_GradeLegendary = "Peerless";

        // Refinement
        private const string En_Refine_SelectRecipe = "Please select a valid refinement recipe first";
        private const string En_Refine_Success = "Refined {0} time(s) successfully";
        private const string En_Refine_Failed = "Refinement failed: ";
        private const string En_UI_BatchRefine = "Batch Refine";
        private const string En_UI_StartRefining = "Start Refining";
        private const string En_UI_RefineHint = "Max quantity limited by stamina and materials";

        // Forging
        private const string En_Forge_CompleteDesign = "Please complete the weapon design first";
        private const string En_Forge_Success = "Forged {0} time(s) successfully";
        private const string En_Forge_Failed = "Forging failed: ";
        private const string En_UI_BatchForge = "Batch Forge";
        private const string En_UI_StartForging = "Start Forging";
        private const string En_UI_ForgeHint = "Max quantity limited by stamina and materials";

        // Recipe management
        private const string En_UI_RecipeManagement = "Recipes";
        private const string En_UI_SaveCurrentRecipe = "Save Recipe";
        private const string En_UI_RecipePanelTitle = "Crafting Recipe Manager";
        private const string En_Recipe_Saved = "Recipe saved: {0}";
        private const string En_Recipe_SelectFirst = "Please select a recipe first";
        private const string En_Recipe_DataCorrupt = "Recipe data is corrupted";
        private const string En_Recipe_TemplateMissing = "Target weapon type does not exist";
        private const string En_Recipe_PartMissing = "Part does not exist: {0}";
        private const string En_Recipe_NativeMethodMissing = "Cannot find native load method";
        private const string En_Recipe_Loaded = "Loaded recipe: {0}";
        private const string En_Recipe_LoadFailed = "Load failed: ";
        private const string En_Recipe_DeleteTitle = "Delete Recipe";
        private const string En_Recipe_DeleteConfirm = "Are you sure you want to delete this recipe? This cannot be undone.";
        private const string En_Recipe_Deleted = "Recipe deleted";
        private const string En_Recipe_CannotDeletePreset = "Delete failed: Preset recipes cannot be deleted";
        private const string En_Recipe_ShareCodeFailed = "Failed to generate share code";
        private const string En_Recipe_ShareCodeSaved = "Share code saved to desktop: {0}";
        private const string En_Recipe_ExportFailed = "Export failed: ";
        private const string En_Recipe_RenameTitle = "Rename Recipe";
        private const string En_Recipe_RenamePrompt = "Please enter the new recipe name";
        private const string En_Recipe_NameEmpty = "Recipe name cannot be empty";
        private const string En_Recipe_Renamed = "Renamed to: {0}";
        private const string En_Recipe_CannotRenamePreset = "Rename failed: Preset recipes cannot be modified";
        private const string En_Recipe_ImportTitle = "Import Recipe Share Code";
        private const string En_Recipe_ImportPrompt = "Please paste the recipe share code";
        private const string En_Recipe_ImportConfirm = "Import";
        private const string En_Recipe_ShareCodeEmpty = "Share code cannot be empty";
        private const string En_Recipe_ImportFailed = "Import failed: ";
        private const string En_Recipe_AlreadyExists = "This recipe already exists in the list";
        private const string En_Recipe_Imported = "Successfully imported recipe: {0}";
        private const string En_Recipe_ManagerNotInit = "Recipe manager is not initialized";
        private const string En_Recipe_PresetLoadFailed = "Failed to load preset recipes: ";
        private const string En_Recipe_UserLoadFailed = "Failed to load user recipes: ";
        private const string En_Recipe_SaveFailed = "Failed to save recipe: ";
        private const string En_Recipe_Exported = "Recipe exported to desktop: {0}";
        private const string En_Recipe_ExportFail = "Export failed: ";
        private const string En_Recipe_ImportCount = "Successfully imported {0} recipe(s)";
        private const string En_Recipe_ImportFail = "Import failed: ";
        private const string En_Recipe_NoTemplate = "Cannot get current weapon template";
        private const string En_Recipe_NoDesign = "Cannot get current weapon design";

        // Share code errors
        private const string En_Share_Empty = "Share code cannot be empty";
        private const string En_Share_Corrupt = "Share code format is corrupted";
        private const string En_Share_Version = "Unsupported share code version";
        private const string En_Share_TemplateMissing = "Cannot find weapon template: {0}. The required mod may not be installed.";
        private const string En_Share_PartDataError = "Invalid part data format: {0}";
        private const string En_Share_SlotInvalid = "Invalid slot type: {0}";
        private const string En_Share_ScaleInvalid = "Invalid part scale value: {0}";
        private const string En_Share_PartMissing = "Cannot find part: {0}. The required weapon mod may not be installed.";
        private const string En_Share_ParseFailed = "Parse failed: ";

        // Recast
        private const string En_UI_Recast = "Recast";
        private const string En_UI_RecastTarget = "Target";
        private const string En_UI_RecastCivilian = "Civilian";
        private const string En_UI_RecastBattle = "Battle";
        private const string En_UI_RecastStealth = "Stealth";
        private const string En_UI_EquipmentList = "Equipment";
        private const string En_UI_SelectQuality = "Select Recast Quality";
        private const string En_UI_ConfirmRecast = "Confirm Recast";
        private const string En_Recast_ButtonClicked = "Recast button clicked";
        private const string En_Recast_NoEquipment = "Error: No equipment selected";
        private const string En_Recast_NoCraftsman = "Current craftsman not found";
        private const string En_Recast_NoItemData = "Error: Cannot get item data";
        private const string En_Recast_UnsupportedType = "Current equipment type does not support recast";
        private const string En_Recast_NoQuality = "Error: No quality options available";
        private const string En_Recast_PopupOpened = "Quality selection popup opened";
        private const string En_Recast_OpenPanelFailed = "Failed to open recast panel: ";
        private const string En_Recast_NotEnoughGold = "Not enough denars to recast";
        private const string En_Recast_AlreadyQuality = "Equipment is already at this quality";
        private const string En_Recast_Success = "Recast successful! Cost: {0} denars";
        private const string En_Recast_Failed = "Recast failed: ";
        private const string En_Recast_SwitchFailed = "Failed to switch to recast mode: ";
        private const string En_Recast_SelectFirst = "Please select equipment to recast first";
        private const string En_Recast_OnlyCrafted = "This equipment cannot be recast (only player-crafted items)";
        private const string En_Recast_Done = "Recast successful!";
        private const string En_Recast_Selected = "[SmithMod] Selected: {0}";
        private const string En_Recast_ItemInfo = "[SmithMod] Selected item: {0}, type: {1}";
        private const string En_Recast_TierInfo = "[SmithMod] Avg part tier {0:F1}, max quality: {1}";
        private const string En_Recast_CostText = "{0} denars";
        private const string En_Recast_StatusCurrent = "Current";
        private const string En_Recast_StatusAvailable = "Available";
        private const string En_Recast_StatusPoor = "Can't afford";

        // Auto-complete order
        private const string En_UI_AutoCompleteOrder = "Auto Complete";
        private const string En_UI_ShowLockedWeapons = "Show Locked";
        private const string En_UI_ShowCraftedWeapons = "Show Crafted";
        private const string En_UI_BatchByTypeSmelt = "Batch by Type";
        private const string En_UI_EquipNoItem = "No item selected";
        private const string En_UI_EquipNotEnoughMaterial = "Not enough materials";
        private const string En_UI_EquipNotEnoughGold = "Not enough denars";
        private const string En_UI_EquipNotEnoughEnergy = "Not enough stamina";
        private const string En_UI_EquipGoldOnly = "This item can only be purchased with denars";
        private const string En_Order_SelectOrder = "Please select an order first";
        private const string En_Order_NoOrderData = "Cannot get order data";
        private const string En_Order_NoCrafting = "Cannot get crafting data";
        private const string En_Order_NoBehavior = "Cannot get crafting behavior";
        private const string En_Order_NoHero = "Cannot get current crafting hero";
        private const string En_Order_NoTemplate = "Cannot get current weapon template";
        private const string En_Order_TemplateInvalid = "Order weapon template is invalid";
        private const string En_Order_NoValidSlots = "Order template has no valid slots";
        private const string En_Order_Complete = "Found a parts combination that meets the order; total part tier: {0} (global optimum not proven)";
        private const string En_Order_EmptySlots = "({0} empty slots)";
        private const string En_Order_ApplyFailed = "Failed to apply design: ";
        private const string En_Order_LowerBetter = "(lower is better)";
        private const string En_Order_ClosestMatch = "Order satisfaction not confirmed; applied an approximate/fallback candidate (total part tier: {0}; optimality not proven)";
        private const string En_Order_Calculating = "Searching for parts that meet the order with an approximate model...";
        private const string En_Order_NoCombination = "No valid combination found";

        // Quality probability tooltip
        private const string En_Tip_QualityProbability = "Crafting Quality Probability";
        private const string En_Tip_DataNotReady = "Data not ready";
        private const string En_Tip_CalcFailed = "Calculation failed";
        private const string En_Tip_CalcError = "Probability calculation error";
        private const string En_Tip_DebugField = "Debug1 Reflection Field";
        private const string En_Tip_DebugCrafting = "Debug2 Crafting Instance";
        private const string En_Tip_DebugDesign = "Debug3 Weapon Design";
        private const string En_Tip_NotFound = "Not found";
        private const string En_Tip_Empty = "Empty";
        private const string En_Tip_CraftingBehavior = "Crafting Behavior";
        private const string En_Tip_Craftsman = "Craftsman";
        private const string En_Tip_ProbMethod = "Probability Method";
        private const string En_Tip_SmithingModel = "Smithing Model";
        private const string En_Quality_Common = "Common";
        private const string En_Quality_CommonPrefix = "Common ";
        private const string En_Quality_NoModifier = "[No modifier: {0}]";
        private const string En_Quality_NameNull = "[Modifier name null: {0}]";
        private const string En_Quality_TextError = "[Text error: {0}]";
        private const string En_Quality_TextEmpty = "[Text empty: {0}]";
        private const string En_Quality_ReadError = "[Read error: {0}]";

        // Weapon value
        private const string En_UI_Value = "Value";

        // Smelting yield tooltip
        private const string En_Tip_SmeltingYield = "Smelt yield: ";
        private const string En_Tip_ItemCulture = "Culture: ";
        private const string En_Culture_None = "No culture";
        private const string En_Tip_PartCulture = "Culture: ";

        // Unlock parts
        private const string En_Unlock_EnterCampaign = "Please enter a campaign save before using this feature";
        private const string En_Unlock_NotSupported = "Current save does not support crafting";
        private const string En_Unlock_MethodMissing = "Cannot find unlock method";
        private const string En_Unlock_Error = "Error unlocking parts ({0} unlocked): ";
        private const string En_Unlock_Done = "Unlocked all {0} crafting parts!";

        // Preview helper
        private const string En_Preview_TemplateMissing = "Weapon template does not exist: {0}";
        private const string En_Preview_PartSkipped = "Invalid part skipped: {0}";
        private const string En_Preview_MissingPart = "Recipe missing required part: {0}";

        // SubModule
        private const string En_Sub_ModLoaded = "[{0} v{1}] Smithing mod loaded successfully!";

        // Stamina (outdoor recovery)
        private const string En_Stamina_OutdoorFull = "Crafting stamina is full ({0}/{1})";

        // ===== Screen messages / dialogs =====
        private const string En_Rename_DisabledByMcm = "Item renaming is disabled in MCM (Forging Helpers)";
        private const string En_Rename_NotCrafted = "This is not a crafted weapon";
        private const string En_Rename_Title = "Rename crafted weapon";
        private const string En_Rename_Prompt = "Enter a new weapon name:";
        private const string En_Rename_NameEmpty = "Name cannot be empty";
        private const string En_Rename_Failed = "Rename failed: ";
        private const string En_Rename_Done = "Renamed to: {0}";

        private const string En_Search_Title = "Search equipment by name";
        private const string En_Search_Prompt = "Enter a keyword; only items whose name contains it are listed.\nLeave empty and confirm = cancel search.\n(Searches only the current category \"{0}\")";
        private const string En_Search_OpenFailed = "[SmithMod] Failed to open the search box: ";
        private const string En_Search_Cancelled = "[SmithMod] Name search cancelled ({0} item(s))";
        private const string En_Search_NoMatch = "[SmithMod] No item in category \"{0}\" has \"{1}\" in its name (the filter is still active; click the button and clear it to reset)";
        private const string En_Search_Applied = "[SmithMod] Name search: {0} ({1} item(s))";

        private const string En_Equip_GoldNotEnough = "Not enough denars: need {0}, have {1}";
        private const string En_Equip_CraftedWithGold = "Crafted: {0}, spent {1} denars";
        private const string En_Equip_MaterialShort = "Not enough materials; crafting cancelled (no materials or stamina were spent)";
        private const string En_Equip_NoAffixInstance = "Could not create an independent instance for this item; produced as \"no affix\" (the item itself is unaffected)";
        private const string En_Equip_CraftedWithMaterial = "Forged: {0} ({1}), spent {2} stamina";
        private const string En_Equip_CraftFailed = "Crafting failed: ";
        private const string En_Equip_SwitchFailed = "[SmithMod] Failed to switch to equipment crafting: ";

        private const string En_Recast_MaxAllTitle = "Upgrade all to max";
        private const string En_Recast_MaxAllConfirm = "Upgrade {0} item(s) to their maximum quality for {1} denars in total. Confirm?";
        private const string En_Recast_AllMaxQuality = "[SmithMod] All equipment is already at max quality (or there is nothing to recast)";
        private const string En_Recast_MaxAllNoGold = "[SmithMod] Not enough denars to upgrade everything";
        private const string En_Recast_MaxAllDone = "[SmithMod] Upgraded {0} item(s) to max quality for {1} denars";
        private const string En_Recast_MaxAllFailed = "[SmithMod] Upgrade-all failed: ";

        // ===== Smithy UI text =====
        private const string En_Equip_NoSelection = "No equipment selected";
        private const string En_Equip_AllCategories = "All";
        private const string En_Equip_SearchButton = "Search by name";
        private const string En_Equip_SearchButtonActive = "Search: {0}";
        private const string En_Equip_MainActionGold = "Craft";
        private const string En_Equip_MainActionMaterial = "Forge";
        private const string En_Equip_GoldToggleOn = "Pay with denars: ON";
        private const string En_Equip_GoldToggleOff = "Pay with denars: OFF";
        private const string En_Equip_EnergyText = "Stamina: {0} / {1}";
        private const string En_Equip_SkillText = "Skill {0}";
        private const string En_Equip_DifficultyText = "Difficulty {0}/{1} (skill {2})";

        private const string En_Sort_TierAll = "Tier: All";
        private const string En_Sort_TierValue = "Tier: {0}";
        private const string En_Sort_PriceDefault = "Price: Default";
        private const string En_Sort_PriceAsc = "Price: Ascending";
        private const string En_Sort_PriceDesc = "Price: Descending";
        private const string En_Sort_StatDesc = "Stat: Descending";

        private const string En_Cat_HeadArmor = "Head armor";
        private const string En_Cat_BodyArmor = "Body armor";
        private const string En_Cat_LegArmor = "Leg armor";
        private const string En_Cat_HandArmor = "Hand armor";
        private const string En_Cat_Cape = "Cape";
        private const string En_Cat_Bow = "Bows & Crossbows";
        private const string En_Cat_Ammo = "Arrows & Bolts";
        private const string En_Cat_Shield = "Shields";
        private const string En_Cat_HorseHarness = "Horse armor";
        private const string En_Cat_Banner = "Banners";
        private const string En_Cat_Misc = "Misc";

        private const string En_Sort_AllTiersOption = "All tiers";
        private const string En_Sort_DefaultOption = "Default sort";
        private const string En_Sort_StatDescOption = "Stat: Descending";
        private const string En_Sort_PriceAscOption = "Price: Ascending";
        private const string En_Sort_PriceDescOption = "Price: Descending";

        private const string En_Stat_Price = "Price";
        private const string En_Stat_Weight = "Weight";
        private const string En_Stat_Tier = "Tier";
        private const string En_Stat_Damage = "Damage";
        private const string En_Stat_SwingSpeed = "Swing speed";
        private const string En_Stat_ThrustSpeed = "Thrust speed";
        private const string En_Stat_WeaponLength = "Length";
        private const string En_Stat_Handling = "Handling";
        private const string En_Stat_MissileDamage = "Missile damage";
        private const string En_Stat_MissileSpeed = "Missile speed";
        private const string En_Stat_Accuracy = "Accuracy";
        private const string En_Stat_Ammo = "Ammo";
        private const string En_Stat_StackCount = "Quantity";
        private const string En_Stat_HeadArmor = "Head armor";
        private const string En_Stat_BodyArmor = "Body armor";
        private const string En_Stat_LegArmor = "Leg armor";
        private const string En_Stat_ArmArmor = "Arm armor";
        private const string En_Stat_SpeedPenalty = "Speed penalty";
        private const string En_Stat_HitPoints = "Hit points";
        private const string En_Stat_ArmorValue = "Armor";
        private const string En_Stat_Resistance = "Resistance";
        private const string En_Stat_BannerLevel = "Banner tier";
        private const string En_Stat_BannerEffect = "Banner effect";
        private const string En_Stat_EffectDesc = "Effect description";

        private const string En_Type_OneHanded = "One-handed";
        private const string En_Type_TwoHanded = "Two-handed";
        private const string En_Type_Polearm = "Polearm";
        private const string En_Type_Bow = "Bow";
        private const string En_Type_Crossbow = "Crossbow";
        private const string En_Type_Arrows = "Arrows";
        private const string En_Type_Bolts = "Bolts";
        private const string En_Type_Horse = "Mount";
        private const string En_Type_HorseHarness = "Horse armor";
        private const string En_Type_Thrown = "Thrown";

        private const string En_Equip_WeightText = "{0} weight";

        private const string En_UI_EquipmentCraft = "Equipment Crafting";
        private const string En_Equip_GoldCustomizeLabel = "Pay with denars";
        private const string En_Equip_SelectCategory = "Select equipment category";
        private const string En_Equip_DifficultyLabel = "Difficulty";

        private const string En_Quality_Poor = "Broken";
        private const string En_Quality_Inferior = "Inferior";
        private const string En_Quality_Fine = "Fine";
        private const string En_Quality_Masterwork = "Masterwork";
        private const string En_Quality_Legendary = "Legendary";

        private const string En_UI_Buy = "Buy";
        private const string En_Refine_GoldToggleOn = "Pay with denars: ON";
        private const string En_Refine_GoldToggleOff = "Pay with denars: OFF";

        private const string En_HeroSort_Asc = "Smithing skill: ascending";
        private const string En_HeroSort_Desc = "Smithing skill: descending";

        private const string En_NameFix_EnterCampaign = "[SmithMod] Enter a campaign save before using this button";
        private const string En_NameFix_Done = "[SmithMod] Fixed duplicate quality prefixes on {0} item(s) (checked {1})";
        private const string En_NameFix_None = "[SmithMod] No duplicate quality prefixes found (checked {0})";
        private const string En_NameFix_Failed = "[SmithMod] Failed to fix stacked quality names: ";

        private const string En_Equip_AffixQualityText = "Affix score {0}";

        private const string En_Gold_PlayerPrefix = "Player gold: {0}";
        private const string En_Gold_BuyCost = "Purchase cost: {0}    Player gold: {1}";
    }
}
