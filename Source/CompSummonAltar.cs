using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 召唤祭坛：研究解锁后建造，投入指定材料即可召唤对应的 Boss。
    ///
    /// 设计意图（用户要求「研究后手动召唤」）：
    ///   玩家自己决定什么时候打，而不是被动等事件。
    ///   祭坛要放在开阔地，因为 Boss 会从祭坛旁边生成。
    ///
    /// 交互：选中祭坛 → 右侧出现「召唤」按钮 → 点一下扣材料、出 Boss。
    ///   材料不够或已有同种 Boss 存活时按钮禁用并给出原因。
    /// </summary>
    public class CompSummonAltar : ThingComp
    {
        /// <summary>上一次召唤的时刻，用来做冷却。</summary>
        private int lastSummonTick = -100000;

        public CompProperties_SummonAltar Props => (CompProperties_SummonAltar)props;

        private int Now => Find.TickManager.TicksGame;

        /// <summary>冷却是否已过。</summary>
        private bool CdReady => Now - lastSummonTick >= Props.cooldownTicks;

        /// <summary>冷却剩余秒数（给 gizmo 描述用）。</summary>
        private int CdRemainSec
        {
            get
            {
                int remain = Props.cooldownTicks - (Now - lastSummonTick);
                return remain > 0 ? Mathf.CeilToInt(remain / 60f) : 0;
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
            {
                yield return g;
            }
            if (parent == null || parent.Map == null || parent.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            Command_Action cmd = new Command_Action
            {
                defaultLabel = Props.gizmoLabelKey.Translate(),
                defaultDesc = BuildDesc(),
                icon = ContentFinder<Texture2D>.Get(Props.gizmoIconPath, false),
                action = TrySummon,
            };

            // 禁用条件：冷却中 / 已有同种 Boss 存活 / 材料不够
            AcceptanceReport report = CanSummonNow();
            if (!report.Accepted)
            {
                cmd.Disable(report.Reason);
            }
            yield return cmd;
        }

        private string BuildDesc()
        {
            string desc = Props.gizmoDescKey.Translate();
            // 材料清单
            if (Props.costList != null && Props.costList.Count > 0)
            {
                List<string> parts = new List<string>();
                for (int i = 0; i < Props.costList.Count; i++)
                {
                    ThingDefCountClass c = Props.costList[i];
                    if (c?.thingDef == null)
                    {
                        continue;
                    }
                    parts.Add(c.thingDef.label + " ×" + c.count);
                }
                if (parts.Count > 0)
                {
                    desc += "\n\n" + "Botania.SummonAltar.Cost".Translate() + string.Join("、", parts);
                }
            }
            if (!CdReady)
            {
                desc += "\n\n" + "Botania.SummonAltar.Cooldown".Translate(CdRemainSec);
            }
            return desc;
        }

        /// <summary>检查能不能召唤，返回不能的原因。</summary>
        private AcceptanceReport CanSummonNow()
        {
            if (!CdReady)
            {
                return new AcceptanceReport("Botania.SummonAltar.OnCooldown".Translate(CdRemainSec));
            }
            if (Props.bossKindDefName.NullOrEmpty())
            {
                return new AcceptanceReport("Botania.SummonAltar.NoBossDef".Translate());
            }
            // 同种 Boss 已存在：不允许叠
            if (AnySameBossAlive())
            {
                return new AcceptanceReport("Botania.SummonAltar.AlreadyAlive".Translate());
            }
            // 材料
            if (Props.costList != null)
            {
                for (int i = 0; i < Props.costList.Count; i++)
                {
                    ThingDefCountClass c = Props.costList[i];
                    if (c?.thingDef == null)
                    {
                        continue;
                    }
                    int have = CountOnMap(c.thingDef);
                    if (have < c.count)
                    {
                        return new AcceptanceReport(
                            "Botania.SummonAltar.NotEnough".Translate(c.thingDef.label, have, c.count));
                    }
                }
            }
            return AcceptanceReport.WasAccepted;
        }

        /// <summary>地图上（含储存区和地面）某种物品的总数。</summary>
        private int CountOnMap(ThingDef def)
        {
            Map map = parent.Map;
            if (map == null)
            {
                return 0;
            }
            int total = 0;
            List<Thing> things = map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t == null || t.Destroyed || !t.Spawned)
                {
                    continue;
                }
                total += t.stackCount;
            }
            return total;
        }

        /// <summary>地图上是否已有同种 Boss 存活。</summary>
        private bool AnySameBossAlive()
        {
            Map map = parent.Map;
            if (map == null || Props.bossKindDefName.NullOrEmpty())
            {
                return false;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(Props.bossKindDefName);
            if (kind == null)
            {
                return false;
            }
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.kindDef != kind)
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        /// <summary>扣材料 → 召唤 Boss。</summary>
        private void TrySummon()
        {
            if (parent == null || parent.Map == null)
            {
                return;
            }
            AcceptanceReport report = CanSummonNow();
            if (!report.Accepted)
            {
                Messages.Message(report.Reason, parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(Props.bossKindDefName);
            if (kind == null)
            {
                Messages.Message("Botania.SummonAltar.NoBossDef".Translate(), parent,
                    MessageTypeDefOf.NegativeEvent, false);
                return;
            }

            Map map = parent.Map;

            // 1) 扣材料（从地图上逐个拿走）
            if (Props.costList != null)
            {
                for (int i = 0; i < Props.costList.Count; i++)
                {
                    ThingDefCountClass c = Props.costList[i];
                    if (c?.thingDef == null)
                    {
                        continue;
                    }
                    ConsumeFromMap(map, c.thingDef, c.count);
                }
            }

            // 2) 找生成位置：祭坛旁边，避开阻挡
            IntVec3 spawnCell = FindSpawnCell(map);
            if (!spawnCell.IsValid)
            {
                Messages.Message("Botania.SummonAltar.NoSpace".Translate(), parent,
                    MessageTypeDefOf.NegativeEvent, false);
                return;
            }

            // 3) 生成 Boss，归属敌对派系
            Faction faction = Props.bossFactionDefName.NullOrEmpty()
                ? null
                : Find.FactionManager.FirstFactionOfDef(
                    DefDatabase<FactionDef>.GetNamedSilentFail(Props.bossFactionDefName));
            if (faction == null)
            {
                faction = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate);
            }

            Pawn boss = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind, faction, PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true));
            if (boss == null)
            {
                Messages.Message("Botania.SummonAltar.SpawnFailed".Translate(), parent,
                    MessageTypeDefOf.NegativeEvent, false);
                return;
            }
            GenSpawn.Spawn(boss, spawnCell, map, WipeMode.Vanish);

            lastSummonTick = Now;

            // 4) 提示 + 镜头
            Find.LetterStack.ReceiveLetter(
                Props.letterLabelKey.Translate(),
                Props.letterTextKey.Translate(),
                LetterDefOf.ThreatBig,
                new LookTargets(boss));
            CameraJumper.TryJump(spawnCell, map);
        }

        /// <summary>从地图上拿走指定数量的物品。</summary>
        private static void ConsumeFromMap(Map map, ThingDef def, int count)
        {
            int remain = count;
            List<Thing> things = map.listerThings.ThingsOfDef(def);
            // 从后往前删，避免遍历时集合变动
            for (int i = things.Count - 1; i >= 0 && remain > 0; i--)
            {
                Thing t = things[i];
                if (t == null || t.Destroyed || !t.Spawned)
                {
                    continue;
                }
                int take = Mathf.Min(remain, t.stackCount);
                remain -= take;
                if (take >= t.stackCount)
                {
                    t.Destroy(DestroyMode.Vanish);
                }
                else
                {
                    t.stackCount -= take;
                }
            }
        }

        /// <summary>在祭坛周围找一个能站人的格子。</summary>
        private IntVec3 FindSpawnCell(Map map)
        {
            IntVec3 center = parent.Position;
            int radius = Props.spawnRadius;
            // 由近到远螺旋搜索
            for (int r = 1; r <= radius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        // 只看当前这一圈
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
                        {
                            continue;
                        }
                        IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                        if (!c.InBounds(map) || !c.Walkable(map) || c.Fogged(map))
                        {
                            continue;
                        }
                        if (c.GetFirstPawn(map) != null)
                        {
                            continue;
                        }
                        return c;
                    }
                }
            }
            return IntVec3.Invalid;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastSummonTick, "summonAltarLastTick", -100000);
        }

        public override string CompInspectStringExtra()
        {
            if (!CdReady)
            {
                return "Botania.SummonAltar.Cooldown".Translate(CdRemainSec);
            }
            return null;
        }
    }

    /// <summary>召唤祭坛的 comp 属性。</summary>
    public class CompProperties_SummonAltar : CompProperties
    {
        /// <summary>要召唤的 PawnKindDef 名。</summary>
        public string bossKindDefName = "";

        /// <summary>Boss 归属的派系 Def 名（留空则用海盗）。</summary>
        public string bossFactionDefName = "";

        /// <summary>召唤材料。</summary>
        public List<ThingDefCountClass> costList = new List<ThingDefCountClass>();

        /// <summary>冷却（tick）。</summary>
        public int cooldownTicks = 3600;

        /// <summary>生成半径（格）。</summary>
        public int spawnRadius = 6;

        // ---- 界面文案 key ----
        public string gizmoLabelKey = "Botania.SummonAltar.Label";
        public string gizmoDescKey = "Botania.SummonAltar.Desc";
        public string gizmoIconPath = "UI/Commands/BotaniaSummon";
        public string letterLabelKey = "Botania.SummonAltar.LetterLabel";
        public string letterTextKey = "Botania.SummonAltar.LetterText";

        public CompProperties_SummonAltar()
        {
            compClass = typeof(CompSummonAltar);
        }
    }
}
