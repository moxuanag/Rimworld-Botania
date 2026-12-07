using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Botania
{
    /// <summary>
    /// 开发者工具：生成本模组的任意物品。
    ///
    /// ============ 流程（用户明确要求的形式，不要改）============
    ///   1. 点「生成物品」→ 弹出选项卡，列出所有可生成物品
    ///   2. 选中一个物品 → 对话框关闭，进入工具模式（鼠标跟着物品图标）
    ///   3. 左键点地图 → 在该格生成一件
    ///   4. 工具**保持激活**，可以连续点多个格子连续生成
    ///   5. 右键 / Esc 退出工具
    ///
    /// ============ 为什么必须这样写 ============
    /// 用户原话：「先选择物品再通过左键点击地面生成，不要用先点击地面再选择物品的形式」。
    ///
    /// 如果用 <c>[DebugAction(actionType = DebugActionType.ToolMap)]</c> 直接挂生成方法，
    /// 引擎的流程是「先点地图格子，然后才调用方法」——那就变成「先选格子再选物品」，
    /// 方向反了。
    ///
    /// 正确写法是：
    ///   · <c>actionType = DebugActionType.Action</c>（点菜单项立即执行，不碰地图）
    ///   · 方法里自己 <c>Find.WindowStack.Add(new Dialog_DebugOptionListLister(...))</c>
    ///   · 每个选项用 <c>DebugMenuOptionMode.Tool</c>
    ///   · 引擎的 <c>Dialog_DebugOptionLister.DebugToolMap</c> 会先 <c>Close()</c>
    ///     关掉对话框，再设 <c>DebugTools.curTool</c>，于是选完物品自动进入点地图模式
    ///
    /// 同样的形式在 <see cref="MapComponent_GaiaEvent.DevSummonBoss"/> 已经验证过（T59）。
    /// </summary>
    public static class DevTool_SpawnItem
    {
        /// <summary>本模组的 PackageId，用来筛选「只列自己的物品」。</summary>
        private const string PackageId = "gz.botania";

        /// <summary>
        /// 一次生成的堆叠上限。
        /// 有堆叠的物品（如精灵之尘）给满一堆，没有堆叠的（如护甲）给 1 件。
        /// </summary>
        private const int StackCount = 1;

        [DebugAction("Botania", "生成物品",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSpawnItem()
        {
            List<ThingDef> defs = SpawnableDefs();
            if (defs.Count == 0)
            {
                Messages.Message("Botania.DevSpawn.Empty".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<DebugMenuOption> options = new List<DebugMenuOption>(defs.Count);
            for (int i = 0; i < defs.Count; i++)
            {
                ThingDef captured = defs[i];
                options.Add(new DebugMenuOption(
                    captured.LabelCap + "  (" + captured.defName + ")",
                    DebugMenuOptionMode.Tool,
                    delegate { SpawnAt(captured); }));
            }

            Find.WindowStack.Add(new Dialog_DebugOptionListLister(
                options, "Botania.DevSpawn.Title".Translate()));
        }

        /// <summary>
        /// 可生成的物品列表：本模组所有「能在物品栏里存在」的 ThingDef。
        ///
        /// 排除规则：
        ///   · <c>def.IsBlueprint || def.IsFrame</c>：建造蓝图 / 半成品，生成了也没用
        ///   · <c>def.thingClass</c> 是 <c>Pawn</c> 子类：那是生物，不是「物品」
        ///   · <c>def.category != ThingCategory.Item</c>：建筑、植物、投掷物、Mote 全排除
        ///     （这条已经能把绝大多数垃圾筛掉，上面两条是保险）
        /// 按中文名排序，方便找。
        /// </summary>
        private static List<ThingDef> SpawnableDefs()
        {
            List<ThingDef> result = new List<ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def == null || def.modContentPack == null)
                {
                    continue;
                }
                if (!string.Equals(def.modContentPack.PackageId, PackageId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (def.category != ThingCategory.Item)
                {
                    continue;
                }
                if (def.IsBlueprint || def.IsFrame)
                {
                    continue;
                }
                if (def.thingClass != null && typeof(Pawn).IsAssignableFrom(def.thingClass))
                {
                    continue;
                }
                result.Add(def);
            }
            result.Sort((a, b) => string.Compare(a.LabelCap, b.LabelCap,
                StringComparison.CurrentCulture));
            return result;
        }

        /// <summary>
        /// 在鼠标所指格子生成一件。
        ///
        /// Tool 模式下这个方法被调用时，鼠标就在目标格（<see cref="UI.MouseCell"/>）。
        /// 工具**不会**在生成后自动退出，可以连续点；这是 DebugTool 的默认行为，
        /// 不需要额外写。
        /// </summary>
        private static void SpawnAt(ThingDef def)
        {
            Map map = Find.CurrentMap;
            if (map == null || def == null)
            {
                return;
            }

            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map))
            {
                Log.Error("[Botania] 生成物品：鼠标位置不在地图内");
                return;
            }
            if (cell.Fogged(map))
            {
                Messages.Message("Botania.DevSpawn.Fogged".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            int count = StackCount;
            if (def.stackLimit > 1)
            {
                count = def.stackLimit;
            }

            try
            {
                Thing made = ThingMaker.MakeThing(def, null);
                if (made == null)
                {
                    Log.Error("[Botania] 生成物品失败（MakeThing 返回 null）: " + def.defName);
                    return;
                }
                made.stackCount = count;
                GenPlace.TryPlaceThing(made, cell, map, ThingPlaceMode.Near);
                SoundDefOf.Click.PlayOneShotOnCamera(map);
                BotaniaDebug.Log("[Botania] 开发者生成物品：" + def.defName + " x" + count
                    + " @ " + cell);
            }
            catch (Exception e)
            {
                Log.Error("[Botania] 生成物品异常 " + def.defName + ": " + e);
            }
        }
    }
}
