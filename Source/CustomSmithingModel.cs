using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace SmithMod
{
    /// <summary>
    /// 自定义锻造模型，继承自原生 DefaultSmithingModel
    /// 重写消耗相关方法实现作弊功能，其他方法全部继承原生确保零副作用
    /// </summary>
    public class CustomSmithingModel : DefaultSmithingModel
    {
        /// <summary>
        /// 作弊模式下批量/快捷键的最大数量上限
        /// </summary>
        public const int CheatMaxCount = 100;

        /// <summary>
        /// 是否开启了任意作弊功能。
        /// ⚠️ 必须容错：`SmithModSettings.Instance` 在 MCM 初始化完成前可能为 null，
        /// 直接读属性会抛 NullReferenceException（本属性当前无调用点，但既然保留为公开 API 就要保证可安全调用）。
        /// </summary>
        public static bool IsAnyCheatEnabled
        {
            get
            {
                try
                {
                    SmithModSettings s = SmithModSettings.Instance;
                    if (s == null) return false;
                    return s.CheatNoStaminaCost || s.CheatNoMaterialCost;
                }
                catch { return false; }
            }
        }

        /// <summary>
        /// 重写锻造体力消耗
        /// </summary>
        public override int GetEnergyCostForSmithing(ItemObject item, Hero hero)
        {
            if (SmithModSettings.Instance.CheatNoStaminaCost)
            {
                return 0;
            }
            return base.GetEnergyCostForSmithing(item, hero);
        }

        /// <summary>
        /// 重写熔炼体力消耗
        /// </summary>
        public override int GetEnergyCostForSmelting(ItemObject item, Hero hero)
        {
            if (SmithModSettings.Instance.CheatNoStaminaCost)
            {
                return 0;
            }
            return base.GetEnergyCostForSmelting(item, hero);
        }

        /// <summary>
        /// 重写精炼体力消耗（注意 ref 参数）
        /// </summary>
        public override int GetEnergyCostForRefining(ref Crafting.RefiningFormula refineFormula, Hero hero)
        {
            if (SmithModSettings.Instance.CheatNoStaminaCost)
            {
                return 0;
            }
            return base.GetEnergyCostForRefining(ref refineFormula, hero);
        }

        /// <summary>
        /// 锻造成品修饰符（词缀系统入口）。
        ///
        /// ⚠️ 这是词缀系统在产出侧接入**唯一**需要改的地方：原始实现在
        /// `CraftingVM.ExecuteMainAction`（CraftingVM.cs:1171）里每锻造一件调用一次，
        /// 锻造与装备制作**共用**这条路径。
        ///
        /// 与原生品质的关系（按维护者确认口径）：**我们的词缀叠加在原生品质之上**——
        /// 这里只负责"属性怎么涨"，原生品质的概率与钳制逻辑照常走（所以订单判定、品质概率提示不受影响）。
        ///
        /// `WeaponDesign` 本身不携带 `Hero`，构造属性时只用到 Template.ItemType ⇒ 不需要 hero。
        /// 词缀到**单件装备**的绑定放在物品生成之后（那时才有 `ItemObject.StringId`），见 `AffixEngine.BindPendingTo`。
        /// </summary>
        public override ItemModifier GetCraftedWeaponModifier(WeaponDesign weaponDesign, Hero weaponsmith)
        {
            // ⚠️ 词缀系统已剥离到附属 mod（`SmithModAffix`）⇒ 这里只经 `AffixHookProxy` 反射调用，
            //    本工程**不再持有任何词缀实现**（那 10 个 .cs 已删除）。
            //    ⭐ 附属 mod 不在位 / 未启用 ⇒ `IsEnabled()` 恒 false ⇒ 直接走原生品质逻辑，
            //       SmithMod 本体功能完全不受影响（这是验收项之一）。
            if (AffixHookProxy.IsEnabled())
            {
                try
                {
                    // ⚠️ 基础值传 null 是**有意为之**：这一步只有 `WeaponDesign`，`ItemObject` 还没生成
                    //    ⇒ 此刻拿不到"这件武器自己的原始属性"，评分先按经验基础值算个初值，
                    //    真正的定案值在附属 mod 的 `BindPendingTo` 里用真实快照重算（同一套评分公式）。
                    ItemModifier affixModifier = AffixHookProxy.TryGenerateModifier(weaponDesign, weaponsmith);
                    if (affixModifier != null) return affixModifier;
                    // 生成失败（异常/无候选属性）→ 落到下面的原生逻辑，绝不空手返回 null
                    DebugLog.Warn("[SmithMod][词缀桥] 本次未生成词缀，本件回退原生品质");
                }
                catch (Exception ex)
                {
                    DebugLog.Error("[SmithMod][词缀桥] 生成异常，本件回退原生品质: " + ex.Message);
                }
            }
            return base.GetCraftedWeaponModifier(weaponDesign, weaponsmith);
        }

        /// <summary>
        /// 重写锻造材料消耗，作弊时返回全0数组
        /// </summary>
        public override int[] GetSmithingCostsForWeaponDesign(WeaponDesign weaponDesign)
        {
            if (SmithModSettings.Instance.CheatNoMaterialCost)
            {
                int[] costs = base.GetSmithingCostsForWeaponDesign(weaponDesign);
                if (costs != null)
                {
                    Array.Clear(costs, 0, costs.Length);
                }
                return costs;
            }
            return base.GetSmithingCostsForWeaponDesign(weaponDesign);
        }

        /// <summary>
        /// 重写精炼配方列表，作弊时返回输入数量为0的公式
        /// </summary>
        public override IEnumerable<Crafting.RefiningFormula> GetRefiningFormulas(Hero weaponsmith)
        {
            if (SmithModSettings.Instance.CheatNoMaterialCost)
            {
                foreach (var formula in base.GetRefiningFormulas(weaponsmith))
                {
                    // 创建新公式，输入数量设为0，输出保持不变
                    yield return new Crafting.RefiningFormula(
                        formula.Input1, 0,
                        formula.Input2, 0,
                        formula.Output, formula.OutputCount,
                        formula.Output2, formula.Output2Count);
                }
            }
            else
            {
                foreach (var formula in base.GetRefiningFormulas(weaponsmith))
                {
                    yield return formula;
                }
            }
        }
    }
}
