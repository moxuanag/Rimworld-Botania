using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 泰拉 Boss：泰拉守望者（人形）。重装型。
    ///
    /// 三个技能（全部带预警 + 范围显示）：
    ///   大地之握 —— 范围定身 + 伤害
    ///   钢之壁   —— 自身护盾 + 反伤
    ///   崩地     —— 大范围高伤害 + 击倒
    ///
    /// 与 Pawn_GaiaBoss 的关系：独立实现，只复用 GaiaSkills 的静态工具。
    /// 与 Pawn_ElfStag 的关系：状态机同构，但数值与技能完全不同（一慢一快、一厚一薄）。
    /// </summary>
    public class Pawn_TerrasteelWarden : Pawn
    {
        // ---------------- 存档字段 ----------------
        private WardenSkill currentSkill = WardenSkill.None;
        private int skillWarnUntil = -1;
        private int skillActUntil = -1;
        private bool skillApplied;
        private List<IntVec3> skillCells = new List<IntVec3>();
        private IntVec3 skillTarget = IntVec3.Invalid;
        private List<int> skillCdUntil = new List<int> { 0, 0, 0, 0 };

        /// <summary>护盾剩余量。</summary>
        private float shield;
        /// <summary>护盾消失时刻。</summary>
        private int shieldUntil = -1;

        private Thing currentTarget;
        private int nextTargetScanTick = -1;

        private int Now => Find.TickManager.TicksGame;

        private const int ActTicks = 30;

        public bool IsBusyCasting => currentSkill != WardenSkill.None;
        public Thing AITarget => currentTarget;
        public WardenSkill CurrentSkill => currentSkill;
        public float Shield => shield;
        public bool HasShield => shield > 0f && Now < shieldUntil;

        // ================= 生命周期 =================

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (skillCdUntil == null || skillCdUntil.Count < 4)
            {
                skillCdUntil = new List<int> { 0, 0, 0, 0 };
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (Dead || Map == null)
            {
                return;
            }
            TickShield();
            TickSkills();
            TickCombat();
        }

        // ================= 护盾 =================

        private void TickShield()
        {
            if (shield > 0f && Now >= shieldUntil)
            {
                shield = 0f;
                shieldUntil = -1;
            }
        }

        /// <summary>
        /// 护盾吸收伤害 + 反伤。
        /// 走 PreApplyDamage（和 Pawn_GaiaBoss 同一套），
        /// 吸收掉的部分不落到血量上。
        /// </summary>
        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PreApplyDamage(ref dinfo, out absorbed);
            if (absorbed || shield <= 0f || Now >= shieldUntil)
            {
                return;
            }
            float incoming = dinfo.Amount;
            if (incoming <= 0f)
            {
                return;
            }
            // 反伤：对攻击者造成一部分伤害
            Thing instigator = dinfo.Instigator;
            Pawn attacker = instigator as Pawn;
            if (attacker != null && !attacker.Dead && attacker.Spawned)
            {
                float reflect = incoming * WardenSkills.WallReflectFactor;
                if (reflect > 0.5f)
                {
                    attacker.TakeDamage(new DamageInfo(DamageDefOf.Blunt, reflect, 0.3f, -1f, this));
                }
            }
            // 护盾扣减
            float absorbedAmount = Mathf.Min(shield, incoming);
            shield -= absorbedAmount;
            if (shield <= 0f)
            {
                shield = 0f;
                shieldUntil = -1;
            }
            // 全部吸收：本次伤害不落到血量
            if (absorbedAmount >= incoming)
            {
                absorbed = true;
                dinfo.SetAmount(0f);
            }
            else
            {
                dinfo.SetAmount(incoming - absorbedAmount);
            }
        }

        // ================= 技能状态机 =================

        private void TickSkills()
        {
            if (currentSkill != WardenSkill.None)
            {
                AdvanceSkill();
                return;
            }
            TryPickSkill();
        }

        private void AdvanceSkill()
        {
            if (!skillApplied && Now >= skillWarnUntil)
            {
                ApplySkillEffect(currentSkill, skillTarget);
                skillApplied = true;
            }
            if (Now >= skillActUntil)
            {
                EndSkill();
            }
        }

        private void EndSkill()
        {
            currentSkill = WardenSkill.None;
            skillApplied = false;
            skillCells.Clear();
            skillTarget = IntVec3.Invalid;
            skillWarnUntil = -1;
            skillActUntil = -1;
        }

        private void BeginSkill(WardenSkill skill, IntVec3 target, int warnTicks)
        {
            currentSkill = skill;
            skillTarget = target;
            skillApplied = false;
            skillWarnUntil = Now + warnTicks;
            skillActUntil = skillWarnUntil + ActTicks;
            skillCells = PreviewCellsFor(skill, target);
        }

        private List<IntVec3> PreviewCellsFor(WardenSkill skill, IntVec3 target)
        {
            switch (skill)
            {
                case WardenSkill.EarthGrip:
                    return BossSkillGeometry.DiscCells(Map, Position, WardenSkills.GripRadius);
                case WardenSkill.GroundShatter:
                    return BossSkillGeometry.DiscCells(Map, Position, WardenSkills.ShatterRadius);
                case WardenSkill.SteelWall:
                    // 自身增益，不画范围
                    return new List<IntVec3>();
                default:
                    return new List<IntVec3>();
            }
        }

        /// <summary>
        /// 技能选择。优先级：
        ///   崩地（附近人多）→ 大地之握（有人贴脸）→ 钢之壁（血量低于一半）
        /// 慢速重装型的设计意图：不追人，等人来，来一个控一个。
        /// </summary>
        private void TryPickSkill()
        {
            Thing target = currentTarget;
            if (target == null || target.Destroyed || !target.Spawned)
            {
                return;
            }
            float dist = target.Position.DistanceTo(Position);
            int nearby = CountNearbyEnemies(WardenSkills.ShatterRadius);

            // 1) 崩地：范围内有 2 个以上敌人
            if (CdReady(WardenSkill.GroundShatter) && nearby >= 2)
            {
                BeginSkill(WardenSkill.GroundShatter, Position, WardenSkills.ShatterWarn);
                SetCd(WardenSkill.GroundShatter, WardenSkills.ShatterCd);
                return;
            }

            // 2) 大地之握：目标在握取半径内
            if (CdReady(WardenSkill.EarthGrip) && dist <= WardenSkills.GripRadius)
            {
                BeginSkill(WardenSkill.EarthGrip, target.Position, WardenSkills.GripWarn);
                SetCd(WardenSkill.EarthGrip, WardenSkills.GripCd);
                return;
            }

            // 3) 钢之壁：血量低于 50% 且没护盾
            if (CdReady(WardenSkill.SteelWall) && !HasShield && HealthBelowHalf())
            {
                BeginSkill(WardenSkill.SteelWall, Position, 0);
                SetCd(WardenSkill.SteelWall, WardenSkills.WallCd);
                return;
            }
        }

        private bool HealthBelowHalf()
        {
            if (health == null)
            {
                return false;
            }
            float max = MaxHitPoints;
            return max > 0f && health.summaryHealth.SummaryHealthPercent < 0.5f;
        }

        private void ApplySkillEffect(WardenSkill skill, IntVec3 target)
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            switch (skill)
            {
                case WardenSkill.EarthGrip:
                {
                    List<IntVec3> cells = BossSkillGeometry.DiscCells(map, Position, WardenSkills.GripRadius);
                    GaiaSkills.DamagePawnsInCells(map, cells, DamageDefOf.Blunt,
                        WardenSkills.GripDamage, this, WardenSkills.GripArmorPen);
                    ApplyGripHediff(map, cells);
                    break;
                }
                case WardenSkill.SteelWall:
                {
                    shield = WardenSkills.WallShield;
                    shieldUntil = Now + WardenSkills.WallDuration;
                    break;
                }
                case WardenSkill.GroundShatter:
                {
                    List<IntVec3> cells = BossSkillGeometry.DiscCells(map, Position, WardenSkills.ShatterRadius);
                    GaiaSkills.DamagePawnsInCells(map, cells, DamageDefOf.Blunt,
                        WardenSkills.ShatterDamage, this, WardenSkills.ShatterArmorPen);
                    // 击倒：给范围内敌对小人挂「倒地」状态
                    DownInCells(map, cells);
                    break;
                }
            }
        }

        /// <summary>给范围内敌对小人挂定身 Hediff。</summary>
        private void ApplyGripHediff(Map map, List<IntVec3> cells)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(WardenSkills.GripHediffDef);
            if (def == null)
            {
                Log.ErrorOnce("[Botania] 找不到 HediffDef: " + WardenSkills.GripHediffDef, 7712002);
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
                    if (p.Faction == null || !p.Faction.HostileTo(Faction))
                    {
                        continue;
                    }
                    if (p.health == null)
                    {
                        continue;
                    }
                    Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(def);
                    Hediff h = existing;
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
                    HediffComp_Disappears disappears = h.TryGetComp<HediffComp_Disappears>();
                    if (disappears != null)
                    {
                        disappears.ticksToDisappear = WardenSkills.GripRootTicks;
                    }
                }
            }
        }

        /// <summary>
        /// 崩地的击倒：让范围内敌对小人短暂倒地。
        ///
        /// 为什么用 HediffDefOf.Anesthetic：
        ///   原版没有「强制倒地」的独立 HediffDef，麻醉（Anesthetic）就是原版
        ///   让人倒地不起的机制（手术时用）。挂上 + 设短时长即可，
        ///   倒地原因在健康面板里看得见，玩家能追溯。
        /// </summary>
        private void DownInCells(Map map, List<IntVec3> cells)
        {
            HediffDef def = HediffDefOf.Anesthetic;
            if (def == null)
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
                    if (p.Faction == null || !p.Faction.HostileTo(Faction))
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
                    HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
                    if (d != null)
                    {
                        d.ticksToDisappear = 120;
                    }
                }
            }
        }

        // ================= 索敌 =================

        private void TickCombat()
        {
            if (Now >= nextTargetScanTick)
            {
                nextTargetScanTick = Now + 30;
                currentTarget = FindNearestEnemy();
            }
        }

        private Thing FindNearestEnemy()
        {
            Map map = Map;
            if (map == null)
            {
                return null;
            }
            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
            Thing best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                Thing th = candidates[i];
                if (th == null || th == this || th.Destroyed || !th.Spawned)
                {
                    continue;
                }
                if (th.Faction == null || !th.Faction.HostileTo(Faction))
                {
                    continue;
                }
                if (th is Pawn p && p.Downed)
                {
                    continue;
                }
                float d = th.Position.DistanceTo(Position);
                if (d > WardenSkills.MaxAggroRange)
                {
                    continue;
                }
                if (d < bestDist)
                {
                    bestDist = d;
                    best = th;
                }
            }
            return best;
        }

        private int CountNearbyEnemies(float radius)
        {
            Map map = Map;
            if (map == null)
            {
                return 0;
            }
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            int count = 0;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed)
                {
                    continue;
                }
                if (p.Faction == null || !p.Faction.HostileTo(Faction))
                {
                    continue;
                }
                if (p.Position.DistanceTo(Position) <= radius)
                {
                    count++;
                }
            }
            return count;
        }

        // ================= 冷却 =================

        private bool CdReady(WardenSkill skill)
        {
            int idx = (int)skill;
            if (skillCdUntil == null || idx < 0 || idx >= skillCdUntil.Count)
            {
                return true;
            }
            return Now >= skillCdUntil[idx];
        }

        private void SetCd(WardenSkill skill, int ticks)
        {
            int idx = (int)skill;
            if (skillCdUntil == null || idx < 0 || idx >= skillCdUntil.Count)
            {
                return;
            }
            skillCdUntil[idx] = Now + ticks;
        }

        // ================= 预警 =================

        public bool TryGetTelegraph(out List<IntVec3> cells, out Color color)
        {
            cells = null;
            color = Color.white;
            if (currentSkill == WardenSkill.None || skillCells == null || skillCells.Count == 0)
            {
                return false;
            }
            color = Now < skillWarnUntil
                ? new Color(1f, 0.55f, 0.15f, 0.55f)
                : new Color(0.8f, 0.4f, 0.1f, 0.35f);
            cells = skillCells;
            return true;
        }

        // ================= 存档 =================

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref currentSkill, "wardenSkill", WardenSkill.None);
            Scribe_Values.Look(ref skillWarnUntil, "wardenWarnUntil", -1);
            Scribe_Values.Look(ref skillActUntil, "wardenActUntil", -1);
            Scribe_Values.Look(ref skillApplied, "wardenSkillApplied", false);
            Scribe_Values.Look(ref skillTarget, "wardenSkillTarget", IntVec3.Invalid);
            Scribe_Collections.Look(ref skillCells, "wardenSkillCells", LookMode.Value);
            Scribe_Collections.Look(ref skillCdUntil, "wardenCdUntil", LookMode.Value);
            Scribe_Values.Look(ref shield, "wardenShield", 0f);
            Scribe_Values.Look(ref shieldUntil, "wardenShieldUntil", -1);
            Scribe_References.Look(ref currentTarget, "wardenTarget");
            Scribe_Values.Look(ref nextTargetScanTick, "wardenNextScan", -1);
        }
    }
}
