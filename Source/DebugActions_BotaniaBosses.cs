using System;
using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 开发者工具：直接召唤本模组的 Boss。
    ///
    /// ============ 为什么需要这个工具 ============
    /// 正式流程召唤 Boss 要满足一堆前置：
    ///   1. 研究完 Botania_Infusion（精灵）/ Botania_Terrasteel（泰拉）
    ///   2. 建好祭坛（精灵祭坛 活石30 + 精灵石英10，泰拉祭坛 活石40 + 泰拉钢锭12）
    ///   3. 备齐召唤材料（妖精尘20 + 源质锭5 / 泰拉钢锭20 + 盖亚核心1）
    ///   4. 等冷却（精灵 3600 tick = 60 秒，泰拉 4800 tick = 80 秒）
    /// 调技能手感时每次都要走一遍这流程，改一个数字就要重来一次，完全没法迭代。
    ///
    /// 这个工具直接 Spawn，跳过全部前置，点一下就出一只。
    ///
    /// ============ 用法 ============
    /// 开发者模式 -> 打开调试操作菜单 -> Botania 分类 -> 召唤 Boss
    /// 弹出列表（魔鹿 / 守望者 / 盖亚），选中后鼠标左键点地图上的位置。
    ///
    /// 生成时自动归到 Botania_Gaia 敌对派系，否则它不会把玩家当敌人。
    /// </summary>
    public static class DebugActions_BotaniaBosses
    {
        private const string PackageId = "gz.botania";

        [DebugAction("Botania", "召唤 Boss", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap, displayPriority = -1)]
        private static void SummonBoss()
        {
            List<DebugMenuOption> options = new List<DebugMenuOption>();
            foreach (PawnKindDef kind in BossKinds())
            {
                PawnKindDef captured = kind;
                options.Add(new DebugMenuOption(captured.LabelCap, DebugMenuOptionMode.Tool,
                    delegate { SpawnAt(captured); }));
            }

            if (options.Count == 0)
            {
                Messages.Message("Botania.DevBoss.Empty".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new Dialog_DebugOptionListLister(
                options, "Botania.DevBoss.Title".Translate()));
        }

        /// <summary>本模组的 Boss PawnKindDef（按中文名排序）。</summary>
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
                // Boss 判定：战斗力 >= 400。小怪（Spawnling 之类）不列进来，
                // 否则列表里混进一堆杂兵，找 Boss 还得翻。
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

        private static void SpawnAt(PawnKindDef kind)
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map))
            {
                return;
            }
            // 必须指定敌对派系，否则生成出来的 Pawn 没有 Faction，
            // 它的索敌逻辑（FindNearestEnemy 里判 HostileTo）会永远找不到目标，
            // 表现为「召唤出来但站着不动」。
            Faction faction = Find.FactionManager.FirstFactionOfDef(
                DefDatabase<FactionDef>.GetNamedSilentFail("Botania_Gaia"));
            if (faction == null)
            {
                faction = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate);
            }

            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind, faction, PawnGenerationContext.NonPlayer, map.Tile,
                forceGenerateNewPawn: true));
            if (pawn == null)
            {
                return;
            }
            GenPlace.TryPlaceThing(pawn, cell, map, ThingPlaceMode.Near);
            Messages.Message("Botania.DevBoss.Spawned".Translate(kind.LabelCap),
                new LookTargets(cell, map), MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
