using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 单件装备的材料需求项
    /// </summary>
    public class EquipmentMaterialRequirement
    {
        /// <summary>需要的物品（锻造材料或贸易物品）</summary>
        public ItemObject Item;
        /// <summary>需要数量</summary>
        public int RequiredAmount;
        /// <summary>玩家当前库存数量</summary>
        public int StockAmount;

        public EquipmentMaterialRequirement(ItemObject item, int required, int stock)
        {
            Item = item;
            RequiredAmount = required;
            StockAmount = stock;
        }

        /// <summary>库存是否充足</summary>
        public bool IsEnough => StockAmount >= RequiredAmount;
    }

    /// <summary>
    /// 装备制作动态材料消耗计算引擎
    /// 完全基于装备通用属性（ItemType/MaterialType/Tier/Weight/护甲值/伤害）现算，
    /// 不硬编码任何具体装备，其他mod新增装备自动适配。
    /// </summary>
    public static class EquipmentMaterialCalculator
    {
        // 贸易物品StringId缓存
        // ⚠️ 只缓存"查到了"的结果：查不到时**绝不写缓存**，否则一次时机不巧的失败会让该材料永久失踪
        //    （MBObjectManager.Instance 在 Init 之前为 null；GetObject 也要求对象已加载）。
        private static ItemObject _leather, _fur, _linen, _velvet;

        /// <summary>
        /// 通过StringId获取贸易物品（只在成功时缓存；失败返回 null 且不写缓存，下次会重试）
        /// </summary>
        private static ItemObject GetTradeGood(string id, ref ItemObject cache)
        {
            if (cache != null) return cache;
            ItemObject found = null;
            try { found = MBObjectManager.Instance?.GetObject<ItemObject>(id); }
            catch { found = null; }
            if (found != null) cache = found;   // ★ 仅成功才写入缓存
            return found;
        }

        /// <summary>
        /// 清空贸易物品缓存。**切换游戏会话（读档/新战役）时必须调用**：
        /// MBObjectManager.Destroy() 会把 Instance 置 null 并在下次 Init 重建，
        /// 旧的 ItemObject 引用会变成前一个实例的对象（身份不匹配 → GetItemNumber 恒为 0）。
        /// </summary>
        public static void ClearItemCache()
        {
            _leather = null;
            _fur = null;
            _linen = null;
            _velvet = null;
        }

        private static ItemObject Leather => GetTradeGood("leather", ref _leather);
        private static ItemObject Fur => GetTradeGood("fur", ref _fur);
        private static ItemObject Linen => GetTradeGood("linen", ref _linen);
        private static ItemObject Velvet => GetTradeGood("velvet", ref _velvet);

        /// <summary>
        /// 皮质材料按装备Tier分级：1-3级用毛皮(fur)，4-6级用皮革(leather)。
        /// </summary>
        private static ItemObject GetLeatherMaterial(int tier)
        {
            return tier >= 4 ? (Leather ?? Fur) : (Fur ?? Leather);
        }

        /// <summary>
        /// 金属材料等级：Tier+2 映射到 CraftingMaterials（熟铁2 ~ 大马士革钢6）
        /// </summary>
        private static CraftingMaterials GetMetalMaterial(int tier)
        {
            int idx = Math.Max(2, Math.Min(6, tier + 2));
            return (CraftingMaterials)idx;
        }

        /// <summary>
        /// 向上取整
        /// </summary>
        private static int Ceil(float v) => (int)Math.Ceiling(v);

        /// <summary>
        /// 计算装备的"制作工作量"（材料总用量基准）
        /// = 2(基础) + Tier + ceil(Weight/3) + 类型加成
        /// </summary>
        private static int CalculateWorkload(ItemObject item)
        {
            int tier = (int)item.Tier;
            int workload = 2 + tier + Ceil(item.Weight / 3f);

            // 护甲类：总护甲值加成
            if (item.ArmorComponent != null)
            {
                var armor = item.ArmorComponent;
                int totalArmor = GetArmorValue(armor, "HeadArmor")
                               + GetArmorValue(armor, "BodyArmor")
                               + GetArmorValue(armor, "LegArmor")
                               + GetArmorValue(armor, "ArmArmor");
                workload += totalArmor / 20;
            }
            // 武器/弓弩类：伤害加成
            else if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0)
            {
                var w = item.WeaponComponent.Weapons[0];
                int dmg = GetIntProp(w, "Damage");
                if (dmg <= 0) dmg = GetIntProp(w, "MissileDamage");
                workload += dmg / 30;
            }

            return Math.Max(1, workload);
        }

        private static int GetArmorValue(object armor, string propName)
        {
            var prop = armor.GetType().GetProperty(propName);
            if (prop != null && prop.GetValue(armor) is int v) return v;
            return 0;
        }

        private static int GetIntProp(object obj, string propName)
        {
            var prop = obj.GetType().GetProperty(propName);
            if (prop != null && prop.GetValue(obj) is int v) return v;
            return 0;
        }

        /// <summary>
        /// 获取护甲材质类型（反射，兼容不同版本）
        /// </summary>
        private static int GetArmorMaterialType(ItemObject item)
        {
            if (item.ArmorComponent == null) return -1;
            var prop = item.ArmorComponent.GetType().GetProperty("MaterialType");
            if (prop != null && prop.GetValue(item.ArmorComponent) is Enum e)
                return Convert.ToInt32(e);
            return -1;
            // ArmorMaterialTypes: None=0, Cloth=1, Leather=2, Chainmail=3, Plate=4
        }

        /// <summary>
        /// 布质材料按装备Tier分级：1-2级用亚麻布(linen)，3级及以上用天鹅绒(velvet)。
        /// 注：原版无独立"丝绸"物品，最高级织物为天鹅绒，故3级以上统一用天鹅绒。
        /// </summary>
        private static ItemObject GetFabricMaterial(int tier)
        {
            return tier >= 3 ? (Velvet ?? Linen) : Linen;
        }

        /// <summary>
        /// 该装备类型是否支持材料制作（杂项/近战武器等不支持，只能第纳尔购买）。
        /// </summary>
        public static bool IsMaterialCraftable(ItemObject item)
        {
            if (item == null) return false;
            switch (item.ItemType)
            {
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape:
                case ItemObject.ItemTypeEnum.HorseHarness:
                case ItemObject.ItemTypeEnum.Bow:
                case ItemObject.ItemTypeEnum.Crossbow:
                case ItemObject.ItemTypeEnum.Arrows:
                case ItemObject.ItemTypeEnum.Bolts:
                case ItemObject.ItemTypeEnum.Shield:
                case ItemObject.ItemTypeEnum.Banner:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 我们扩充引入的"新增消耗材料"固定清单（原生9种锻造材料复用原生底部材料栏，不在此重复）。
        /// 固定有序返回：毛皮、皮革（皮低→高）、亚麻布、天鹅绒（布低→高），找不到的自动剔除。

        /// </summary>
        public static List<ItemObject> GetAddedCraftMaterials()
        {
            var result = new List<ItemObject>();
            var seen = new HashSet<string>();
            void TryAdd(ItemObject it)
            {
                if (it != null && seen.Add(it.StringId)) result.Add(it);
            }
            TryAdd(Fur);
            TryAdd(Leather);
            TryAdd(Linen);
            TryAdd(Velvet);
            return result;
        }
        /// <summary>
        /// 计算一件装备所需的全部材料（未计算库存），返回 ItemObject->数量 的列表。规则：
        /// 身着装备(头/身/腿/手/披风)+马铠 = 铁+皮+布；弓弩 = 硬木+布；箭矢弩矢 = 硬木+铁；
        /// 旗帜 = 硬木+布+皮；盾牌 = 硬木+皮；其余类型不可材料制作（只能第纳尔购买），返回空。
        /// </summary>
        public static List<KeyValuePair<ItemObject, int>> CalculateRequiredMaterials(ItemObject item)
        {
            var result = new List<KeyValuePair<ItemObject, int>>();
            if (item == null || !IsMaterialCraftable(item)) return result;

            int tier = (int)item.Tier;
            int workload = CalculateWorkload(item);
            var type = item.ItemType;
            var smithingModel = Campaign.Current?.Models?.SmithingModel;
            if (smithingModel == null) return result;

            ItemObject metalItem = smithingModel.GetCraftingMaterialItem(GetMetalMaterial(tier));
            ItemObject woodItem = smithingModel.GetCraftingMaterialItem(CraftingMaterials.Wood);
            ItemObject leatherItem = GetLeatherMaterial(tier);
            ItemObject fabricItem = GetFabricMaterial(tier);

            void Add(ItemObject mat, int amount)
            {
                if (mat != null && amount > 0)
                    result.Add(new KeyValuePair<ItemObject, int>(mat, amount));
            }

            bool isWornArmor = type == ItemObject.ItemTypeEnum.HeadArmor
                || type == ItemObject.ItemTypeEnum.BodyArmor
                || type == ItemObject.ItemTypeEnum.LegArmor
                || type == ItemObject.ItemTypeEnum.HandArmor
                || type == ItemObject.ItemTypeEnum.Cape
                || type == ItemObject.ItemTypeEnum.HorseHarness;

            if (isWornArmor)
            {
                // 身着装备 / 马铠：铁 + 皮 + 布
                Add(metalItem, workload);
                Add(leatherItem, Math.Max(1, tier));
                Add(fabricItem, Math.Max(1, workload / 2));
            }
            else if (type == ItemObject.ItemTypeEnum.Bow || type == ItemObject.ItemTypeEnum.Crossbow)
            {
                // 弓弩：硬木 + 布
                Add(woodItem, workload);
                Add(fabricItem, Math.Max(1, tier));
            }
            else if (type == ItemObject.ItemTypeEnum.Arrows || type == ItemObject.ItemTypeEnum.Bolts)
            {
                // 箭矢 / 弩矢：硬木 + 铁
                Add(woodItem, workload);
                Add(metalItem, Math.Max(1, tier));
            }
            else if (type == ItemObject.ItemTypeEnum.Banner)
            {
                // 旗帜：硬木 + 布 + 皮
                Add(woodItem, 1);
                Add(fabricItem, Math.Max(1, workload / 2));
                Add(leatherItem, 1);
            }
            else if (type == ItemObject.ItemTypeEnum.Shield)
            {
                // 盾牌：硬木 + 皮
                Add(woodItem, workload);
                Add(leatherItem, Math.Max(1, tier));
            }

            return result;
        }
        /// <summary>
        /// 计算材料需求并附带玩家库存
        /// </summary>
        public static List<EquipmentMaterialRequirement> CalculateRequirementsWithStock(ItemObject item)
        {
            var list = new List<EquipmentMaterialRequirement>();
            var required = CalculateRequiredMaterials(item);
            var roster = MobileParty.MainParty?.ItemRoster;

            // 合并相同物品的需求
            var merged = new Dictionary<string, KeyValuePair<ItemObject, int>>();
            foreach (var pair in required)
            {
                string id = pair.Key.StringId;
                if (merged.ContainsKey(id))
                {
                    var old = merged[id];
                    merged[id] = new KeyValuePair<ItemObject, int>(old.Key, old.Value + pair.Value);
                }
                else
                {
                    merged[id] = pair;
                }
            }

            foreach (var pair in merged.Values)
            {
                int stock = roster?.GetItemNumber(pair.Key) ?? 0;
                list.Add(new EquipmentMaterialRequirement(pair.Key, pair.Value, stock));
            }
            return list;
        }

        /// <summary>
        /// 所有材料是否都足够
        /// </summary>
        public static bool HasAllMaterials(List<EquipmentMaterialRequirement> reqs)
        {
            if (reqs == null || reqs.Count == 0) return false;
            foreach (var r in reqs)
            {
                if (!r.IsEnough) return false;
            }
            return true;
        }

        /// <summary>
        /// 扣除全部材料（制作时调用）。
        /// ⚠️ 必须先全量预检再逐项扣：原实现直接逐项 AddToCounts，既不校验 IsEnough 也无回滚，
        /// 一旦门控失配（界面停留期间材料被外部改动）就会"扣了一部分、后面抛异常"⇒ 材料白丢且无产出。
        /// 预检不过直接返回 false，由调用方决定提示文案。
        /// </summary>
        public static bool ConsumeAll(List<EquipmentMaterialRequirement> reqs)
        {
            var roster = MobileParty.MainParty?.ItemRoster;
            if (roster == null) return false;
            if (reqs == null || reqs.Count == 0) return false;

            // 1. 全量预检（以实时库存为准，不信界面缓存）
            foreach (var r in reqs)
            {
                if (r?.Item == null || r.RequiredAmount <= 0) continue;
                if (roster.GetItemNumber(r.Item) < r.RequiredAmount)
                {
                    DebugLog.Warn("[SmithMod][装备制作] 材料预检未通过，已取消扣除：" + r.Item.Name
                        + " 需要 " + r.RequiredAmount + "，实际 " + roster.GetItemNumber(r.Item));
                    return false;
                }
            }

            // 2. 逐项扣除；已扣部分留痕，异常时原额退回，保证"要么全扣、要么不扣"
            var consumed = new List<EquipmentMaterialRequirement>();
            try
            {
                foreach (var r in reqs)
                {
                    if (r?.Item == null || r.RequiredAmount <= 0) continue;
                    roster.AddToCounts(r.Item, -r.RequiredAmount);
                    consumed.Add(r);
                }
                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Error("[SmithMod][装备制作] 材料扣除中途异常，回滚已扣部分: " + ex.Message);
                foreach (var r in consumed)
                {
                    try { roster.AddToCounts(r.Item, r.RequiredAmount); }
                    catch (Exception rollbackEx)
                    {
                        DebugLog.Error("[SmithMod][装备制作] 回滚失败：" + r.Item.Name + " → " + rollbackEx.Message);
                    }
                }
                return false;
            }
        }
    }
}
