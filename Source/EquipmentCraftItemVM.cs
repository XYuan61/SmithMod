using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备制作界面物品项VM，对应游戏中一个可购买的装备物品
    /// </summary>
    internal class EquipmentCraftItemVM : ViewModel
    {
        private readonly RecastVMMixin _parent;
        private readonly ItemObject _item;
        private bool _isSelected;
        private ItemImageIdentifierVM _icon;
        private string _name;
        private string _priceText;
        private int _price;
        private int _mainStat;

        /// <summary>
        /// 对应的物品对象
        /// </summary>
        public ItemObject Item => _item;

        /// <summary>
        /// 物品价格（第纳尔）
        /// </summary>
        public int Price => _price;

        /// <summary>
        /// 装备主属性数值（用于“属性降序”排序）：
        /// 盔甲=主防护部位护甲、近战武器=伤害、弓弩/箭矢=弹药伤害、盾牌=生命值、旗帜=旗帜等级
        /// </summary>
        public int MainStat => _mainStat;

        [DataSourceProperty]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }

        [DataSourceProperty]
        public ItemImageIdentifierVM Icon
        {
            get => _icon;
            set
            {
                if (_icon != value)
                {
                    _icon = value;
                    OnPropertyChanged(nameof(Icon));
                }
            }
        }

        [DataSourceProperty]
        public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    OnPropertyChanged(nameof(Name));
                }
            }
        }

        [DataSourceProperty]
        public string PriceText
        {
            get => _priceText;
            set
            {
                if (_priceText != value)
                {
                    _priceText = value;
                    OnPropertyChanged(nameof(PriceText));
                }
            }
        }

        public EquipmentCraftItemVM(RecastVMMixin parent, ItemObject item)
        {
            _parent = parent;
            _item = item;
            _name = item.Name?.ToString() ?? item.StringId;
            _price = CalculatePrice(item);
            _mainStat = CalculateMainStat(item);
            _priceText = string.Format(ModText.Recast_CostText, _price);
            _icon = new ItemImageIdentifierVM(item);
        }

        /// <summary>
        /// 缓存快速构造：名称/价格/主属性全部来自一次性预计算的 EquipmentCraftInfo，
        /// 不再做反射与本地化，进入/切换装备制作界面时只承担极轻的字段赋值与图标VM创建。
        /// </summary>
        public EquipmentCraftItemVM(RecastVMMixin parent, EquipmentCraftInfo info)
        {
            _parent = parent;
            _item = info.Item;
            _name = info.Name;
            _price = info.Price;
            _mainStat = info.MainStat;
            _priceText = string.Format(ModText.Recast_CostText, _price);
            _icon = new ItemImageIdentifierVM(info.Item);
        }

        /// <summary>
        /// 一次性构建物品的不可变投影（名称/价格/主属性/等阶），供装备列表静态缓存复用，
        /// 把原本“每次刷新都对每件装备反射+本地化”的开销压缩到每个存档仅一次。
        /// </summary>
        public static EquipmentCraftInfo BuildInfo(ItemObject item)
        {
            return new EquipmentCraftInfo
            {
                Item = item,
                Name = item.Name?.ToString() ?? item.StringId,
                Price = CalculatePrice(item),
                MainStat = CalculateMainStat(item),
                Tier = (int)item.Tier
            };
        }

        /// <summary>反射读取 int（先属性后字段，兼容不同版本封装）</summary>
        private static int TryGetInt(object obj, string name)
        {
            if (obj == null) return 0;
            try
            {
                PropertyInfo pi = obj.GetType().GetProperty(name);
                if (pi != null) return System.Convert.ToInt32(pi.GetValue(obj));
                FieldInfo fi = obj.GetType().GetField(name);
                if (fi != null) return System.Convert.ToInt32(fi.GetValue(obj));
            }
            catch { }
            return 0;
        }

        /// <summary>
        /// 计算装备主属性数值，用于属性降序排序。
        /// </summary>
        internal static int CalculateMainStat(ItemObject item)
        {
            try
            {
                ItemObject.ItemTypeEnum type = item.ItemType;

                // 盔甲：取四个防护部位中的最大值（即该装备主防护部位的护甲）
                if (item.ArmorComponent != null)
                {
                    object armor = item.ArmorComponent;
                    int max = 0;
                    foreach (string n in new[] { "HeadArmor", "BodyArmor", "LegArmor", "ArmArmor" })
                    {
                        int v = TryGetInt(armor, n);
                        if (v > max) max = v;
                    }
                    return max;
                }

                // 武器类（近战/弓弩/箭矢/盾牌）
                if (item.WeaponComponent != null && item.WeaponComponent.Weapons.Count > 0)
                {
                    object w = item.WeaponComponent.Weapons[0];
                    if (type == ItemObject.ItemTypeEnum.Shield)
                        return TryGetInt(w, "MaxDataValue"); // 盾牌主属性=生命值
                    if (type == ItemObject.ItemTypeEnum.OneHandedWeapon
                        || type == ItemObject.ItemTypeEnum.TwoHandedWeapon
                        || type == ItemObject.ItemTypeEnum.Polearm)
                        return TryGetInt(w, "Damage"); // 近战主属性=伤害
                    // 弓/弩/箭矢/弩矢主属性=弹药伤害，取不到再退回伤害
                    int missile = TryGetInt(w, "MissileDamage");
                    return missile > 0 ? missile : TryGetInt(w, "Damage");
                }

                // 旗帜主属性=旗帜等级
                if (item.HasBannerComponent && item.BannerComponent != null)
                    return item.BannerComponent.BannerLevel;
            }
            catch { }
            return 0;
        }

        /// <summary>
        /// 计算物品价格，基于原生价格属性
        /// </summary>
        internal static int CalculatePrice(ItemObject item)
        {
            try
            {
                // 尝试获取 Price 属性
                PropertyInfo priceProp = typeof(ItemObject).GetProperty("Price",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (priceProp != null && priceProp.CanRead)
                {
                    object val = priceProp.GetValue(item);
                    if (val is int intVal)
                        return intVal > 0 ? intVal : 1;
                    if (val is float floatVal)
                        return (int)(floatVal > 0 ? floatVal : 1);
                }

                // 尝试获取 Value 属性
                PropertyInfo valueProp = typeof(ItemObject).GetProperty("Value",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (valueProp != null && valueProp.CanRead)
                {
                    object val = valueProp.GetValue(item);
                    if (val is int intVal)
                        return intVal > 0 ? intVal : 1;
                }

                // 默认价格
                return 100;
            }
            catch
            {
                return 100;
            }
        }

        [DataSourceMethod]
        public void ExecuteSelect()
        {
            _parent.SelectEquipmentCraftItem(this);
        }
    }

    /// <summary>
    /// 装备制作列表用的不可变投影：物品定义在一个存档内不变，
    /// 名称/价格/主属性/等阶只在静态缓存构建时计算一次，避免每次刷新重复反射与本地化。
    /// </summary>
    internal sealed class EquipmentCraftInfo
    {
        public ItemObject Item;
        public string Name;
        public int Price;
        public int MainStat;
        public int Tier;
    }
}