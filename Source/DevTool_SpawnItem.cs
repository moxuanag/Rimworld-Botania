using System;
using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Botania
{
    /// <summary>
    /// 开发者工具：生成装备 / 生成材料 / 召唤 Boss —— 共三项，不多不少。
    ///
    /// ============ 流程（用户明确要求的形式，不要改）============
    ///   1. 点菜单项 → 弹出选项列表（装备 / 材料 / Boss）
    ///   2. 选中一项 → 对话框关闭，进入工具模式（鼠标跟着图标）
    ///   3. **左键点地图** → 在该格生成
    ///   4. 工具**保持激活**，可连续点多个格子
    ///   5. 右键 / Esc 退出
    ///
    /// ============ 为什么必须这样写 ============
    /// 用户原话：「先选择物品再通过左键点击地面生成，不要用先点击地面再选择物品的形式」。
    ///
    /// 若把生成方法直接挂 <c>[DebugAction(actionType = DebugActionType.ToolMap)]</c>，
    /// 引擎的流程是「先点地图格子，然后才调用方法」——那就变成先选格子再选物品，方向反了。
    ///
    /// 正确写法（本文件用的）：
    ///   · <c>actionType = DebugActionType.Action</c>：点菜单项立即执行，不碰地图
    ///   · 方法里自己 <c>Find.WindowStack.Add(new Dialog_DebugOptionListLister(...))</c>
    ///   · 每个选项用 <c>DebugMenuOptionMode.Tool</c>
    ///   · 引擎的 <c>Dialog_DebugOptionLister.DebugToolMap</c> 会先 <c>Close()</c>
    ///     关掉对话框，再设 <c>DebugTools.curTool</c>，于是选完自动进入点地图模式
    ///
    /// 同一形式已在 <see cref="MapComponent_GaiaEvent.DevSummonBoss"/> 验证过（T59）。
    /// </summary>
    public static class DevTools_Botania
    {
        private const string PackageId = "gz.botania";

        // ================================================================
        // 一、生成装备
        // ================================================================

        /// <summary>
        /// 生成装备：列出本模组所有 Apparel（护甲 / 头盔 / 护符）。
        /// 每次生成 1 件。
        /// </summary>
        [DebugAction("Botania", "生成装备",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSpawnEquipment()
        {
            List<ThingDef> defs = SpawnableDefs(IsEquipment);
            ShowPicker(defs, "Botania.DevSpawn.EquipTitle".Translate(), 1);
        }

        /// <summary>装备 = 有 <c>apparel</c> 的 ThingDef。</summary>
        private static bool IsEquipment(ThingDef def)
        {
            return def.apparel != null;
        }

        // ================================================================
        // 二、生成材料
        // ================================================================

        /// <summary>
        /// 生成材料：列出本模组所有「可堆叠的资源类物品」
        /// （锭 / 木 / 石 / 尘 / 石英 / 花瓣 / 蓝图）。
        /// 每次生成满一堆。
        /// </summary>
        [DebugAction("Botania", "生成材料",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSpawnMaterial()
        {
            List<ThingDef> defs = SpawnableDefs(IsMaterial);
            ShowPicker(defs, "Botania.DevSpawn.MaterialTitle".Translate(), -1);
        }

        /// <summary>
        /// 材料 = 物品类 且 不是装备 且 有堆叠上限（stackLimit &gt; 1）。
        ///
        /// 用「stackLimit &gt; 1」而不是列 thingCategories：
        ///   材料基类 <c>Botania_MaterialBase</c> 给了 stackLimit 75，
        ///   装备基类 <c>ApparelBase</c> 是 1。这条判据天然把两类分开，
        ///   以后加新材料不用改代码。
        /// </summary>
        private static bool IsMaterial(ThingDef def)
        {
            return def.apparel == null && def.stackLimit > 1;
        }

        // ================================================================
        // 三、召唤 Boss
        // ================================================================

        /// <summary>
        /// 召唤 Boss：列出本模组所有 combatPower &gt;= 400 的 PawnKindDef
        /// （盖亚 800 / 守望者 700 / 魔鹿 450）。
        /// 每次召唤 1 只，归到盖亚阵营（否则 Faction 为 null，召唤出来站着不动）。
        /// </summary>
        [DebugAction("Botania", "召唤 Boss",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSummonBoss()
        {
            List<PawnKindDef> kinds = BossKinds();
            if (kinds.Count == 0)
            {
                Messages.Message("Botania.DevBoss.Empty".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<DebugMenuOption> options = new List<DebugMenuOption>(kinds.Count);
            for (int i = 0; i < kinds.Count; i++)
            {
                PawnKindDef captured = kinds[i];
                options.Add(new DebugMenuOption(
                    captured.LabelCap,
                    DebugMenuOptionMode.Tool,
                    delegate { SpawnBossAt(captured); }));
            }

            Find.WindowStack.Add(new Dialog_DebugOptionListLister(
                options, "Botania.DevBoss.Title".Translate()));
        }

        private static List<PawnKindDef> BossKinds()
        {
            List<PawnKindDef> result = new List<PawnKindDef>();
            foreach (PawnKindDef def in DefDatabase<PawnKindDef>.AllDefs)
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
                if (def.combatPower < 400f)
                {
                    continue;
                }
                result.Add(def);
            }
            result.Sort((a, b) => string.Compare(a.LabelCap, b.LabelCap,
                StringComparison.CurrentCulture));
            return result;
        }

        private static void SpawnBossAt(PawnKindDef kind)
        {
            Map map = Find.CurrentMap;
            if (map == null || kind == null)
            {
                return;
            }

            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map))
            {
                Log.Error("[Botania] 召唤 Boss：鼠标位置不在地图内");
                return;
            }
            if (!cell.Walkable(map) || cell.Fogged(map))
            {
                IntVec3 near = CellFinder.RandomClosewalkCellNear(cell, map, 4,
                    c => c.Walkable(map) && !c.Fogged(map));
                if (near.IsValid)
                {
                    cell = near;
                }
            }

            Pawn boss = PawnGenerator.GeneratePawn(kind, GaiaFaction.Get());
            if (boss == null)
            {
                Log.Error("[Botania] Boss 生成失败: " + kind.defName);
                return;
            }
            if (kind.defName == "Botania_GaiaWorldSoul")
            {
                boss.Name = new NameSingle("Botania.GaiaBossName".Translate());
            }

            GenSpawn.Spawn(boss, cell, map);
            BotaniaDebug.Log("[Botania] 开发者召唤 Boss：" + boss.LabelCap);
            Messages.Message("Botania.DevBoss.Spawned".Translate(boss.LabelCap),
                new LookTargets(boss), MessageTypeDefOf.NeutralEvent, false);
        }

        // ================================================================
        // 公共部分
        // ================================================================

        /// <summary>本模组所有「物品类」且符合 <paramref name="predicate"/> 的 ThingDef。</summary>
        private static List<ThingDef> SpawnableDefs(Func<ThingDef, bool> predicate)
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
                if (!predicate(def))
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
        /// 弹出选择器。<paramref name="count"/> &gt; 0 用固定数量，
        /// &lt; 0 表示「按该 Def 的 stackLimit 给满一堆」。
        /// </summary>
        private static void ShowPicker(List<ThingDef> defs, string title, int count)
        {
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
                    delegate { SpawnItemAt(captured, count); }));
            }

            Find.WindowStack.Add(new Dialog_DebugOptionListLister(options, title));
        }

        private static void SpawnItemAt(ThingDef def, int count)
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

            int finalCount = count > 0 ? count : Mathf.Max(1, def.stackLimit);

            try
            {
                Thing made = ThingMaker.MakeThing(def, null);
                if (made == null)
                {
                    Log.Error("[Botania] 生成物品失败（MakeThing 返回 null）: " + def.defName);
                    return;
                }
                made.stackCount = finalCount;
                GenPlace.TryPlaceThing(made, cell, map, ThingPlaceMode.Near);
                SoundDefOf.Click.PlayOneShotOnCamera(map);
                BotaniaDebug.Log("[Botania] 开发者生成：" + def.defName + " x" + finalCount
                    + " @ " + cell);
            }
            catch (Exception e)
            {
                Log.Error("[Botania] 生成物品异常 " + def.defName + ": " + e);
            }
        }
    }
}
