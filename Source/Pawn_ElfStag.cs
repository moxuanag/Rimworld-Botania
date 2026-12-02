using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 精灵 Boss：阿尔夫海姆之鹿（有角魔鹿）。敏捷型。
    ///
    /// ============ 三个技能（覆盖伤害 / 控制 / 增益 / 减益） ============
    ///   角冲     伤害 + 控制   直线冲锋，撞到的单位掉血并被推开
    ///   林间疾驰 增益         短时大幅加速 + 闪避，逼你等它停下
    ///   惊鹿回望 减益         范围砍命中/闪避/瞄准，让它的冲锋更难躲
    ///
    /// ============ 设计意图 ============
    /// 快、脆、贴脸打。三个技能串成一个循环：
    ///   疾驰冲上来 → 角冲撞飞你 → 你想反击，但被惊鹿回望砍了命中，打不中它。
    /// 破解方式：等它技能间隙（冷却期）集中输出，因为它的血量只有盖亚的三分之一。
    ///
    /// 与 Pawn_GaiaBoss 的关系：**不复用**。
    ///   GaiaBoss 有 3000 行、绑定了世界之魂/阶段护盾/破墙/召唤种子等专属逻辑，
    ///   抽基类风险远大于收益。这里独立实现，只复用 GaiaSkills 的静态几何与伤害工具。
    ///
    /// 状态机与 GaiaBoss 同构（这样玩家手感一致、代码也好读）：
    ///   Idle --(索敌成功)--> Warn --(预警结束)--> Act --(动画结束)--> Cooldown --> Idle
    /// </summary>
    public class Pawn_ElfStag : Pawn
    {
        // ---------------- 存档字段 ----------------
        private StagSkill currentSkill = StagSkill.None;
        /// <summary>当前技能的预警结束时刻。</summary>
        private int skillWarnUntil = -1;
        /// <summary>当前技能的效果生效时刻（= 预警结束 + 动作时长）。</summary>
        private int skillActUntil = -1;
        /// <summary>技能已经真正生效过，避免重复结算。</summary>
        private bool skillApplied;
        /// <summary>预警格子缓存。</summary>
        private List<IntVec3> skillCells = new List<IntVec3>();
        /// <summary>技能落点（角冲的终点方向依据）。</summary>
        private IntVec3 skillTarget = IntVec3.Invalid;
        /// <summary>每个技能的冷却结束时刻，按枚举序号索引。</summary>
        private List<int> skillCdUntil = new List<int> { 0, 0, 0, 0 };
        /// <summary>林间疾驰的结束时刻。</summary>
        private int fleetUntil = -1;
        /// <summary>当前索敌目标。</summary>
        private Thing currentTarget;
        private int nextTargetScanTick = -1;

        // ---------------- 常量 ----------------
        private int Now => Find.TickManager.TicksGame;

        /// <summary>技能动作时长：预警结束后还要「做」这么久才结算。</summary>
        private const int ActTicks = 30;

        /// <summary>是否正在施法（施法期间不移动，由 JobGiver 返回 Wait）。</summary>
        public bool IsBusyCasting => currentSkill != StagSkill.None;

        /// <summary>当前索敌目标，供 JobGiver 读取。</summary>
        public Thing AITarget => currentTarget;

        /// <summary>是否处于疾驰状态。</summary>
        public bool IsFleetFooted => Now < fleetUntil;

        /// <summary>当前技能（供预警组件读取）。</summary>
        public StagSkill CurrentSkill => currentSkill;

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
            TickSkills();
            TickCombat();
            SyncFleetHediff();
        }

        // ================= 技能状态机 =================

        private void TickSkills()
        {
            if (currentSkill != StagSkill.None)
            {
                AdvanceSkill();
                return;
            }
            TryPickSkill();
        }

        /// <summary>预警 → 生效 → 收尾。</summary>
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
            currentSkill = StagSkill.None;
            skillApplied = false;
            skillCells.Clear();
            skillTarget = IntVec3.Invalid;
            skillWarnUntil = -1;
            skillActUntil = -1;
        }

        private void BeginSkill(StagSkill skill, IntVec3 target, int warnTicks)
        {
            currentSkill = skill;
            skillTarget = target;
            skillApplied = false;
            skillWarnUntil = Now + warnTicks;
            skillActUntil = skillWarnUntil + ActTicks;
            skillCells = PreviewCellsFor(skill, target);
        }

        /// <summary>算出某个技能的预警格子。</summary>
        private List<IntVec3> PreviewCellsFor(StagSkill skill, IntVec3 target)
        {
            switch (skill)
            {
                case StagSkill.HornCharge:
                {
                    IntVec3 dir = target.IsValid ? (target - Position) : IntVec3.North;
                    return BossSkillGeometry.ChargeCells(Map, Position, dir,
                        StagSkills.ChargeRange, StagSkills.ChargeHalfWidth);
                }
                case StagSkill.DreadCall:
                    return BossSkillGeometry.DiscCells(Map, Position, StagSkills.DreadRadius);
                case StagSkill.FleetFooted:
                    // 自身增益，不画范围
                    return new List<IntVec3>();
                default:
                    return new List<IntVec3>();
            }
        }

        /// <summary>
        /// 技能选择：有目标时按优先级挑一个「冷却好了 + 条件满足」的。
        ///
        /// 优先级设计的依据（为什么是这个顺序）：
        ///   1. 惊鹿回望  —— 附近有 2 人以上才放。先削命中，后面冲锋才更容易命中。
        ///   2. 角冲      —— 距离 8 格内。这是主要输出手段。
        ///   3. 林间疾驰  —— 目标跑远了（超过交战距离 1.5 倍）才追，否则浪费增益。
        ///
        /// 上一版顺序是「角冲 → 鹿鸣 → 疾驰」，问题在于角冲冷却只要 6 秒，
        /// 而鹿鸣要等 25 秒，实际上鹿鸣几乎永远轮不到。现在把减益提到最前面，
        /// 保证它每 25 秒一定会放一次。
        /// </summary>
        private void TryPickSkill()
        {
            Thing target = currentTarget;
            if (target == null || target.Destroyed || !target.Spawned)
            {
                return;
            }
            float dist = target.Position.DistanceTo(Position);

            // 1) 惊鹿回望：附近敌人 >= 2 才放，单挑放着浪费
            if (CdReady(StagSkill.DreadCall) && CountNearbyEnemies(StagSkills.DreadRadius) >= 2)
            {
                BeginSkill(StagSkill.DreadCall, Position, StagSkills.DreadWarn);
                SetCd(StagSkill.DreadCall, StagSkills.DreadCd);
                return;
            }

            // 2) 角冲：目标在冲锋距离内、且冷却好了
            if (dist <= StagSkills.ChargeRange && CdReady(StagSkill.HornCharge))
            {
                BeginSkill(StagSkill.HornCharge, target.Position, StagSkills.ChargeWarn);
                SetCd(StagSkill.HornCharge, StagSkills.ChargeCd);
                return;
            }

            // 3) 林间疾驰：目标跑远了就加速追
            if (CdReady(StagSkill.FleetFooted) && dist > StagSkills.EngageRange * 1.5f)
            {
                BeginSkill(StagSkill.FleetFooted, Position, 0);
                SetCd(StagSkill.FleetFooted, StagSkills.FleetCd);
                fleetUntil = Now + StagSkills.FleetDuration;
                return;
            }
        }

        /// <summary>技能真正生效。</summary>
        private void ApplySkillEffect(StagSkill skill, IntVec3 target)
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            switch (skill)
            {
                case StagSkill.HornCharge:
                {
                    List<IntVec3> cells = PreviewCellsFor(skill, target);
                    if (cells.Count == 0)
                    {
                        break;
                    }
                    // 伤害：只打敌对小人
                    GaiaSkills.DamagePawnsInCells(map, cells, DamageDefOf.Blunt,
                        StagSkills.ChargeDamage, this, StagSkills.ChargeArmorPen);
                    // 击退：把范围内敌对小人往外推
                    KnockbackInCells(map, cells);
                    // 冲锋后鹿自己前移到最后格
                    IntVec3 dest = cells[cells.Count - 1];
                    if (dest.InBounds(map) && dest.Walkable(map) && !dest.Fogged(map))
                    {
                        Position = dest;
                        Notify_Teleported();
                    }
                    break;
                }
                case StagSkill.DreadCall:
                {
                    List<IntVec3> cells = BossSkillGeometry.DiscCells(map, Position, StagSkills.DreadRadius);
                    ApplyDreadHediff(map, cells);
                    break;
                }
                case StagSkill.FleetFooted:
                    // 已在 TryPickSkill 里设置 fleetUntil
                    break;
            }
        }

        /// <summary>给范围内敌对小人挂减益 Hediff（砍命中/闪避/瞄准）。</summary>
        private void ApplyDreadHediff(Map map, List<IntVec3> cells)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(StagSkills.DreadHediffDef);
            if (def == null)
            {
                Log.ErrorOnce("[Botania] 找不到 HediffDef: " + StagSkills.DreadHediffDef, 7712001);
                return;
            }
            BossSkillGeometry.ApplyHediffInCells(map, Faction, cells, def,
                StagSkills.DreadHediffTicks, StagSkills.DreadHediffDef);
        }

        /// <summary>范围内敌对小人沿远离 Boss 的方向击退。</summary>
        private void KnockbackInCells(Map map, List<IntVec3> cells)
        {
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
                    GaiaSkills.Knockback(p, Position, StagSkills.ChargeKnockback);
                }
            }
        }

        // ================= 索敌与移动 =================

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
                if (!IsEnemy(th))
                {
                    continue;
                }
                if (th is Pawn p && p.Downed)
                {
                    continue;
                }
                float d = th.Position.DistanceTo(Position);
                if (d > StagSkills.MaxAggroRange)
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

        private bool IsEnemy(Thing th)
        {
            if (th.Faction == null)
            {
                return false;
            }
            return th.Faction.HostileTo(Faction);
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

        private bool CdReady(StagSkill skill)
        {
            int idx = (int)skill;
            if (skillCdUntil == null || idx < 0 || idx >= skillCdUntil.Count)
            {
                return true;
            }
            return Now >= skillCdUntil[idx];
        }

        private void SetCd(StagSkill skill, int ticks)
        {
            int idx = (int)skill;
            if (skillCdUntil == null || idx < 0 || idx >= skillCdUntil.Count)
            {
                return;
            }
            skillCdUntil[idx] = Now + ticks;
        }

        // ================= 预警格子（给 MapComponent 读） =================

        /// <summary>
        /// 输出当前技能的预警格子与颜色。
        /// 与 Pawn_GaiaBoss.TryGetTelegraph 同签名，供 MapComponent_BossTelegraph 统一调用。
        /// </summary>
        public bool TryGetTelegraph(out List<IntVec3> cells, out Color color)
        {
            cells = null;
            color = Color.white;
            if (currentSkill == StagSkill.None || skillCells == null || skillCells.Count == 0)
            {
                return false;
            }
            // 预警期间红色，生效后变暗
            color = Now < skillWarnUntil
                ? new Color(1f, 0.35f, 0.25f, 0.55f)
                : new Color(0.8f, 0.2f, 0.15f, 0.35f);
            cells = skillCells;
            return true;
        }

        // ================= 移速修正 =================

        /// <summary>
        /// 疾驰期间移速乘算 + 闪避加成。
        ///
        /// 为什么不用 GetStatValue：本引擎里 Pawn.GetStatValue 不是 virtual（CS0115 实测），
        /// 重写不了。改走 Hediff 的 statFactors —— 和 Botania_TerrasteelBlessing
        /// 用 statOffsets 加 MoveSpeed 是同一套机制。
        ///
        /// 疾驰结束时把 Hediff 摘掉，避免残留。
        /// </summary>
        private void SyncFleetHediff()
        {
            if (health == null)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(StagSkills.FleetHediffDef);
            if (def == null)
            {
                return;
            }
            Hediff existing = health.hediffSet.GetFirstHediffOfDef(def);
            bool want = IsFleetFooted;
            if (want && existing == null)
            {
                Hediff h = HediffMaker.MakeHediff(def, this);
                h.Severity = 1f;
                health.AddHediff(h);
            }
            else if (!want && existing != null)
            {
                health.RemoveHediff(existing);
            }
        }

        // ================= 存档 =================

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref currentSkill, "stagSkill", StagSkill.None);
            Scribe_Values.Look(ref skillWarnUntil, "stagWarnUntil", -1);
            Scribe_Values.Look(ref skillActUntil, "stagActUntil", -1);
            Scribe_Values.Look(ref skillApplied, "stagSkillApplied", false);
            Scribe_Values.Look(ref skillTarget, "stagSkillTarget", IntVec3.Invalid);
            Scribe_Values.Look(ref fleetUntil, "stagFleetUntil", -1);
            Scribe_Collections.Look(ref skillCells, "stagSkillCells", LookMode.Value);
            Scribe_Collections.Look(ref skillCdUntil, "stagCdUntil", LookMode.Value);
            Scribe_References.Look(ref currentTarget, "stagTarget");
            Scribe_Values.Look(ref nextTargetScanTick, "stagNextScan", -1);
        }
    }
}
