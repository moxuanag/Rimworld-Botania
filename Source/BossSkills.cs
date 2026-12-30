using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Botania
{
    public enum WardenSkill { None, Shoot, Slash, Leap }

    public static class WardenSkills
    {
        // 伤害和弹速由 Botania_TerrasteelBolt 的弹丸定义控制。
        public const float GunRange = 25f;
        public const int ShotInterval = 120;
        public const int AimTicks = 36;
        public const float MeleeRange = 2f;
        public const int ComboLength = 4;
        public const int SlashWindup = 21;
        public const int SlashInterval = 90;
        public const float SwordDamage = 28f;
        public const float SwordArmorPen = 0.45f;
        public const int LeapRange = 10;
        public const int LeapCooldown = 480;
        public const int LeapWindup = 30;
        public const int LeapFlight = 30;
    }

    internal enum StagSkill { None, Charge, IceWave, Roots }

    internal static class StagSkills
    {
        public const int ChargeRange = 12;
        public const int ChargeWarn = 90;
        public const int ChargeCooldown = 900;
        public const int ChargeStep = 3;
        public const float ChargeDamage = 22f;
        public const float IceRange = 9f;
        public const int IceWarn = 90;
        public const int IceCooldown = 720;
        public const float IceDamage = 12f;
        public const float RootsRange = 18f;
        public const float RootsRadius = 2.5f;
        public const int RootsWarn = 105;
        public const int RootsCooldown = 1080;
        public const int RootsDuration = 120;
        public const int Recovery = 120;
    }

    public static class BossSkillGeometry
    {
        private const float PracticeRange = 12f;

        public static bool IsEnemy(Pawn boss, Thing target) =>
            target != null && target != boss && target.Spawned && target.Map == boss.Map
            && target is not Pawn { Downed: true } && target is not Pawn { Dead: true }
            && (target is Pawn_TrainingDummy
                || target.Faction != null && boss.Faction != null && target.HostileTo(boss));

        // 优先选择视野内的目标，避免隔墙的近敌挡住面前可以攻击的敌人。
        public static Thing FindNearestEnemy(Pawn boss)
        {
            Map map = boss.Map;
            Thing best = null;
            float bestScore = float.MaxValue;
            foreach (Thing target in map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget))
            {
                if (target is Pawn_TrainingDummy || !IsEnemy(boss, target))
                {
                    continue;
                }
                float distance = boss.Position.DistanceTo(target.Position);
                if (distance > 60f || distance >= bestScore)
                {
                    continue;
                }
                if (!GenSight.LineOfSightToThing(boss.Position, target, map, true))
                {
                    if (bestScore < 60f || !boss.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                    {
                        continue;
                    }
                    distance += 60f;
                }
                if (distance < bestScore)
                {
                    best = target;
                    bestScore = distance;
                }
            }
            return best ?? FindPracticeTarget(boss);
        }

        // 三个 Boss 仅在没有正常目标时选取近处的练习靶，不穿墙寻靶。
        // 关闭开发者模式后仍可手动攻击，范围技能也能继续波及人偶。
        internal static Pawn FindPracticeTarget(Pawn boss)
        {
            if (!Prefs.DevMode) return null;
            Pawn nearest = null;
            float range = PracticeRange;
            foreach (Pawn pawn in boss.Map.mapPawns.AllPawnsSpawned)
            {
                if (pawn is not Pawn_TrainingDummy || pawn.Dead || pawn.Downed) continue;
                float distance = pawn.Position.DistanceTo(boss.Position);
                if (distance > range || !GenSight.LineOfSightToThing(boss.Position, pawn, boss.Map, true)
                    || !boss.CanReach(pawn, PathEndMode.Touch, Danger.Deadly)) continue;
                range = distance;
                nearest = pawn;
            }
            return nearest;
        }

        // 施法中止已经下发的追击任务。只改 JobGiver 不会打断正在执行的任务。
        public static void StopPursuit(Pawn boss)
        {
            if (boss.CurJobDef == JobDefOf.Goto || boss.CurJobDef == JobDefOf.AttackMelee)
            {
                boss.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            boss.pather?.StopDead();
        }

        /// <summary>路径包含终点，不包含施法者所在格。</summary>
        public static List<IntVec3> Line(IntVec3 from, IntVec3 to)
        {
            List<IntVec3> cells = new List<IntVec3>();
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(from, to))
            {
                if (cell != from)
                {
                    cells.Add(cell);
                }
            }
            if (from != to && (cells.Count == 0 || cells[cells.Count - 1] != to))
            {
                cells.Add(to);
            }
            return cells;
        }
        /// <summary>把任意方向归一到 8 方向之一。</summary>
        public static IntVec3 NormalizeDir(IntVec3 dir)
        {
            if (!dir.IsValid || (dir.x == 0 && dir.z == 0))
            {
                return IntVec3.Invalid;
            }
            int dx = dir.x == 0 ? 0 : (dir.x > 0 ? 1 : -1);
            int dz = dir.z == 0 ? 0 : (dir.z > 0 ? 1 : -1);
            return new IntVec3(dx, 0, dz);
        }

        /// <summary>
        /// 圆盘内的格子（含中心）。radius 单位是格。
        /// 与 GaiaSkills.RingCells 的区别：那个是环带（内外半径），这个是实心圆。
        /// </summary>
        public static List<IntVec3> DiscCells(Map map, IntVec3 center, float radius)
        {
            List<IntVec3> cells = new List<IntVec3>();
            if (map == null)
            {
                return cells;
            }
            int r = Mathf.CeilToInt(radius);
            float r2 = radius * radius;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (dx * dx + dz * dz > r2)
                    {
                        continue;
                    }
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (c.InBounds(map))
                    {
                        cells.Add(c);
                    }
                }
            }
            return cells;
        }

        /// <summary>
        /// 给范围内所有敌对小人挂一个 Hediff（已存在则刷新时长）。
        ///
        /// 为什么统一走这个方法：三个 Boss 有五个技能都要挂 Hediff，
        /// 每个技能各写一遍「遍历格子 → 找 Pawn → 判敌对 → 加/刷新」会重复五份。
        /// </summary>
        public static void ApplyHediffInCells(Map map, Faction bossFaction, List<IntVec3> cells,
            HediffDef def, int durationTicks, string defNameForLog)
        {
            if (map == null || cells == null || def == null)
            {
                return;
            }
            HashSet<Pawn> seen = new HashSet<Pawn>();
            for (int i = 0; i < cells.Count; i++)
            {
                List<Thing> things = cells[i].GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    Pawn p = things[j] as Pawn;
                    if (p == null || p.Dead || p.Downed || !seen.Add(p))
                    {
                        continue;
                    }
                    if (p.Faction == null || bossFaction == null || !p.Faction.HostileTo(bossFaction))
                    {
                        continue;
                    }
                    if (p.health == null)
                    {
                        continue;
                    }
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
                    if (h == null)
                    {
                        h = HediffMaker.MakeHediff(def, p);
                        h.Severity = 1f;
                        p.health.AddHediff(h);
                    }
                    else
                    {
                        h.Severity = 1f;
                    }
                    // 两种时长控制：自定义 Rooted 组件 / Disappears 组件
                    HediffComp_Rooted rooted = h.TryGetComp<HediffComp_Rooted>();
                    if (rooted != null && durationTicks > 0)
                    {
                        rooted.SetDuration(durationTicks);
                        continue;
                    }
                    HediffComp_Disappears disappears = h.TryGetComp<HediffComp_Disappears>();
                    if (disappears != null && durationTicks > 0)
                    {
                        disappears.ticksToDisappear = durationTicks;
                    }
                }
            }
        }
    }

    /// <summary>鹿 boss 爆炸法阵数值。</summary>
    public static class StagRune
    {
        public const int Interval = 900;
        public const int WarnTicks = 300;
        public const float Damage = 35f;
        public const float Radius = 3.0f;
        public const float DiameterCells = Radius * 2f;
        public const int ImpactTicks = 60;
        public const string RuneTexture = "Things/Mote/Botania/StagRuneCircle768";
        // 已经施放的法阵会把淡出贴图路径写入存档，重绘后仍沿用原路径。
        public const string ImpactTexture = "Things/Mote/Botania/StagWaterColumn768";
        // 6 格宽的图上，轰击光心在 (384, 512)，比图心低 128 像素。
        public const float ImpactOffsetZ = 1f;
        public static readonly Color StartColor = Color.white;
        public static readonly Color EndColor = Color.red;
    }
}
