using System;
using System.Reflection;
using SandBox.GauntletUI;
using SmithMod.GUI.Mixins;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace SmithMod
{
    /// <summary>
    /// 装备制作模式的 3D 预览 —— 把当前选中的装备摆到**原生铁匠铺那个展示台**上，可以转着看。
    ///
    /// 【为什么这么做，而不是像 BannerForgeMod 那样自建一套】
    ///   BannerForge 是**自建界面**，所以它必须自己造场景层、自己写焦点切换与鼠标读取。
    ///   而装备制作是**跑在原生铁匠铺界面里**的（<see cref="GauntletCraftingScreen"/>），
    ///   场景 / 相机 / 展示台 / 转动输入 / 焦点切换 **原生全都现成**：
    ///     · 台面位  = 场景里 tag `weapon_point` 的实体 + `Elevate(1.6f)`，原生存在 `_initialEntityFrame`
    ///                 （`GauntletCraftingScreen.cs:352-374`）
    ///     · 摆东西  = `Scene.AddItemEntity`，摆的是原生私有字段 `_craftingEntity`（同文件 `:376-415`）
    ///     · 转动    = `TickCameraInput(dt)`（同文件 `:417-508`）：**左键拖 = 转、右键拖 = 缩放、左右同按 = 复位**，
    ///                 鼠标在 3D 区就自动把焦点交给场景层、落回界面再还回去（`:419-432`）
    ///     · 复位    = 左右键同按 / `Ctrl+R`（原生 `ResetEntityAndCamera:546-552`）
    ///   ⇒ 本类只做两件事：
    ///     ① 把台面实体（`_craftingEntity`）换成"我们选中的装备"；
    ///     ② 每帧替原生把 `TickCameraInput` 跑起来 —— 原生只在 `_dataSource.IsInCraftingMode` 时调它
    ///        （`OnFrameTick:195-198`），而装备制作模式下那个标志是 false，所以我们直接调它。
    ///
    /// 【⚠️ 为什么每帧要重新算一次 origin】
    ///   原生的旋转是 `frame.rotation.RotateAboutUp/RotateAboutSide` —— 它**绕实体原点转**。
    ///   原生武器 mesh 自带居中（`BuildWeaponMesh(design, -武器长度/2)`），所以"实体原点 = 武器中心"，转起来自然。
    ///   我们的装备 mesh 不一定居中，所以摆放时用 frame 把"装备中心"对到实体原点（rotation 里含缩放、origin 里含偏移）。
    ///   ⚠️ 但玩家旋转是**左乘**在 rotation 上的 ⇒ 中心会跟着甩出去，
    ///   所以每帧转完都要把 origin 重新算成"装备中心正好落在台面位"（= <see cref="KeepCenteredOnTable"/>）。
    ///
    /// 【生命周期】由 `SmithModSubModule.OnApplicationTick` 每帧驱动（主线程）。
    ///   ⚠️ 离开装备制作模式时**必须**把原生字段 `_craftingEntity` 写回 null：
    ///   否则切回锻造模式后，原生 `RefreshItemEntity` 会把"我们那个带缩放带偏移的 frame"当成基准继承，
    ///   下一件武器就会跟着歪掉。
    ///   ⚠️ 界面关闭时场景已经失效，`Remove` 必须包 try-catch（脏指针不能抛出去）。
    ///
    /// 【日志】本类用 `Warn` 打正常路径 —— 因为项目的 `DebugLog` 没有"永远输出但不带警告语义"的级别
    ///   （`Always` 是 BannerForge 的），而 `Info` 要玩家开调试开关才看得见。
    ///   这一批日志是**验收量具**（包围盒 / 最长边 / 缩放 / 目标尺寸），必须不开开关也能看到。
    /// </summary>
    internal static class EquipmentScenePreview
    {
        private const string LogTag = "[SmithMod][装备3D]";

        /// <summary>移除台面实体时的 reason id（照原生 `RefreshItemEntity` 用的 115）。</summary>
        private const int RemoveReason = 115;

        // ⚠️ 手感常量：装备"包围盒最长边"要缩放到多少米。
        //    原生台面是给武器准备的（武器约 1~1.4 米、不缩放），装备种类之间尺寸差得很远
        //    （长矛 2 米多、头盔 0.3 米）⇒ 必须按类别归一化，否则"选个大的出画、选个小的看不清"。
        //    每次摆台面都会把「包围盒 / 最长边 / 缩放」打进日志，维护者看着不对就照日志调这几个数。
        private const float TargetSizeMelee = 1.25f;
        private const float TargetSizeRanged = 0.95f;
        private const float TargetSizeAmmo = 0.70f;
        private const float TargetSizeShield = 0.80f;
        private const float TargetSizeArmor = 0.85f;

        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        // ---------- 反射缓存（只在第一次用到时解析一次） ----------
        private static bool _reflectionReady;
        private static bool _reflectionFailed;
        private static FieldInfo _fieldScene;
        private static FieldInfo _fieldCraftingEntity;
        private static FieldInfo _fieldInitialEntityFrame;
        private static MethodInfo _methodTickCameraInput;

        // ---------- 当前接的那个界面实例 ----------
        private static GauntletCraftingScreen _screen;
        private static Action<float> _tickCameraInput;

        // ---------- 台面状态 ----------
        private static GameEntity _entity;
        private static ItemObject _shownItem;

        /// <summary>当前这件装备在 mesh 本地坐标里的几何中心（每帧算 origin 要用）。</summary>
        private static Vec3 _itemCenter;

        /// <summary>当前这件装备用的归一化缩放（换装备时按新旧比例折算，玩家的旋转角度才不会被打回原样）。</summary>
        private static float _itemScale = 1f;

        /// <summary>台面位（`_initialEntityFrame.origin`）—— 摆台面时缓存一次（原生一整个界面生命周期都不改它）。</summary>
        private static Vec3 _tableOrigin;

        /// <summary>
        /// 每帧驱动（由 `SmithModSubModule.OnApplicationTick` 调用）。非装备制作模式时是个空操作。
        /// </summary>
        internal static void Tick(float dt)
        {
            try
            {
                // 模块总闸：装备制作关闭后整段跳过（连清台面都不需要，模式进不去）
                if (!SmithModuleSwitches.EquipmentCraftEnabled) return;
                RecastVMMixin mixin = RecastVMMixin.Current;
                if (mixin == null || !mixin.IsInEquipmentCraftMode)
                {
                    ClearEntity("已离开装备制作模式");
                    return;
                }

                GauntletCraftingScreen screen = ScreenManager.TopScreen as GauntletCraftingScreen;
                if (screen == null)
                {
                    // 切模式瞬间界面可能正在换，这里不打日志（否则每次切都要刷一行）
                    ClearEntity(null);
                    return;
                }

                if (!EnsureReflection()) return;

                if (!ReferenceEquals(_screen, screen))
                {
                    // 换了一个铁匠铺界面实例：旧场景已经随旧界面销毁 ⇒ 只重置状态，**不碰**旧实体
                    _screen = screen;
                    _entity = null;
                    _shownItem = null;
                    _tickCameraInput = null;

                    try
                    {
                        _tickCameraInput = (Action<float>)Delegate.CreateDelegate(
                            typeof(Action<float>), screen, _methodTickCameraInput);
                    }
                    catch (Exception ex)
                    {
                        DebugLog.Error(LogTag + " 取原生 TickCameraInput 委托失败（转动会不可用）", ex);
                        return;
                    }

                    DebugLog.Warn(LogTag + " 已接入铁匠铺展示台（转动/缩放用原生那套）");
                }

                ItemObject item = null;
                EquipmentCraftItemVM selected = mixin.SelectedEquipmentCraftItem;
                if (selected != null) item = selected.Item;

                if (item == null)
                {
                    ClearEntity("未选中装备");
                    return;
                }

                GameEntity current = _fieldCraftingEntity.GetValue(_screen) as GameEntity;
                bool stillOurs = _entity != null && ReferenceEquals(current, _entity);

                if (!stillOurs || !ReferenceEquals(_shownItem, item))
                {
                    Build(_screen, item, stillOurs);
                    if (_entity == null) return;
                }

                if (_tickCameraInput == null) return;

                // 原生那套：焦点切换 + 转动 + 缩放 + 复位判据
                _tickCameraInput(dt);

                // ⚠️ 原生转完必须重新居中（见类注释）
                KeepCenteredOnTable();
            }
            catch (Exception ex)
            {
                DebugLog.Error(LogTag + " 每帧处理失败", ex);
            }
        }

        // ================= 内部实现 =================

        private static bool EnsureReflection()
        {
            if (_reflectionReady) return true;
            if (_reflectionFailed) return false;

            try
            {
                Type screenType = typeof(GauntletCraftingScreen);

                _fieldScene = screenType.GetField("_craftingScene", PrivateInstance);
                _fieldCraftingEntity = screenType.GetField("_craftingEntity", PrivateInstance);
                _fieldInitialEntityFrame = screenType.GetField("_initialEntityFrame", PrivateInstance);
                _methodTickCameraInput = screenType.GetMethod("TickCameraInput", PrivateInstance);

                if (_fieldScene == null || _fieldCraftingEntity == null
                    || _fieldInitialEntityFrame == null || _methodTickCameraInput == null)
                {
                    _reflectionFailed = true;
                    DebugLog.Error(LogTag + " 原生成员的反射解析失败（游戏版本可能变了）"
                        + "｜_craftingScene=" + (_fieldScene != null)
                        + "｜_craftingEntity=" + (_fieldCraftingEntity != null)
                        + "｜_initialEntityFrame=" + (_fieldInitialEntityFrame != null)
                        + "｜TickCameraInput=" + (_methodTickCameraInput != null));
                    return false;
                }

                _reflectionReady = true;
                return true;
            }
            catch (Exception ex)
            {
                _reflectionFailed = true;
                DebugLog.Error(LogTag + " 反射解析异常", ex);
                return false;
            }
        }

        /// <summary>
        /// 把一件装备摆上台面。会先把旧实体清掉。
        /// </summary>
        /// <param name="hadEntity">台面上现在是不是我们的实体（true 时把玩家转出来的角度继承过来）。</param>
        private static void Build(GauntletCraftingScreen screen, ItemObject item, bool hadEntity)
        {
            Scene scene = _fieldScene.GetValue(screen) as Scene;
            if (scene == null)
            {
                DebugLog.Warn(LogTag + " 场景取不到 ⇒ 本次不展示（" + SafeId(item) + "）");
                return;
            }

            MetaMesh mesh = item.GetMultiMeshCopy();
            if (mesh == null || mesh.MeshCount == 0)
            {
                DebugLog.Error(LogTag + " 取不到物品 mesh ⇒ 台面保持清空（物品 = " + SafeId(item)
                    + "｜MultiMeshName = " + SafeStr(item.MultiMeshName) + "）");
                return;
            }

            Vec3 center;
            float maxSide;
            ComputeBounds(mesh, out center, out maxSide);

            float targetSize = GetTargetSize(item);
            float newScale = maxSide > 0.0001f ? targetSize / maxSide : 1f;

            MatrixFrame tableFrame = (MatrixFrame)_fieldInitialEntityFrame.GetValue(screen);
            _tableOrigin = tableFrame.origin;

            // 旋转部分：台面朝向 × 缩放，再叠上玩家已经转出来的角度
            Mat3 rotation;
            if (hadEntity && _entity != null)
            {
                rotation = _entity.GetFrame().rotation;
                if (_itemScale > 0.0001f)
                {
                    // 把旧缩放换成新缩放（均匀缩放与旋转可交换）⇒ 玩家转出来的角度不会被重置
                    rotation.ApplyScaleLocal(newScale / _itemScale);
                }
            }
            else
            {
                rotation = tableFrame.rotation;
                rotation.ApplyScaleLocal(newScale);
            }

            RemoveEntity();

            // origin 取成"让装备中心正好落在台面位"（因为原生是绕实体原点转的）
            MatrixFrame frame = MatrixFrame.Identity;
            frame.rotation = rotation;
            frame.origin = tableFrame.origin - rotation.TransformToParent(center);

            GameEntity entity = scene.AddItemEntity(ref frame, mesh);
            if (entity == null)
            {
                DebugLog.Error(LogTag + " AddItemEntity 返回 null ⇒ 台面上不会有东西（物品 = " + SafeId(item) + "）");
                return;
            }

            _entity = entity;
            _shownItem = item;
            _itemCenter = center;
            _itemScale = newScale;
            _fieldCraftingEntity.SetValue(screen, entity);

            Vec3 size = Vec3.Zero;
            Vec3 min;
            Vec3 max;
            ComputeMinMax(mesh, out min, out max);
            size = max - min;

            DebugLog.Warn(LogTag + " 台面已更新：" + SafeId(item)
                + "｜类型 = " + item.ItemType
                + "｜子 mesh 数 = " + mesh.MeshCount
                + "｜包围盒尺寸 = (" + size.x.ToString("F3") + "," + size.y.ToString("F3") + "," + size.z.ToString("F3") + ")"
                + "｜中心 = (" + center.x.ToString("F3") + "," + center.y.ToString("F3") + "," + center.z.ToString("F3") + ")"
                + "｜最长边 = " + maxSide.ToString("F3")
                + "｜目标尺寸 = " + targetSize.ToString("F2")
                + "｜归一化缩放 = " + newScale.ToString("F3")
                + (hadEntity ? "" : "（首次摆放）"));
        }

        /// <summary>
        /// 让装备中心始终落在台面位 —— 原生是绕**实体原点**转的，不这样做一转就会甩出去。
        /// ⚠️ 另外原生有两条"复位"路径（**左右键同按** 与调试键 `Ctrl+R`）会走 `ResetEntityAndCamera`，
        /// 它把 frame 直接设回 `_initialEntityFrame` ⇒ **把我们的缩放也一起抹掉**（装备会瞬间变回原始大小）。
        /// 所以这里顺便自愈：发现 rotation 的尺度不是我们那份，就把缩放补回去（玩家转出来的角度保留）。
        /// </summary>
        private static void KeepCenteredOnTable()
        {
            if (_entity == null) return;

            MatrixFrame frame = _entity.GetFrame();

            // 均匀缩放 ⇒ 任意单位向量变换后的长度就是当前的尺度
            float currentScale = frame.rotation.TransformToParent(Vec3.Up).Length;
            if (currentScale > 0.0001f && MathF.Abs(currentScale - _itemScale) > _itemScale * 0.001f)
            {
                frame.rotation.ApplyScaleLocal(_itemScale / currentScale);
            }

            frame.origin = _tableOrigin - frame.rotation.TransformToParent(_itemCenter);
            _entity.SetFrame(ref frame);
        }

        /// <summary>
        /// 清空台面。只在"原来真有东西"时才打日志（避免每帧刷屏）。
        /// </summary>
        private static void ClearEntity(string reason)
        {
            if (_entity == null)
            {
                _shownItem = null;
                return;
            }

            RemoveEntity();
            _shownItem = null;

            if (reason != null)
            {
                DebugLog.Warn(LogTag + " 台面已清空（" + reason + "）");
            }
        }

        /// <summary>
        /// 把我们的实体从场景里摘掉，并把原生字段写回 null。
        /// ⚠️ 界面关闭时场景可能已经失效 ⇒ 必须吞掉异常，但绝不静默（打一行错误）。
        /// </summary>
        private static void RemoveEntity()
        {
            if (_entity == null) return;

            try
            {
                _entity.Remove(RemoveReason);
            }
            catch (Exception ex)
            {
                DebugLog.Error(LogTag + " 移除台面实体失败（场景可能已释放）", ex);
            }

            try
            {
                if (_screen != null && _fieldCraftingEntity != null)
                {
                    GameEntity current = _fieldCraftingEntity.GetValue(_screen) as GameEntity;
                    if (ReferenceEquals(current, _entity))
                    {
                        _fieldCraftingEntity.SetValue(_screen, null);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.Error(LogTag + " 还原原生 _craftingEntity 字段失败", ex);
            }

            _entity = null;
        }

        /// <summary>包围盒并集 → 中心 + 最长边（三轴里最大的那一边）。</summary>
        private static void ComputeBounds(MetaMesh mesh, out Vec3 center, out float maxSide)
        {
            Vec3 min;
            Vec3 max;
            ComputeMinMax(mesh, out min, out max);

            center = (min + max) * 0.5f;
            Vec3 size = max - min;
            maxSide = MathF.Max(size.x, MathF.Max(size.y, size.z));
        }

        private static void ComputeMinMax(MetaMesh mesh, out Vec3 min, out Vec3 max)
        {
            min = new Vec3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new Vec3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = 0; i < mesh.MeshCount; i++)
            {
                Mesh sub = mesh.GetMeshAtIndex(i);
                if (sub == null) continue;
                min = Vec3.Vec3Min(min, sub.GetBoundingBoxMin());
                max = Vec3.Vec3Max(max, sub.GetBoundingBoxMax());
            }

            if (min.x > max.x)
            {
                // 一个子 mesh 都没取到：退化成"没东西"，交给调用方判 maxSide
                min = Vec3.Zero;
                max = Vec3.Zero;
            }
        }

        /// <summary>按装备类别给归一化目标尺寸。</summary>
        private static float GetTargetSize(ItemObject item)
        {
            switch (item.ItemType)
            {
                case ItemObject.ItemTypeEnum.Bow:
                case ItemObject.ItemTypeEnum.Crossbow:
                    return TargetSizeRanged;
                case ItemObject.ItemTypeEnum.Arrows:
                case ItemObject.ItemTypeEnum.Bolts:
                    return TargetSizeAmmo;
                case ItemObject.ItemTypeEnum.Shield:
                    return TargetSizeShield;
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape:
                    return TargetSizeArmor;
                default:
                    return TargetSizeMelee;
            }
        }

        private static string SafeId(ItemObject item)
        {
            if (item == null) return "<null>";
            try { return item.StringId; }
            catch { return "<取 StringId 失败>"; }
        }

        private static string SafeStr(string s)
        {
            return string.IsNullOrEmpty(s) ? "<空>" : s;
        }
    }
}
