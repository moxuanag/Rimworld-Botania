using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// 盖亚·世界之魂（Boss）本体逻辑。
    ///
    /// 为什么用 Pawn 子类而不是 ThingComp：
    ///  · 小人的伤害管线走 Pawn.PreApplyDamage，ThingComp 的前置伤害钩子在 Pawn 上不保证被调用
    ///  · 小人的属性面板文案由 Pawn.GetInspectString 自己拼，不包含 CompInspectStringExtra
    ///
    /// 战斗循环（_dev/Botania-docs/盖亚Boss设计文档.md）：
    ///   带盾出场 → 破盾 → 瘫痪 20 秒（受伤 ×1.5）→ 瘫痪结束护盾瞬满
    ///   → 打到 66% / 33% → 锁血 5 秒（无敌 + 眩晕）→ 形态升级、护盾瞬满
    /// 技能（本文件）：
    ///   I  大地之怒 / 根须缠绕；II + 魔力射线 + 召唤盖亚之种；III + 世界之魂（一次性）
    /// </summary>
    [StaticConstructorOnStartup]
    public class Pawn_GaiaBoss : Pawn
    {
        private const string ShieldHediffDefName = "Botania_GaiaShield";

        private static readonly float[] PhaseShields = { 300f, 400f, 500f };
        private static readonly float[] PhaseThresholds = { 0.66f, 0.33f };

        /// <summary>
        /// 贴图的整体上移量（格）。必须与 Defs/ThingDefs_Races/Races_Botania_Gaia.xml
        /// 里 bodyGraphicData 的 drawOffset.z 保持一致。
        ///
        /// 为什么需要这个常量：
        ///   drawOffset 只影响 base.DrawAt（贴图本体），
        ///   而手臂/冲击环等表现层是用 Graphics.DrawMesh 按 drawLoc 单独画的，
        ///   不会自动跟着贴图移动。所以这里要手动加同一个偏移。
        /// 改贴图偏移时，这两个地方要一起改。
        /// </summary>
        public const float GraphicOffsetZ = 1.58f;

        // 原版护盾腰带用的那张气泡贴图
        private static readonly Material BubbleMat =
            MaterialPool.MatFrom("Other/ShieldBubble", ShaderDatabase.Transparent);

        // 表现升级用的两张自制贴图
        private static readonly Material ArmMat =
            MaterialPool.MatFrom("Things/Mote/Botania/GaiaArm", ShaderDatabase.Transparent);
        private static readonly Material ShockwaveMat =
            MaterialPool.MatFrom("Things/Mote/Botania/GaiaShockwave", ShaderDatabase.Transparent);

        private static readonly Material SilenceMat =
            MaterialPool.MatFrom("Things/Mote/Botania/GaiaShockwave", ShaderDatabase.Transparent,
                new Color(0.02f, 0.03f, 0.03f, 0.55f));

        // 世界之跃：落点处的 Boss 轮廓（半透明残影）
        private static readonly Material[] LeapGhostMats =
        {
            MaterialPool.MatFrom("Things/Pawn/Botania/GaiaWorldSoul_south", ShaderDatabase.Transparent,
                new Color(0.55f, 1f, 0.65f, 0.45f)),
            MaterialPool.MatFrom("Things/Pawn/Botania/GaiaWorldSoul_east", ShaderDatabase.Transparent,
                new Color(0.55f, 1f, 0.65f, 0.45f)),
            MaterialPool.MatFrom("Things/Pawn/Botania/GaiaWorldSoul_north", ShaderDatabase.Transparent,
                new Color(0.55f, 1f, 0.65f, 0.45f)),
        };

        private static readonly Color WarnColor = new Color(0.95f, 0.25f, 0.2f, 0.45f);
        private static readonly Color BeamColor = new Color(1f, 0.35f, 0.15f, 0.55f);
        private static readonly Color RootColor = new Color(0.45f, 0.9f, 0.4f, 0.5f);
        private static readonly Color SoulColor = new Color(0.95f, 0.1f, 0.1f, 0.5f);

        private float shield = 300f;
        private int phaseIndex;
        private int invulnerableUntil = -1;
        private int paralyzedUntil = -1;
        private bool dropsGiven;
        private bool initialized;
        private bool revertFactionNotified;

        // ---------------- 技能状态 ----------------
        private GaiaSkill currentSkill;
        private int skillStageStart;
        private int skillWarnUntil;
        private List<IntVec3> skillCells = new List<IntVec3>();

        /// <summary>缠绕：已经种下、等待长成荆棘的目标。</summary>
        private List<EntanglePending> entanglePending = new List<EntanglePending>();

        /// <summary>被沉默（兜底突进之后不能动也不能打）的结束 tick。</summary>
        private int silencedUntil = -1;

        /// <summary>本次世界之跃是不是「卡住兜底」形态。</summary>
        private bool leapIsFallback;

        private class EntanglePending
        {
            public Pawn pawn;
            public IntVec3 cell;
            public int growAt;
            public int rootTicks;
            public int damage;
        }
        private Color skillColor = WarnColor;
        private List<Pawn> entangleTargets = new List<Pawn>();
        private List<int> skillCooldownUntil = new List<int> { 0, 0, 0, 0, 0, 0, 0 };
        private List<int> skillLastCast = new List<int> { 0, 0, 0, 0, 0, 0, 0 };
        private GaiaSkill lastCastSkill;
        private int castsSinceRoot;

        private bool worldSoulActive;
        private float worldSoulRadius;
        private int worldSoulLastMsgTier = 20;
        private HashSet<Pawn> worldSoulHit = new HashSet<Pawn>();
        private bool worldSoulDone;
        private bool seedsPhase2Done;
        private bool seedsPhase3Done;

        private Thing currentTarget;
        private int nextTargetScanTick = -1;
        private int nextPathTick = -1;
        private int nextStuckCheckTick = -1;
        private IntVec3 lastCheckPos = IntVec3.Invalid;
        private bool pathingStuck;

        /// <summary>走近到这个距离后站定放技能（JobGiver 与技能门控共用）。</summary>
        public const float EngageRange = 4.5f;

        /// <summary>仇恨半径：太远的目标不追（否则会隔着半张地图追一只小动物）。</summary>
        private const float MaxAggroRange = 60f;

        /// <summary>当前 AI 目标（供 JobGiver_GaiaCombat 读取）。</summary>
        public Thing AITarget => currentTarget;

        /// <summary>是否正在施法/蓄力（此时 AI 应站定不动）。</summary>
        public bool IsBusyCasting => worldSoulActive || currentSkill != GaiaSkill.None;

        private List<IntVec3> previewCells = new List<IntVec3>();
        private Color previewColor = Color.yellow;

        private GaiaSkill orderedSkill;
        private IntVec3 orderedCell = IntVec3.Invalid;
        private int orderedExpireTick = -1;
        private int orderedProgressTick = -1;
        private float orderedLastDist = -1f;

        /// <summary>
        /// 玩家手动指定的「朝某点放技能」：Boss 会先走到该点附近，再施放，
        /// 而不是站在原地对着 10 格外空放。
        /// </summary>
        public void OrderSkillAt(GaiaSkill skill, IntVec3 cell)
        {
            orderedSkill = skill;
            orderedCell = cell;
            orderedExpireTick = Now + 1800;
            orderedProgressTick = Now;
            orderedLastDist = Position.DistanceTo(cell);
            if (currentSkill != GaiaSkill.None)
            {
                EndSkill(GaiaSkill.None, 0);
            }
        }

        /// <summary>手动施法时跟随鼠标的预览范围。</summary>
        public void SetPreview(GaiaSkill skill, IntVec3 target)
        {
            List<IntVec3> cells = PreviewCellsFor(skill, target);
            previewCells = cells ?? new List<IntVec3>();
            previewColor = new Color(1f, 0.85f, 0.2f, 0.45f);
        }

        public void ClearPreview()
        {
            previewCells = new List<IntVec3>();
        }

        private List<IntVec3> PreviewCellsFor(GaiaSkill skill, IntVec3 target)
        {
            Map map = Map;
            if (map == null || !target.IsValid || !target.InBounds(map))
            {
                return new List<IntVec3>();
            }
            switch (skill)
            {
                case GaiaSkill.EarthWrath:
                    return GaiaSkills.ConeCells(this, target, GaiaSkills.EarthWrathRadius, GaiaSkills.EarthWrathHalfAngle);
                case GaiaSkill.ManaBeam:
                    return GaiaSkills.BeamCells(this, target, GaiaSkills.ManaBeamRange);
                case GaiaSkill.Entangle:
                {
                    List<IntVec3> cells = new List<IntVec3>();
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        for (int dz = -3; dz <= 3; dz++)
                        {
                            IntVec3 c = new IntVec3(target.x + dx, 0, target.z + dz);
                            if (c.InBounds(map) && c.DistanceTo(target) <= 3.5f)
                            {
                                cells.Add(c);
                            }
                        }
                    }
                    return cells;
                }
                default:
                    return new List<IntVec3>();
            }
        }

        /// <summary>JobGiver 用：是否有待执行的移动指令（走到指令点）。</summary>
        public bool TryGetOrderedMoveCell(out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (orderedSkill == GaiaSkill.None || !orderedCell.IsValid)
            {
                return false;
            }
            if (Now > orderedExpireTick)
            {
                orderedSkill = GaiaSkill.None;
                orderedCell = IntVec3.Invalid;
                return false;
            }
            cell = orderedCell;
            return true;
        }

        /// <summary>是否卡住（JobGiver 与技能门控共用）。</summary>
        public bool PathingStuck => pathingStuck;

        /// <summary>目标不可达时由 JobGiver 通知，让技能可以按射程远程出手。</summary>
        public void NotifyPathBlocked()
        {
            pathingStuck = true;
        }

        private int Now => Find.TickManager.TicksGame;

        public float Shield => shield;

        public float ShieldMax
        {
            get
            {
                int idx = phaseIndex < 0 ? 0 : (phaseIndex >= PhaseShields.Length ? PhaseShields.Length - 1 : phaseIndex);
                return PhaseShields[idx];
            }
        }

        public int PhaseNumber => phaseIndex + 1;

        public bool IsParalyzed => paralyzedUntil > Now;

        public bool IsInvulnerable => invulnerableUntil > Now;

        public bool IsCastingWorldSoul => worldSoulActive;

        public GaiaSkill CurrentSkill => worldSoulActive ? GaiaSkill.WorldSoul : currentSkill;

        // ---------------- 生命周期 ----------------

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!initialized)
            {
                initialized = true;
                shield = ShieldMax;
                SyncShieldHediff();
                EnsureUnstoppable();
            }
        }

        protected override void Tick()
        {
            base.Tick();

            if (Dead)
            {
                return;
            }

            // 盖亚不能被收服：一旦阵营不是盖亚，立刻改回去
            Faction gaiaFaction = GaiaFaction.Get();
            if (gaiaFaction != null && Faction != gaiaFaction)
            {
                SetFaction(gaiaFaction);
                if (!revertFactionNotified)
                {
                    revertFactionNotified = true;
                    Messages.Message("Botania.GaiaBossCannotRecruit".Translate(),
                        new LookTargets(this), MessageTypeDefOf.NeutralEvent, false);
                }
            }
            // 兜底：万一进入倒地状态，先把「盖亚之躯」补回来，再让引擎重新判定
            if (Downed)
            {
                EnsureUnstoppable();
                if (health != null && !health.ShouldBeDowned())
                {
                    health.Notify_HediffChanged(null);
                    BotaniaDebug.Log("[Botania] Boss 倒地状态已解除（重新判定为可站立）");
                }
            }

            // 定期复查：盖亚与玩家的关系必须一直是敌对
            if (Now % 250 == 0)
            {
                GaiaFaction.EnsureHostile(gaiaFaction);
            }

            // 瘫痪结束：护盾瞬满
            if (paralyzedUntil > 0 && Now >= paralyzedUntil)
            {
                paralyzedUntil = -1;
                shield = ShieldMax;
                SyncShieldHediff();
                Messages.Message("Botania.GaiaBossShieldBack".Translate(),
                    new LookTargets(this), MessageTypeDefOf.ThreatBig, false);
            }

            if (invulnerableUntil > 0 && Now >= invulnerableUntil)
            {
                invulnerableUntil = -1;
            }

            // 每 30 tick 同步一次护盾 Hediff：防止出生瞬间 health 尚未就绪导致没挂上
            if (Now % 30 == 0)
            {
                SyncShieldHediff();
            }

            TickCombat();
            TickStuckBreach();
            TickStuckTeleport();
            TickSkills();
            TickSwingMote();

            if (Prefs.DevMode && Now % 300 == 0)
            {
                string targetName = currentTarget == null ? "无" : currentTarget.LabelShort;
                float d = currentTarget == null ? -1f : currentTarget.Position.DistanceTo(Position);
                string jobName = jobs?.curJob?.def?.defName ?? "无";
                BotaniaDebug.Log($"[Botania][诊断] 阶段={PhaseNumber} 阵营={Faction?.Name ?? "无"} 目标={targetName} 距离={d:F1} " +
                            $"CanAct={CanAct} 无敌={IsInvulnerable} 瘫痪={IsParalyzed} 技能={currentSkill} 世界之魂={worldSoulActive} " +
                            $"卡住={pathingStuck} 任务={jobName} 走动={pather?.Moving} 盾={shield:F0}");
            }

            if (!worldSoulActive)
            {
                TryAdvancePhase();
            }
        }

        // ---------------- 伤害 ----------------

        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PreApplyDamage(ref dinfo, out absorbed);
            if (absorbed || Dead)
            {
                return;
            }

            // 世界之魂蓄力：完全无敌（连护盾都不掉）
            if (worldSoulActive)
            {
                absorbed = true;
                return;
            }

            // 锁血：完全免疫
            if (IsInvulnerable)
            {
                absorbed = true;
                return;
            }

            // 伤害永远落在躯干内部：不让四肢/头部被打断，避免能力归零被判定倒地
            dinfo.SetBodyRegion(BodyPartHeight.Middle, BodyPartDepth.Inside);

            float amount = dinfo.Amount;

            // 瘫痪：受伤 ×1.5
            if (IsParalyzed)
            {
                amount *= 1.5f;
            }

            // 有盾：80% 减伤，并从护盾里扣
            if (shield > 0f)
            {
                float reduced = amount * 0.2f;
                shield -= reduced;
                if (shield <= 0f)
                {
                    shield = 0f;
                    StartParalysis();
                }
                amount = reduced;
            }

            dinfo.SetAmount(amount);
            SyncShieldHediff();
        }

        private static readonly System.Reflection.FieldInfo StunTicksField =
            typeof(StunHandler).GetField("stunTicksLeft",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>
        /// 清除当前眩晕。StunHandler 没有公开的「解除眩晕」方法，
        /// 所以直接把它内部的剩余眩晕 tick 置 0。
        /// </summary>
        private void ClearStun()
        {
            if (stances == null || stances.stunner == null)
            {
                return;
            }
            if (StunTicksField != null)
            {
                try
                {
                    StunTicksField.SetValue(stances.stunner, 0);
                    return;
                }
                catch (System.Exception)
                {
                    // 落到下面的兜底
                }
            }
            stances.stunner.StunFor(0, this, false, false, false);
        }

        private void StartParalysis()
        {
            paralyzedUntil = Now + 1200;
            if (stances != null && stances.stunner != null)
            {
                stances.stunner.StunFor(1200, this, false, true, true);
            }
            SyncShieldHediff();
            Messages.Message(
                "Botania.GaiaBossShieldBroken.Text".Translate(),
                new LookTargets(this),
                MessageTypeDefOf.NeutralEvent);
        }

        // ---------------- 阶段 ----------------

        private void TryAdvancePhase()
        {
            if (IsInvulnerable)
            {
                return;
            }
            if (phaseIndex >= PhaseThresholds.Length)
            {
                return;
            }
            float pct = health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            if (pct > PhaseThresholds[phaseIndex])
            {
                return;
            }

            phaseIndex++;
            invulnerableUntil = Now + 300;
            phaseIntroUntil = Now + 90;
            SpawnTransitionBurst();
            // 进入下一阶段：先清掉当前所有眩晕/瘫痪状态，再给 5 秒锁血眩晕
            ClearStun();
            paralyzedUntil = -1;
            shield = ShieldMax;
            SyncShieldHediff();

            if (stances != null && stances.stunner != null)
            {
                stances.stunner.StunFor(300, this, false, true, true);
            }

            Messages.Message(
                "Botania.GaiaBossPhase.Text".Translate(PhaseNumber),
                new LookTargets(this),
                MessageTypeDefOf.NeutralEvent);

            // 进入阶段 II / III 的一次性技能
            if (phaseIndex == 1 && !seedsPhase2Done)
            {
                seedsPhase2Done = true;
                CastSummonSeeds();
            }
            if (phaseIndex == 2 && !seedsPhase3Done)
            {
                seedsPhase3Done = true;
                CastSummonSeeds();
            }
            if (phaseIndex >= 2 && !worldSoulDone)
            {
                worldSoulDone = true;
                StartWorldSoul();
            }
        }

        // ---------------- 技能调度 ----------------

        private int nextGlobalCastTick = -1;

        /// <summary>兜底突进后 5 秒沉默：不能移动、不能攻击。</summary>
        public bool IsSilenced => Now < silencedUntil;

        private bool CanAct => !Dead && !IsInvulnerable && !IsParalyzed && !worldSoulActive && Now >= silencedUntil;

        private void TickSkills()
        {
            TickEntanglePending();
            if (worldSoulActive)
            {
                AdvanceWorldSoul();
                return;
            }
            if (currentSkill != GaiaSkill.None)
            {
                AdvanceSkill();
                return;
            }
            TryPickSkill();
        }

        /// <summary>
        /// 走位：目标距离 &gt; EngageRange 就往它附近走（每 30 tick 重下任务），
        /// 到了就站定准备放技能。施法期间不动。
        /// </summary>
        private void TickCombat()
        {
            if (Dead || Map == null)
            {
                return;
            }

            if (Now >= nextTargetScanTick)
            {
                nextTargetScanTick = Now + 30;
                currentTarget = FindNearestAttackTarget();
            }
            CheckStuck();

            // 玩家手动指定的技能：必须先走到目标点附近再放，避免空放
            if (orderedSkill != GaiaSkill.None)
            {
                if (Now > orderedExpireTick)
                {
                    orderedSkill = GaiaSkill.None;
                    orderedCell = IntVec3.Invalid;
                    return;
                }
                if (!CanAct || currentSkill != GaiaSkill.None || worldSoulActive)
                {
                    return;
                }
                float orderDist = orderedCell.DistanceTo(Position);
                // 卡死保护：每 120 tick 看有没有靠近，没有就取消指令（避免 Boss 原地呆住）
                if (Now - orderedProgressTick > 120)
                {
                    if (orderedLastDist - orderDist < 0.5f)
                    {
                        BotaniaDebug.Log("[Botania] 技能指令无法接近落点，已取消");
                        orderedSkill = GaiaSkill.None;
                        orderedCell = IntVec3.Invalid;
                        Messages.Message("Botania.GaiaSkillFail.Generic".Translate(),
                            new LookTargets(Position, Map), MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    orderedProgressTick = Now;
                    orderedLastDist = orderDist;
                }

                if (orderDist <= EngageRange)
                {
                    GaiaSkill skillToCast = orderedSkill;
                    IntVec3 cellToCast = orderedCell;
                    orderedSkill = GaiaSkill.None;
                    orderedCell = IntVec3.Invalid;
                    bool ok = DebugForceSkillAt(skillToCast, cellToCast);
                    if (!ok)
                    {
                        string why = skillToCast == GaiaSkill.Entangle
                            ? "Botania.GaiaSkillFail.NoPawnNearPoint".Translate()
                            : "Botania.GaiaSkillFail.Generic".Translate();
                        Messages.Message(why, new LookTargets(cellToCast, Map),
                            MessageTypeDefOf.RejectInput, false);
                    }
                }
                return;
            }

            if (currentSkill != GaiaSkill.None || worldSoulActive || !CanAct || IsSilenced)
            {
                return;
            }
            if (currentTarget == null || currentTarget.Destroyed || !currentTarget.Spawned)
            {
                return;
            }

            float dist = currentTarget.Position.DistanceTo(Position);
            if (dist <= EngageRange)
            {
                pather?.StopDead();
                return;
            }

            // 正常情况由 JobGiver 下发 Goto；但如果卡住且 pather 没在动，
            // 这里直接兜底控制寻路，避免「任务=Goto 但走动=False」的死局
            if (pathingStuck && pather != null && !pather.Moving && Now >= nextPathTick)
            {
                nextPathTick = Now + 60;
                DiagnoseAndRepath(currentTarget, dist);
            }

            if (pathingStuck && Now % 120 == 0)
            {
                bool reach = CanReachTarget(currentTarget);
                BotaniaDebug.Log($"[Botania][移动] 目标={currentTarget.LabelShort} 距离={dist:F1} " +
                            $"可达={reach} 任务={jobs?.curJob?.def?.defName ?? "无"} 走动={pather?.Moving}" +
                            $" 自身格={Position} 自身格可走={Position.Walkable(Map)}");
            }

            nextPathTick = Now + 30;
        }

        /// <summary>
        /// 卡住时：先确认「自己站的格子能不能走」，再找一个真的可达的落点起路。
        ///
        /// 之前的实现直接 pather.StartPath 但不看返回值，也没有检查自身格，
        /// 所以「站在不可走格子上」或「落点不可达」时会一直失败且没有日志，
        /// 表现为「任务=Goto 但走动=False」永远不变。
        /// </summary>
        private void DiagnoseAndRepath(Thing target, float dist)
        {
            Map map = Map;
            if (map == null || target == null)
            {
                return;
            }

            bool selfWalkable = Position.Walkable(map);
            if (!selfWalkable)
            {
                // 站在墙里/建筑上时，任何寻路都会失败，先挪出来
                if (CellFinder.TryFindRandomCellNear(Position, map, 3,
                        c => c.Walkable(map) && !c.Fogged(map), out IntVec3 freeCell))
                {
                    BotaniaDebug.Log("[Botania][卡住] 自身格不可走 " + Position + " -> 挪到 " + freeCell);
                    Position = freeCell;
                    pather?.StopDead();
                    selfWalkable = true;
                }
            }

            // 由近到远找「离目标最近且真的可达」的落脚点
            IntVec3 best = IntVec3.Invalid;
            TraverseParms parms = TraverseParms.For(this, Danger.Deadly, TraverseMode.PassDoors, false);
            for (int r = 1; r <= 12 && !best.IsValid; r++)
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(target.Position, r, true))
                {
                    if (!c.InBounds(map) || c == target.Position || !c.Walkable(map) || c.Fogged(map))
                    {
                        continue;
                    }
                    try
                    {
                        if (map.reachability.CanReach(Position, new LocalTargetInfo(c),
                                PathEndMode.OnCell, parms))
                        {
                            best = c;
                            break;
                        }
                    }
                    catch (System.Exception)
                    {
                        // 忽略单个格子的异常
                    }
                }
            }

            bool started = false;
            if (best.IsValid)
            {
                pather.StartPath(best, PathEndMode.OnCell);
                started = pather.Moving;   // StartPath 返回 void，用 Moving 判断是否真的出发了
            }

            BotaniaDebug.Log($"[Botania][卡住明细] 距离={dist:F1} 自身格可走={selfWalkable} " +
                        $"选中落点={best} 落点可走={(best.IsValid && best.Walkable(map))} " +
                        $"起路成功={started} 走动={pather.Moving} " +
                        $"任务={jobs?.curJob?.def?.defName ?? "无"} 连续卡住={stuckScanCount}");

            if (started)
            {
                pathingStuck = false;
                stuckScanCount = 0;
            }
        }

        /// <summary>
        /// 选目标，规则参考原版突袭者：
        ///   1) 「野外」可达的小人（不穿墙、不穿关着的门就能走到）
        ///   2) 「野外」可达的炮塔/建筑
        ///   3) 都不可达 -> 记下要破的墙/门（breachWall），走「破门」分支
        /// 破开门之后下一次刷新会自动把房间里的目标算成「可达」，从而进房间。
        /// </summary>
        private Thing FindNearestAttackTarget()
        {
            Map map = Map;
            if (map == null)
            {
                breachWall = null;
                return null;
            }

            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
            // 小人与炮塔/建筑同一优先级：谁「野外可达」且更近就打谁
            Thing bestWild = null;
            float bestWildDist = float.MaxValue;
            Thing bestUnreachable = null;
            float bestUnreachableDist = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                Thing th = candidates[i];
                if (th == null || th == this || th.Destroyed || !th.Spawned)
                {
                    continue;
                }
                if (!IsEnemyOfBoss(th))
                {
                    continue;
                }
                if (th is Pawn pawnTarget && pawnTarget.Downed)
                {
                    continue;
                }
                float d = th.Position.DistanceTo(Position);
                if (d > MaxAggroRange)
                {
                    continue;
                }

                if (CanReachWild(th))
                {
                    if (d < bestWildDist)
                    {
                        bestWildDist = d;
                        bestWild = th;
                    }
                }
                else if (d < bestUnreachableDist)
                {
                    bestUnreachableDist = d;
                    bestUnreachable = th;
                }
            }

            Thing chosen = bestWild ?? bestUnreachable;
            if (chosen == null)
            {
                breachWall = null;
                return null;
            }

            // 有野外可达的目标就正常打；只有全都被墙挡住时才破墙
            bool needBreach = bestWild == null;
            if (needBreach)
            {
                if (breachWall == null || breachWall.Destroyed || !breachWall.Spawned)
                {
                    breachWall = FindBreachWall(chosen);
                }
            }
            else
            {
                breachWall = null;
            }
            return chosen;
        }

        /// <summary>「野外」可达：不穿墙、不穿关着的门（原版 NoPassClosedDoors）。</summary>
        private bool CanReachWild(Thing th)
        {
            if (th == null || Map == null)
            {
                return false;
            }
            try
            {
                TraverseParms parms = TraverseParms.For(this, Danger.Deadly,
                    TraverseMode.NoPassClosedDoors, false);
                return Map.reachability.CanReach(Position, new LocalTargetInfo(th),
                    PathEndMode.Touch, parms);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 找要破的墙/门：要求「自己这一侧有野外可达的相邻格」，
        /// 并且尽量靠近目标（= 朝目标方向前进）。
        /// </summary>
        private Building FindBreachWall(Thing target)
        {
            Map map = Map;
            if (map == null || target == null)
            {
                return null;
            }
            Building best = null;
            float bestScore = float.MaxValue;
            int radius = 24;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    IntVec3 c = new IntVec3(Position.x + dx, 0, Position.z + dz);
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    Building b = map.edificeGrid[c];
                    if (b == null || b.Destroyed || !b.Spawned || b.def?.building == null)
                    {
                        continue;
                    }
                    BuildingProperties bp = b.def.building;
                    if (!bp.isWall && !(b is Building_Door))
                    {
                        continue;
                    }
                    if (b.Faction == null || Faction == null || !b.HostileTo(Faction))
                    {
                        continue;
                    }
                    if (!HasWildReachableNeighbour(b))
                    {
                        continue;
                    }
                    // 评分：优先「离自己近 + 离目标近」的墙
                    float score = b.Position.DistanceTo(Position) * 0.6f
                                  + b.Position.DistanceTo(target.Position) * 0.4f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = b;
                    }
                }
            }
            if (best != null && best != breachWall)
            {
                BotaniaDebug.Log("[Botania] 需要破墙：" + best.LabelShort + "（位置 " + best.Position + "）");
            }
            return best;
        }

        private bool HasWildReachableNeighbour(Building b)
        {
            Map map = Map;
            for (int i = 0; i < 8; i++)
            {
                IntVec3 c = b.Position + GenAdj.AdjacentCells[i];
                if (!c.InBounds(map) || !c.Walkable(map))
                {
                    continue;
                }
                if (CanReachWildCell(c))
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanReachWildCell(IntVec3 cell)
        {
            Map map = Map;
            if (map == null)
            {
                return false;
            }
            try
            {
                TraverseParms parms = TraverseParms.For(this, Danger.Deadly,
                    TraverseMode.NoPassClosedDoors, false);
                return map.reachability.CanReach(Position, new LocalTargetInfo(cell),
                    PathEndMode.OnCell, parms);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>当前要破的墙（JobGiver / 破拆逻辑共用）。</summary>
        public Building BreachWall => breachWall;

        /// <summary>找破墙目标旁边「自己走得到」的格子，用于站位。</summary>
        public bool TryGetBreachStandCell(out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (breachWall == null || breachWall.Destroyed || !breachWall.Spawned)
            {
                return false;
            }
            for (int i = 0; i < 8; i++)
            {
                IntVec3 c = breachWall.Position + GenAdj.AdjacentCells[i];
                if (!c.InBounds(Map) || !c.Walkable(Map))
                {
                    continue;
                }
                if (CanReachWildCell(c))
                {
                    cell = c;
                    return true;
                }
            }
            return false;
        }

        /// <summary>目标是否走得到（炮塔被墙围死时走不到）。</summary>
        private bool CanReachTarget(Thing th)
        {
            if (th == null || !th.Spawned || Map == null)
            {
                return false;
            }
            try
            {
                return this.CanReach(new LocalTargetInfo(th), PathEndMode.Touch, Danger.Deadly, true, true);
            }
            catch (System.Exception)
            {
                return true;
            }
        }

        /// <summary>是否与 Boss 敌对（阵营为空时按「玩家阵营的敌人」兜底）。</summary>
        private bool IsEnemyOfBoss(Thing th)
        {
            if (th == null || th.Faction == null)
            {
                return false;
            }
            if (Faction != null)
            {
                return th.HostileTo(Faction);
            }
            if (Faction.OfPlayer == null)
            {
                return false;
            }
            return th.HostileTo(Faction.OfPlayer);
        }

        private int nextBreachTick = -1;
        private Thing breachTarget;
        private int stuckScanCount;
        private int nextTeleportTick = -1;
        private Building breachWall;

        // ---- 表现层（只影响绘制，不参与战斗判定）----
        /// <summary>上一次大地之怒命中的 tick（用于挥击跟随动作）。</summary>
        private int lastEarthWrathImpactTick = -9999;
        /// <summary>大地之怒的朝向（单位向量，绘制手臂用）。</summary>
        private float earthWrathDirX;
        private float earthWrathDirZ = 1f;
        /// <summary>阶段切换演出的结束 tick。</summary>
        private int phaseIntroUntil = -1;
        /// <summary>世界之跃的落点（无效表示没有待执行的跃迁）。</summary>
        private IntVec3 leapLanding = IntVec3.Invalid;

        /// <summary>
        /// 卡住时直接破坏挡路的敌对墙/门。
        /// 不走 AI 任务（JobDefOf.AttackMelee 在这套引擎里对建筑经常不执行），
        /// 改为自己每 60 tick 扣一次耐久，稳定可靠。
        /// </summary>
        /// <summary>
        /// 引擎层寻路死锁的最终兜底：连续卡住 3 次检测（约 6 秒）、
        /// 任务给了 Goto 但 pather 不走 -> 直接突进到目标附近。
        ///
        /// 这是保底手段，正常情况不应该触发；一旦触发会在日志里明确记录。
        /// </summary>
        private void TickStuckTeleport()
        {
            if (currentTarget == null || Map == null || !pathingStuck)
            {
                return;
            }
            if (worldSoulActive || IsInvulnerable || IsParalyzed || Dead)
            {
                return;
            }
            if (currentTarget.Position.DistanceTo(Position) <= EngageRange)
            {
                return;
            }
            if (breachWall != null && breachWall.Spawned && !breachWall.Destroyed)
            {
                return;   // 有墙可破时先破墙
            }
            if (stuckScanCount < 8 || Now < nextTeleportTick)
            {
                return;
            }
            if (currentSkill != GaiaSkill.None)
            {
                return;
            }

            nextTeleportTick = Now + 900;
            stuckScanCount = 0;
            StartLeap(targetBehindCurrentTarget(), true);   // 兜底：跳到敌人身后 + 5 秒沉默
        }

        private void TickStuckBreach()
        {
            if (!pathingStuck || currentTarget == null || Map == null)
            {
                return;
            }
            if (currentTarget.Position.DistanceTo(Position) <= EngageRange)
            {
                return;
            }
            if (Now < nextBreachTick)
            {
                return;
            }
            nextBreachTick = Now + 60;

            if (currentSkill != GaiaSkill.None)
            {
                return;
            }

            // 破墙目标由目标选择阶段确定（野外可达的小人/建筑都没有时才会设置）
            Thing blocker = breachWall;
            if (blocker == null || blocker.Destroyed || !blocker.Spawned)
            {
                if (blocker != null)
                {
                    BotaniaDebug.Log("[Botania] 挡路建筑已破开，重新判定目标");
                    breachWall = null;
                }
                return;
            }
            if (blocker.Position.DistanceTo(Position) > GaiaSkills.EarthWrathRadius + 1f)
            {
                return;   // 还没走到能砸到的距离
            }

            // 不直接扣耐久：改为朝挡路建筑施放「大地之怒」，
            // 让破拆看起来像技能行为，而不是无声掉血。
            breachTarget = blocker;
            StartEarthWrath(blocker.Position);
            nextBreachTick = Now + GaiaSkills.EarthWrathWarn + 120;
            BotaniaDebug.Log("[Botania] 卡住：对挡路建筑施放大地之怒 " + blocker.LabelShort);
        }

        /// <summary>
        /// 找「朝目标方向」的敌对墙/门（用于破拆）。
        /// 只在 6 格内找不够：门可能在 7~12 格处，于是永远找不到 -> 卡死。
        /// </summary>
        private Thing FindBlockingStructureNearby(int radius)
        {
            Map map = Map;
            if (map == null)
            {
                return null;
            }
            Thing best = null;
            float bestDist = float.MaxValue;
            IntVec3 origin = Position;
            IntVec3 toward = currentTarget != null ? (currentTarget.Position - origin) : IntVec3.North;
            float towardLen = toward.LengthHorizontal;
            float towardX = towardLen > 0.01f ? toward.x / towardLen : 0f;
            float towardZ = towardLen > 0.01f ? toward.z / towardLen : 1f;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    IntVec3 c = new IntVec3(Position.x + dx, 0, Position.z + dz);
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    Building b = map.edificeGrid[c];
                    if (b == null || b.Destroyed || !b.Spawned || b.def?.building == null)
                    {
                        continue;
                    }
                    BuildingProperties bp = b.def.building;
                    if (!bp.isWall && !(b is Building_Door))
                    {
                        continue;
                    }
                    if (b.Faction == null || Faction == null || !b.HostileTo(Faction))
                    {
                        continue;
                    }
                    // 只拆「朝向目标方向」的阻挡物（dot > 0.2），免得对着侧面的墙乱砸
                    float vx = b.Position.x - origin.x;
                    float vz = b.Position.z - origin.z;
                    float len = Mathf.Sqrt(vx * vx + vz * vz);
                    if (len > 0.01f)
                    {
                        float dot = (vx * towardX + vz * towardZ) / len;
                        if (dot < 0.2f)
                        {
                            continue;
                        }
                    }
                    float d = b.Position.DistanceTo(Position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = b;
                    }
                }
            }
            return best;
        }

        /// <summary>卡住检测：连续 120 tick 原地不动但想追人时，允许在技能射程内远程出手。</summary>
        private void CheckStuck()
        {
            if (Now < nextStuckCheckTick)
            {
                return;
            }
            nextStuckCheckTick = Now + 120;

            // 施法期间本来就不动，不能算「卡住」——否则根须缠绕一放完就把自己标成卡住
            if (currentSkill != GaiaSkill.None || worldSoulActive || IsParalyzed || IsInvulnerable)
            {
                lastCheckPos = Position;
                return;
            }

            bool moved = lastCheckPos.IsValid && !Position.InHorDistOf(lastCheckPos, 0.6f);
            if (moved)
            {
                pathingStuck = false;
                stuckScanCount = 0;
            }
            else
            {
                pathingStuck = currentTarget != null
                               && currentTarget.Position.DistanceTo(Position) > EngageRange;
                if (pathingStuck)
                {
                    stuckScanCount++;
                }
            }
            lastCheckPos = Position;
        }

        /// <summary>
        /// 按阶段决定技能池：
        ///   一阶段：缠绕1 + 大地之怒
        ///   二阶段：缠绕2 + 魔力射线
        ///   三阶段：缠绕3 + 大地之怒（世界之魂在切换时单独触发一次）
        /// 另外「世界之跃」作为独立技能，冷却好了且目标够远时有概率使用。
        /// </summary>
        private void TryPickSkill()
        {
            if (!CanAct || orderedSkill != GaiaSkill.None)
            {
                return;
            }
            if (currentTarget == null || currentTarget.Destroyed || !currentTarget.Spawned)
            {
                return;
            }
            float distToTarget = currentTarget.Position.DistanceTo(Position);
            bool near = distToTarget <= EngageRange;
            if (Now < nextGlobalCastTick)
            {
                return;
            }

            int level = Math.Min(2, Math.Max(0, phaseIndex));   // 缠绕等级 0/1/2
            // 缠绕按自身半径判定（7/10/13 格），不需要先贴脸
            bool rootReady = CanCastEntangle(level, distToTarget);
            bool earthReady = near && TryFindConeTarget(out _);
            bool beamReady = phaseIndex == 1 && TryFindBeamTarget(out _);
            bool leapReady = CanCastLeapSkill(distToTarget);

            // 远程可用技能（缠绕 / 突进）在射程内即可出手；
            // 近战技能（大地之怒 / 射线）仍要求先走到 4.5 格附近
            bool hasRangedOption = rootReady || leapReady;
            if (!pathingStuck && !near && !hasRangedOption && distToTarget > EngageRange + 1.5f)
            {
                return;   // 只有近战技能可用时，先走位
            }

            // 权重随阶段变化：二阶段射线权重减半（用户要求）
            List<GaiaSkill> pool = new List<GaiaSkill>();
            List<float> weights = new List<float>();
            if (rootReady) { pool.Add(GaiaSkill.Entangle); weights.Add(55f); }
            // 大地之怒：一阶段 / 二阶段 / 三阶段都可用
            if (earthReady) { pool.Add(GaiaSkill.EarthWrath); weights.Add(100f); }
            // 魔力射线：仅二阶段
            if (phaseIndex == 1 && beamReady) { pool.Add(GaiaSkill.ManaBeam); weights.Add(15f); }
            if (leapReady) { pool.Add(GaiaSkill.Leap); weights.Add(25f); }

            if (pool.Count == 0)
            {
                return;
            }

            float sum = weights.Sum();
            float roll = Rand.Range(0f, sum);
            float acc = 0f;
            GaiaSkill chosen = pool[pool.Count - 1];
            for (int i = 0; i < pool.Count; i++)
            {
                acc += weights[i];
                if (roll <= acc)
                {
                    chosen = pool[i];
                    break;
                }
            }

            switch (chosen)
            {
                case GaiaSkill.ManaBeam:
                    if (TryFindBeamTarget(out IntVec3 beamTarget)) StartManaBeam(beamTarget);
                    break;
                case GaiaSkill.Entangle:
                    if (TryFindEntangleTargets(out List<Pawn> targets)) StartEntangle(targets);
                    break;
                case GaiaSkill.EarthWrath:
                    if (TryFindConeTarget(out IntVec3 dir)) StartEarthWrath(dir);
                    break;
                case GaiaSkill.Leap:
                    StartLeap(targetBehindCurrentTarget(), false);
                    break;
            }
        }

        private void FreezePosition()
        {
            pather?.StopDead();
        }

        private List<Pawn> PlayerPawnsInRange(float range, out Pawn nearest, out Pawn farthest)
        {
            nearest = null;
            farthest = null;
            List<Pawn> result = new List<Pawn>();
            float nearestDist = float.MaxValue;
            float farthestDist = -1f;
            Map map = Map;
            if (map == null)
            {
                return result;
            }
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p == null || p == this || p.Dead || p.Downed || !p.Spawned)
                {
                    continue;
                }
                // 只打敌对目标（收服/同阵营一律排除）
                if (p.Faction == null || !p.HostileTo(this))
                {
                    continue;
                }
                float d = p.Position.DistanceTo(Position);
                if (d > range)
                {
                    continue;
                }
                if (!GenSight.LineOfSight(Position, p.Position, map))
                {
                    continue;
                }
                result.Add(p);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    nearest = p;
                }
                if (d > farthestDist)
                {
                    farthestDist = d;
                    farthest = p;
                }
            }
            return result;
        }

        /// <summary>
        /// 大地之怒的出手条件：目标方向上算出来的扇形里**真的要有一个敌对目标**，
        /// 否则就是对着空气放技能。
        /// </summary>
        private bool TryFindConeTarget(out IntVec3 dir)
        {
            dir = IntVec3.Invalid;
            Map map = Map;
            if (currentTarget == null || map == null)
            {
                return false;
            }
            dir = currentTarget.Position;
            // 几何判定（距离 + 角度 + 视线）：对角方向的目标也算在扇形内，
            // 不会再因为格子取整误差被排除。
            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
            for (int i = 0; i < candidates.Count; i++)
            {
                Thing th = candidates[i];
                if (th == null || th == this || th.Destroyed || !th.Spawned)
                {
                    continue;
                }
                if (!IsEnemyOfBoss(th))
                {
                    continue;
                }
                if (GaiaSkills.IsInCone(this, dir, th.Position,
                        GaiaSkills.EarthWrathRadius, GaiaSkills.EarthWrathHalfAngle))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>按当前阶段等级（1~3）找最近的若干敌对生物。</summary>
        private bool TryFindEntangleTargets(out List<Pawn> targets)
        {
            targets = new List<Pawn>();
            int level = Math.Max(0, Math.Min(2, phaseIndex));
            float radius = GaiaSkills.EntangleRadius[level];
            int want = GaiaSkills.EntangleTargets[level];
            List<Pawn> pawns = HostilePawnsInRange(radius);
            if (pawns.Count == 0)
            {
                return false;
            }
            pawns.Sort((a, b) => a.Position.DistanceToSquared(Position)
                .CompareTo(b.Position.DistanceToSquared(Position)));
            for (int i = 0; i < pawns.Count && i < want; i++)
            {
                targets.Add(pawns[i]);
            }
            return targets.Count > 0;
        }

        /// <summary>能否放缠绕（等级对应冷却与半径）。</summary>
        private bool CanCastEntangle(int level, float distToTarget)
        {
            if (Now < skillCooldownUntil[(int)GaiaSkill.Entangle])
            {
                return false;
            }
            // 只要半径内存在敌对生物即可（不要求一定在身边）
            return HostilePawnsInRange(GaiaSkills.EntangleRadius[level]).Count > 0;
        }

        /// <summary>世界之跃（技能形态）是否可用。</summary>
        private bool CanCastLeapSkill(float distToTarget)
        {
            if (Now < skillCooldownUntil[(int)GaiaSkill.Leap])
            {
                return false;
            }
            if (distToTarget < 6f || distToTarget > GaiaSkills.LeapSkillRange)
            {
                return false;
            }
            return currentTarget != null && currentTarget.Spawned;
        }

        /// <summary>目标身后一格（从 Boss 指向目标的方向再往外一格）。</summary>
        private IntVec3 targetBehindCurrentTarget()
        {
            if (currentTarget == null || Map == null)
            {
                return IntVec3.Invalid;
            }
            IntVec3 origin = Position;
            IntVec3 t = currentTarget.Position;
            IntVec3 dir = t - origin;
            IntVec3 behind = t + new IntVec3(Math.Sign(dir.x), 0, Math.Sign(dir.z));
            if (!behind.InBounds(Map) || !behind.Walkable(Map))
            {
                behind = t;
            }
            return behind;
        }

        /// <summary>范围内的敌对 Pawn（根须缠绕这类只对生物有效的技能用）。</summary>
        /// <summary>
        /// 范围内的敌对 Pawn（根须缠绕这类只对生物有效的技能用）。
        /// 注意：不能用 Map.attackTargetsCache —— 本引擎里它经常是空的，
        /// 之前根须缠绕一直放不出来就是这个原因。
        /// </summary>
        private List<Pawn> HostilePawnsInRange(float range)
        {
            List<Pawn> result = new List<Pawn>();
            Map map = Map;
            if (map == null)
            {
                return result;
            }
            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn p = candidates[i] as Pawn;
                if (p == null || p == this || p.Dead || !p.Spawned)
                {
                    continue;
                }
                if (!IsEnemyOfBoss(p))
                {
                    continue;
                }
                if (p.Position.DistanceTo(Position) > range)
                {
                    continue;
                }
                if (!GenSight.LineOfSight(Position, p.Position, map))
                {
                    continue;
                }
                result.Add(p);
            }
            return result;
        }

        private bool TryFindBeamTarget(out IntVec3 target)
        {
            target = IntVec3.Invalid;
            if (currentTarget == null || currentTarget.Destroyed || !currentTarget.Spawned)
            {
                return false;
            }
            // 射程校验：之前没有这一步，导致隔着 100 多格也在放射线
            if (currentTarget.Position.DistanceTo(Position) > GaiaSkills.ManaBeamRange)
            {
                return false;
            }
            target = currentTarget.Position;
            return true;
        }

        private void StartEarthWrath(IntVec3 dir)
        {
            currentSkill = GaiaSkill.EarthWrath;
            BotaniaDebug.Log("[Botania] 施法：大地之怒");
            // 记录朝向：手臂与冲击波都按这个方向画
            Vector3 aim = (dir.ToVector3() - Position.ToVector3()).Yto0();
            if (aim.sqrMagnitude < 0.01f)
            {
                aim = Vector3.forward;
            }
            aim.Normalize();
            earthWrathDirX = aim.x;
            earthWrathDirZ = aim.z;
            skillStageStart = Now;
            skillWarnUntil = Now + GaiaSkills.EarthWrathWarn;
            skillCells = GaiaSkills.ConeCells(this, dir, GaiaSkills.EarthWrathRadius, GaiaSkills.EarthWrathHalfAngle);
            skillColor = WarnColor;
            FreezePosition();
        }

        private void StartEntangle(List<Pawn> targets)
        {
            int level = Math.Max(0, Math.Min(2, phaseIndex));
            currentSkill = GaiaSkill.Entangle;
            BotaniaDebug.Log("[Botania] 施法：根须缠绕（" + (level + 1) + " 级）");
            skillStageStart = Now;
            skillWarnUntil = Now + GaiaSkills.EntangleWindupSec[level] * 60;
            entangleTargets = targets;
            skillCells = new List<IntVec3>();
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] != null && targets[i].Spawned)
                {
                    skillCells.Add(targets[i].Position);
                }
            }
            skillColor = RootColor;
            FreezePosition();
        }

        /// <summary>世界之跃：蓄力 45 tick（落点显示残影与圆圈），随后瞬移。</summary>
        /// <summary>
        /// 世界之跃：前摇 5 秒（武器旋转一周 + 落点残影），然后瞬移。
        /// fallback=true 表示「卡住兜底」形态：落地后 5 秒沉默不动。
        /// </summary>
        private void StartLeap(IntVec3 landingHint, bool fallback)
        {
            Map map = Map;
            if (map == null || currentSkill != GaiaSkill.None)
            {
                return;
            }
            IntVec3 landing = landingHint;
            if (!landing.IsValid || !landing.InBounds(map) || !landing.Walkable(map))
            {
                landing = CellFinder.RandomClosewalkCellNear(
                    currentTarget != null ? currentTarget.Position : Position, map, 2,
                    c => c.Walkable(map) && !c.Fogged(map));
            }
            if (!landing.IsValid)
            {
                return;
            }

            leapLanding = landing;
            leapIsFallback = fallback;
            currentSkill = GaiaSkill.Leap;
            BotaniaDebug.Log("[Botania] 施法：世界之跃（" + (fallback ? "兜底" : "技能") +
                             "）-> " + landing);
            skillStageStart = Now;
            skillWarnUntil = Now + GaiaSkills.LeapWindup;
            skillCells = new List<IntVec3>();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(landing, 1.6f, true))
            {
                if (c.InBounds(map))
                {
                    skillCells.Add(c);
                }
            }
            skillColor = new Color(0.62f, 0.95f, 0.7f, 0.45f);
            FreezePosition();
        }

        /// <summary>世界之跃落地：瞬移 + 冲击 + 小范围伤害与击退。</summary>
        /// <summary>世界之跃落地：技能形态造成 3x3 魔法爆炸；兜底形态进入 5 秒沉默。</summary>
        private void DoLeap()
        {
            Map map = Map;
            if (map == null || !leapLanding.IsValid)
            {
                leapLanding = IntVec3.Invalid;
                return;
            }

            Vector3 from = Position.ToVector3Shifted();
            SpawnMoteAt("Botania_Mote_GaiaCrack", from, 1.5f);
            Position = leapLanding;
            pather?.StopDead();
            Vector3 to = leapLanding.ToVector3Shifted();
            SpawnMoteAt("Botania_Mote_GaiaShockwave", to, 1.2f);

            if (leapIsFallback)
            {
                silencedUntil = Now + GaiaSkills.LeapSilenceTicks;
                BotaniaDebug.Log("[Botania] 世界之跃（兜底）：落地后沉默 5 秒");
            }
            else
            {
                // 3x3 魔力爆炸
                List<Thing> victims = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
                DamageDef manaDmg = DefDatabase<DamageDef>.GetNamedSilentFail("Botania_ManaBurst")
                                    ?? DamageDefOf.Bomb;
                for (int i = 0; i < victims.Count; i++)
                {
                    Thing th = victims[i];
                    if (th == null || th == this || th.Destroyed || !th.Spawned || !IsEnemyOfBoss(th))
                    {
                        continue;
                    }
                    if (th.Position.DistanceTo(leapLanding) > GaiaSkills.LeapExplosionRadius + 0.6f)
                    {
                        continue;
                    }
                    th.TakeDamage(new DamageInfo(manaDmg, GaiaSkills.LeapExplosionDamage,
                        0.6f, -1f, this));
                }
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.PI / 4f;
                    SpawnMoteAt("Botania_Mote_GaiaSpark",
                        to + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Rand.Range(0.6f, 1.9f),
                        1.4f);
                }
            }

            // 技能形态开始计冷却
            if (!leapIsFallback)
            {
                skillCooldownUntil[(int)GaiaSkill.Leap] = Now + GaiaSkills.LeapSkillCooldown;
            }
            leapLanding = IntVec3.Invalid;
        }

        private void StartManaBeam(IntVec3 target)
        {
            currentSkill = GaiaSkill.ManaBeam;
            BotaniaDebug.Log("[Botania] 施法：魔力射线");
            skillStageStart = Now;
            skillWarnUntil = Now + GaiaSkills.ManaBeamCharge;
            skillCells = GaiaSkills.BeamCells(this, target, GaiaSkills.ManaBeamRange);
            skillColor = BeamColor;
            FreezePosition();
        }

        private void AdvanceSkill()
        {
            if (Dead)
            {
                EndSkill(GaiaSkill.None, 0);
                return;
            }

            FreezePosition();

            if (Now < skillWarnUntil)
            {
                return;
            }

            switch (currentSkill)
            {
                case GaiaSkill.EarthWrath:
                    DoEarthWrath();
                    EndSkill(GaiaSkill.EarthWrath, GaiaSkills.EarthWrathCd);
                    break;
                case GaiaSkill.Entangle:
                    DoEntangle();
                    EndSkill(GaiaSkill.Entangle, GaiaSkills.EntangleCd);
                    break;
                case GaiaSkill.ManaBeam:
                    DoManaBeam();
                    EndSkill(GaiaSkill.ManaBeam, GaiaSkills.ManaBeamCd);
                    break;
                case GaiaSkill.Leap:
                    DoLeap();
                    EndSkill(GaiaSkill.None, 0);
                    break;
                default:
                    EndSkill(GaiaSkill.None, 0);
                    break;
            }
        }

        private void EndSkill(GaiaSkill skill, int cooldownTicks)
        {
            if (skill != GaiaSkill.None)
            {
                // 取消冷却：这里不再设置冷却时间（保留参数以便以后回调）
                skillCooldownUntil[(int)skill] = Now;
                skillLastCast[(int)skill] = Now;
                lastCastSkill = skill;
                if (skill == GaiaSkill.Entangle)
                {
                    castsSinceRoot = 0;
                }
                else
                {
                    castsSinceRoot++;
                }
                nextGlobalCastTick = Now + 60;   // 1 秒全局间隔，避免同一 tick 连放
            }
            currentSkill = GaiaSkill.None;
            skillCells = new List<IntVec3>();
            entangleTargets = new List<Pawn>();
            if (skill != GaiaSkill.EarthWrath)
            {
                breachTarget = null;
            }
        }

        // ---------------- 各技能效果 ----------------

        private void DoEarthWrath()
        {
            List<IntVec3> cells = skillCells;
            Map map = Map;
            if (map == null)
            {
                return;
            }

            lastEarthWrathImpactTick = Now;
            GaiaSkills.DamageHostileThingsInCells(Map, Faction, cells, DamageDefOf.Blunt,
                GaiaSkills.EarthWrathDamage, this, 0.5f, true, Position);

            // 破拆专用：挡路的墙/门往往挡在自己的视线里，扇形选不中它，
            // 这里保证它吃到全额伤害
            if (breachTarget != null && breachTarget.Spawned && !breachTarget.Destroyed)
            {
                breachTarget.TakeDamage(new DamageInfo(DamageDefOf.Blunt,
                    GaiaSkills.EarthWrathDamage, 0.5f, -1f, this));
                SpawnMoteAt("Botania_Mote_GaiaCrack", breachTarget.Position.ToVector3Shifted(), 1.2f);
                BotaniaDebug.Log("[Botania] 大地之怒砸中挡路建筑 " + breachTarget.LabelShort +
                            "（剩余耐久 " + breachTarget.HitPoints + "）");
                if (breachTarget == breachWall)
                {
                    breachWall = null;   // 下次刷新重新判定：门破了，里面的目标可能就可达了
                }
            }
            breachTarget = null;

            // 视觉：命中区域撒地面裂纹
            for (int i = 0; i < cells.Count && i < 10; i += Math.Max(1, cells.Count / 10))
            {
                IntVec3 c = cells[i];
                SpawnMoteAt("Botania_Mote_GaiaCrack", c.ToVector3Shifted(), 1f);
            }

            GenExplosion.DoExplosion(Position, map, 1.5f, DamageDefOf.Blunt, this, 0,
                0f, doSoundEffects: false);
            Messages.Message("Botania.GaiaSkillEarthWrath".Translate(),
                new LookTargets(Position, map), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>
        /// 缠绕出手：在每个目标脚下种下「矮藤蔓」，
        /// 生长时间到后再长成荆棘（定身 + 腿脚切割伤害）。
        /// 荆棘消失后才开始算冷却。
        /// </summary>
        private void DoEntangle()
        {
            int level = Math.Max(0, Math.Min(2, phaseIndex));
            int growTicks = GaiaSkills.EntangleGrowSec[level] * 60;
            int rootTicks = GaiaSkills.EntangleRootSec[level] * 60;
            int damage = GaiaSkills.EntangleDamage[level];

            entanglePending.Clear();
            int planted = 0;
            for (int i = 0; i < entangleTargets.Count; i++)
            {
                Pawn t = entangleTargets[i];
                if (t == null || t.Dead || !t.Spawned)
                {
                    continue;
                }
                IntVec3 cell = t.Position;
                // 矮藤蔓（先只到膝盖高度）
                SpawnMoteAt("Botania_Mote_GaiaRoots", cell.ToVector3Shifted(), 0.55f);
                entanglePending.Add(new EntanglePending
                {
                    pawn = t,
                    cell = cell,
                    growAt = Now + growTicks,
                    rootTicks = rootTicks,
                    damage = damage,
                });
                planted++;
            }
            BotaniaDebug.Log($"[Botania] 缠绕：种下 {planted} 处藤蔓，{growTicks / 60} 秒后长成荆棘");
        }

        /// <summary>每 tick 推进藤蔓生长：到点长成荆棘，定身 + 腿脚伤害。</summary>
        private void TickEntanglePending()
        {
            if (entanglePending.Count == 0)
            {
                return;
            }
            int level = Math.Max(0, Math.Min(2, phaseIndex));
            for (int i = entanglePending.Count - 1; i >= 0; i--)
            {
                EntanglePending pend = entanglePending[i];
                if (Now < pend.growAt)
                {
                    continue;
                }
                Map map = Map;
                if (map == null)
                {
                    entanglePending.RemoveAt(i);
                    continue;
                }

                // 长成高大荆棘
                SpawnMoteAt("Botania_Mote_GaiaRoots", pend.cell.ToVector3Shifted(), 1.5f);
                SpawnMoteAt("Botania_Mote_GaiaCrack", pend.cell.ToVector3Shifted(), 1.0f);

                Pawn victim = pend.pawn;
                bool hit = victim != null && !victim.Dead && victim.Spawned
                           && victim.Position.DistanceTo(pend.cell) <= 0.8f;
                if (hit)
                {
                    ApplyEntangleRoot(victim, pend.rootTicks, pend.damage);
                }

                // 荆棘存在 rootTicks 后才开始计冷却
                int thornsEnd = Now + pend.rootTicks;
                int cd = GaiaSkills.EntangleCooldownSec[level] * 60;
                int until = thornsEnd + cd;
                if (until > skillCooldownUntil[(int)GaiaSkill.Entangle])
                {
                    skillCooldownUntil[(int)GaiaSkill.Entangle] = until;
                }
                entanglePending.RemoveAt(i);
            }
        }

        /// <summary>对目标施加定身 + 腿脚切割伤害。</summary>
        private void ApplyEntangleRoot(Pawn victim, int rootTicks, int damage)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("Botania_GaiaRooted");
            if (def != null && victim.health != null)
            {
                Hediff hediff = HediffMaker.MakeHediff(def, victim);
                victim.health.AddHediff(hediff);
                HediffComp_GaiaRooted comp = hediff.TryGetComp<HediffComp_GaiaRooted>();
                if (comp != null)
                {
                    comp.SetDuration(rootTicks);
                }
            }

            // 腿/脚切割伤害
            BodyPartRecord part = null;
            if (victim.health?.hediffSet != null)
            {
                List<BodyPartRecord> legs = new List<BodyPartRecord>();
                foreach (BodyPartRecord rec in victim.health.hediffSet.GetNotMissingParts())
                {
                    if (rec.def == null)
                    {
                        continue;
                    }
                    if (rec.def == BodyPartDefOf.Leg || rec.def.defName == "Foot")
                    {
                        legs.Add(rec);
                    }
                }
                if (legs.Count > 0)
                {
                    part = legs.RandomElement();
                }
            }
            DamageDef dmgDef = DefDatabase<DamageDef>.GetNamedSilentFail("Botania_ThornCut")
                              ?? DamageDefOf.Cut;
            victim.TakeDamage(new DamageInfo(dmgDef, damage, 0.35f, -1f, this, part));
        }

        private void DoManaBeam()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            List<IntVec3> cells = skillCells;
            GaiaSkills.DamageHostileThingsInCells(map, Faction, cells, DamageDefOf.Burn,
                GaiaSkills.ManaBeamDamage, this, 0.3f, false, Position);

            // 视觉：沿射线撒光斑
            for (int i = 0; i < cells.Count; i += Math.Max(1, cells.Count / 14))
            {
                SpawnMoteAt("Botania_Mote_GaiaSpark", cells[i].ToVector3Shifted(), 1.2f);
            }
            Messages.Message("Botania.GaiaSkillManaBeam".Translate(),
                new LookTargets(Position, map), MessageTypeDefOf.NeutralEvent, false);
        }

        private void CastSummonSeeds()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(GaiaSkills.SeedPawnKind);
            if (kind == null)
            {
                Log.Error("[Botania] 找不到召唤小怪种族: " + GaiaSkills.SeedPawnKind);
                return;
            }
            for (int i = 0; i < GaiaSkills.SummonSeedsCount; i++)
            {
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(Position, map, 5,
                    c => c.Walkable(map) && !c.Fogged(map));
                if (!cell.IsValid)
                {
                    continue;
                }
                Pawn seed = PawnGenerator.GeneratePawn(kind, GaiaFaction.Get());
                if (seed != null)
                {
                    GenSpawn.Spawn(seed, cell, map);
                }
            }
            Messages.Message("Botania.GaiaSkillSummon".Translate(),
                new LookTargets(Position, map), MessageTypeDefOf.NeutralEvent, false);
        }

        // ---------------- 世界之魂 ----------------

        // ---------------- 世界之魂（蓄力 20 秒 -> 一次性全屏爆发） ----------------

        private List<IntVec3> worldSoulRed = new List<IntVec3>();
        private List<IntVec3> worldSoulSafe = new List<IntVec3>();
        private List<IntVec3> worldSoulBlockers = new List<IntVec3>();
        private int nextZoneTick = -1;

        private void StartWorldSoul()
        {
            worldSoulActive = true;
            worldSoulLastMsgTier = 20;
            worldSoulHit = new HashSet<Pawn>();
            skillStageStart = Now;
            skillCells = new List<IntVec3>();
            FreezePosition();
            RecomputeWorldSoulZones();
            Find.LetterStack.ReceiveLetter(
                "Botania.GaiaWorldSoulStart.Label".Translate(),
                "Botania.GaiaWorldSoulStart.Text".Translate(),
                LetterDefOf.ThreatBig,
                new LookTargets(this));
        }

        private void AdvanceWorldSoul()
        {
            FreezePosition();

            Map map = Map;
            if (map == null || Dead)
            {
                worldSoulActive = false;
                ClearWorldSoulZones();
                return;
            }

            int elapsed = Now - skillStageStart;
            int remainSec = Mathf.CeilToInt((GaiaSkills.WorldSoulCharge - elapsed) / 60f);

            // 10 / 3 秒各提示一次（普通消息）
            if (remainSec <= 10 && worldSoulLastMsgTier > 10)
            {
                worldSoulLastMsgTier = 10;
                Messages.Message("Botania.GaiaWorldSoulTen".Translate(),
                    new LookTargets(this), MessageTypeDefOf.NeutralEvent, false);
            }
            else if (remainSec <= 3 && worldSoulLastMsgTier > 3)
            {
                worldSoulLastMsgTier = 3;
                Messages.Message("Botania.GaiaWorldSoulThree".Translate(),
                    new LookTargets(this), MessageTypeDefOf.NeutralEvent, false);
            }

            // 每 30 tick 重算一次危险区/安全区：玩家在蓄力期间补墙，新墙后的格子立刻变绿
            if (Now >= nextZoneTick)
            {
                nextZoneTick = Now + 30;
                RecomputeWorldSoulZones();
            }

            if (elapsed >= GaiaSkills.WorldSoulCharge)
            {
                DoWorldSoulBurst();
                worldSoulActive = false;
                ClearWorldSoulZones();
                Messages.Message("Botania.GaiaWorldSoulEnd".Translate(),
                    new LookTargets(this), MessageTypeDefOf.NeutralEvent, false);
            }
        }

        private void ClearWorldSoulZones()
        {
            worldSoulRed = new List<IntVec3>();
            worldSoulSafe = new List<IntVec3>();
            worldSoulBlockers = new List<IntVec3>();
            skillCells = new List<IntVec3>();
        }

        /// <summary>
        /// 用 BFS 从 Boss 向外扩散：遇到不可通行格（墙、岩壁、门框）就停。
        /// 扩散到的格子 = 会被打到（红）；范围内扩散不到 = 被墙挡住（绿，安全）。
        /// 每 30 tick 重算，所以蓄力期间新造的墙会立刻产生新的安全区。
        /// </summary>
        private void RecomputeWorldSoulZones()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            float maxR = GaiaSkills.WorldSoulMaxRadius;
            IntVec3 origin = Position;

            List<IntVec3> red = new List<IntVec3>();
            List<IntVec3> safe = new List<IntVec3>();
            List<IntVec3> blockers = new List<IntVec3>();
            int r = Mathf.CeilToInt(maxR);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    IntVec3 c = new IntVec3(origin.x + dx, 0, origin.z + dz);
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    if (origin.DistanceTo(c) > maxR)
                    {
                        continue;
                    }
                    if (BlocksWorldSoul(c, map))
                    {
                        blockers.Add(c);      // 墙/岩石/关闭的门本身
                        continue;
                    }
                    // 逐格射线：从 Boss 到该格之间只要被墙挡住，就是安全区（视线阴影）
                    if (HasClearScanLine(origin, c, map))
                    {
                        red.Add(c);
                    }
                    else
                    {
                        safe.Add(c);
                    }
                }
            }

            worldSoulRed = red;
            worldSoulSafe = safe;
            worldSoulBlockers = blockers;
            BotaniaDebug.Log($"[Botania][世界之魂] 扫描完成：危险 {red.Count} / 安全 {safe.Count} / 阻挡 {blockers.Count}");
        }

        /// <summary>
        /// Boss 到目标格之间有没有被墙/岩石/关闭的门挡住（Bresenham 直线逐格检查）。
        /// 用射线而不是连通性洪水填充：这样**单面墙**也能在背后形成安全区。
        /// </summary>
        private bool HasClearScanLine(IntVec3 from, IntVec3 to, Map map)
        {
            int x0 = from.x, z0 = from.z;
            int x1 = to.x, z1 = to.z;
            int dx = Mathf.Abs(x1 - x0), dz = Mathf.Abs(z1 - z0);
            int sx = x0 < x1 ? 1 : -1;
            int sz = z0 < z1 ? 1 : -1;
            int err = dx - dz;

            int guard = 0;
            int x = x0, z = z0;
            while (guard++ < 200)
            {
                if (x == x1 && z == z1)
                {
                    return true;
                }
                int e2 = err * 2;
                if (e2 > -dz)
                {
                    err -= dz;
                    x += sx;
                }
                if (e2 < dx)
                {
                    err += dx;
                    z += sz;
                }
                IntVec3 c = new IntVec3(x, 0, z);
                if (c == to)
                {
                    return true;
                }
                if (!c.InBounds(map))
                {
                    return false;
                }
                if (BlocksWorldSoul(c, map))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 只有「墙」和「岩石（可挖掘的天然岩石/矿脉）」能挡住世界之魂的扫描。
        /// 草、树、花、掉落物都不算阻挡——否则雷达范围会被草木吃掉一大片。
        /// </summary>
        private static bool BlocksWorldSoul(IntVec3 c, Map map)
        {
            if (map == null || map.edificeGrid == null)
            {
                return false;
            }
            Building b = map.edificeGrid[c];
            if (b == null || b.def == null)
            {
                return false;
            }
            // 关闭的门也算阻挡；门一打开，扫描就能透过去（每 30 tick 重算，会实时变化）
            if (b is Building_Door door && !door.Open)
            {
                return true;
            }
            BuildingProperties bp = b.def.building;
            if (bp == null)
            {
                return false;
            }
            return bp.isWall || bp.isNaturalRock || bp.isResourceRock;
        }

        /// <summary>格子太多时抽样，保证每帧绘制不吃性能（视觉上仍然连续）。</summary>
        private static List<IntVec3> SampleCells(List<IntVec3> cells, int max)
        {
            if (cells.Count <= max)
            {
                return cells;
            }
            List<IntVec3> result = new List<IntVec3>(max);
            int step = Mathf.CeilToInt(cells.Count / (float)max);
            for (int i = 0; i < cells.Count; i += step)
            {
                result.Add(cells[i]);
            }
            return result;
        }

        /// <summary>蓄力结束：一次性爆发，红区内的敌对目标吃 90 伤 + 2 秒眩晕。</summary>
        private void DoWorldSoulBurst()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }

            HashSet<Thing> hit = new HashSet<Thing>();
            for (int i = 0; i < worldSoulRed.Count; i++)
            {
                List<Thing> things = worldSoulRed[i].GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    Thing th = things[j];
                    if (th == null || th == this || th.Destroyed || !th.Spawned || !hit.Add(th))
                    {
                        continue;
                    }
                    if (!IsEnemyOfBoss(th))
                    {
                        continue;
                    }
                    th.TakeDamage(new DamageInfo(DamageDefOf.Blunt, GaiaSkills.WorldSoulDamage, 1f, -1f, this));
                    if (th is Pawn p && p.stances != null && p.stances.stunner != null)
                    {
                        p.stances.stunner.StunFor(GaiaSkills.WorldSoulStunTicks, this, false, true, true);
                    }
                }
            }

            // 视觉：中心爆开 + 红区撒裂纹
            GenExplosion.DoExplosion(Position, map, 4f, DamageDefOf.Blunt, this, 0, 0f, doSoundEffects: false);
            int step = Mathf.Max(1, worldSoulRed.Count / 24);
            for (int i = 0; i < worldSoulRed.Count; i += step)
            {
                SpawnMoteAt("Botania_Mote_GaiaCrack", worldSoulRed[i].ToVector3Shifted(), 1.3f);
            }
            Messages.Message("Botania.GaiaWorldSoulBurst".Translate(),
                new LookTargets(this), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>给 MapComponent 画预警用：红区（闪烁）+ 绿区（安全）。</summary>
        public bool TryGetWorldSoulZones(out List<IntVec3> red, out List<IntVec3> safe,
            out List<IntVec3> blockers, out Color redColor)
        {
            red = worldSoulRed;
            safe = worldSoulSafe;
            blockers = worldSoulBlockers;
            bool bright = Now % 40 < 20;
            redColor = bright
                ? new Color(1f, 0.15f, 0.1f, 0.55f)
                : new Color(0.55f, 0.05f, 0.05f, 0.30f);
            return worldSoulActive && ((red != null && red.Count > 0) || (safe != null && safe.Count > 0));
        }

        // ---------------- 绘制 ----------------

        private int nextSwingMoteTick;

        private void SpawnMoteAt(string defName, Vector3 pos, float scale = 1f)
        {
            Map map = Map;
            if (map == null || defName.NullOrEmpty())
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return;
            }
            try
            {
                MoteMaker.MakeStaticMote(pos, map, def, scale);
            }
            catch (Exception)
            {
                // 特效失败不影响机制
            }
        }

        /// <summary>近战挥击时在身前生成手臂弧光。</summary>
        private void TickSwingMote()
        {
            if (Now < nextSwingMoteTick)
            {
                return;
            }
            if (!(stances?.curStance is Stance_Busy busy) || busy.verb == null || busy.neverAimWeapon)
            {
                return;
            }
            nextSwingMoteTick = Now + 12;

            Vector3 dir = Vector3.forward;
            if (busy.focusTarg.IsValid)
            {
                dir = (busy.focusTarg.Cell.ToVector3() - Position.ToVector3()).Yto0();
            }
            else if (Rotation == Rot4.North)
            {
                dir = Vector3.forward;
            }
            else if (Rotation == Rot4.East)
            {
                dir = Vector3.right;
            }
            else if (Rotation == Rot4.West)
            {
                dir = Vector3.left;
            }
            else
            {
                dir = Vector3.back;
            }
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector3.forward;
            }
            dir.Normalize();
            Vector3 pos = DrawPos + dir * 0.9f;
            SpawnMoteAt("Botania_Mote_GaiaSwing", pos, 1f);
        }

        /// <summary>预警范围：由 MapComponent_GaiaTelegraph 每帧读取并绘制。</summary>
        public bool TryGetTelegraph(out List<IntVec3> cells, out Color color)
        {
            if (previewCells != null && previewCells.Count > 0)
            {
                cells = previewCells;
                color = previewColor;
                return true;
            }
            cells = skillCells;
            color = skillColor;
            return cells != null && cells.Count > 0;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            Vector3 dir = new Vector3(earthWrathDirX, 0f, earthWrathDirZ);
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector3.forward;
            }
            dir.Normalize();

            // ---- 姿态：大地之怒「蓄力后仰 -> 挥出」----
            Vector3 bodyOffset = Vector3.zero;
            float armSwing;
            if (currentSkill == GaiaSkill.EarthWrath)
            {
                float prog = Mathf.Clamp01((Now - skillStageStart) / (float)GaiaSkills.EarthWrathWarn);
                if (prog < 0.8f)
                {
                    float k = prog / 0.8f;
                    bodyOffset = dir * (-0.22f * k);       // 后仰
                    armSwing = -0.85f * k;                 // 手臂向后拉
                }
                else
                {
                    float k = (prog - 0.8f) / 0.2f;
                    bodyOffset = dir * Mathf.Lerp(-0.22f, 0.45f, k);   // 前冲
                    armSwing = Mathf.Lerp(-0.85f, 1.4f, k);            // 挥出
                }
            }
            else if (Now - lastEarthWrathImpactTick <= 18)
            {
                float t = Mathf.Clamp01((Now - lastEarthWrathImpactTick) / 18f);
                bodyOffset = dir * (0.45f * (1f - t));
                armSwing = 1.4f * (1f - t);
            }
            else if (currentSkill == GaiaSkill.Leap)
            {
                // 前摇：武器（手臂）旋转一周
                float prog = Mathf.Clamp01((Now - skillStageStart) / (float)GaiaSkills.LeapWindup);
                armSwing = prog * Mathf.PI * 2f;
                bodyOffset = dir * 0.08f;
            }
            else if (currentSkill == GaiaSkill.ManaBeam)
            {
                // 射线蓄力：双臂前推，微微抖动
                float prog = Mathf.Clamp01((Now - skillStageStart) / (float)GaiaSkills.ManaBeamCharge);
                bodyOffset = dir * (0.12f + 0.05f * Mathf.Sin(Now * 0.4f));
                armSwing = Mathf.Lerp(0.5f, 1.25f, prog) + 0.06f * Mathf.Sin(Now * 0.9f);
            }
            else if (worldSoulActive)
            {
                // 世界之魂蓄力：双臂高举般缓慢摆动
                armSwing = 1.05f + 0.28f * Mathf.Sin(Now * 0.055f);
            }
            else
            {
                // 闲时呼吸：手臂轻微起伏
                armSwing = Mathf.Sin(Now * 0.035f) * 0.10f;
            }

            // 没有腿：移动时用上下浮动 + 轻微前后倾表示"漂浮前进"
            if (pather != null && pather.Moving)
            {
                bodyOffset.y += Mathf.Sin(Now * 0.22f) * 0.06f;
                bodyOffset.x += dir.x * Mathf.Sin(Now * 0.22f + 1.2f) * 0.03f;
                bodyOffset.z += dir.z * Mathf.Sin(Now * 0.22f + 1.2f) * 0.03f;
            }

            base.DrawAt(drawLoc + bodyOffset, flip);

            try
            {
                // [T53] 表现层统一加 GraphicOffsetZ：
                //   贴图（base.DrawAt）靠 GraphicData.drawOffset 上移，
                //   手臂/冲击环/护盾这些 DrawMesh 绘制不会自动跟随，
                //   必须手动加同一个量，否则会和身体错开。
                Vector3 visualOffset = new Vector3(0f, 0f, GraphicOffsetZ);
                DrawArms(drawLoc + bodyOffset + visualOffset, dir, armSwing);
                DrawEarthWrathShockwave(drawLoc + visualOffset, dir);
                DrawPhaseIntro(drawLoc + visualOffset);
                DrawLeapGhost(drawLoc + visualOffset);
                DrawSilenceOverlay(drawLoc + visualOffset);
                DrawShieldBubble(drawLoc + visualOffset);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Botania] Boss 表现层绘制失败：" + e, 9172631);
            }
        }

        /// <summary>两条手臂：常驻轻微摆动，大地之怒时随施法进度挥出。</summary>
        private void DrawArms(Vector3 drawLoc, Vector3 dir, float swing)
        {
            if (Dead)
            {
                return;
            }
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            float baseAng = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 pos = drawLoc;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 shoulder = pos + side * (0.95f * sign) + dir * 0.15f;
                float ang = baseAng - sign * swing * Mathf.Rad2Deg;
                Vector3 center = shoulder + dir * 0.85f;
                Matrix4x4 m = default(Matrix4x4);
                m.SetTRS(center, Quaternion.AngleAxis(ang, Vector3.up), new Vector3(0.85f, 1f, 2.1f));
                Graphics.DrawMesh(MeshPool.plane10, m, ArmMat, 0);
            }
        }

        /// <summary>大地之怒命中后 18 tick 的扩散冲击环（朝施法方向偏前）。</summary>
        private void DrawEarthWrathShockwave(Vector3 drawLoc, Vector3 dir)
        {
            float elapsed = Now - lastEarthWrathImpactTick;
            if (elapsed < 0 || elapsed > 18)
            {
                return;
            }
            float t = Mathf.Clamp01(elapsed / 18f);
            Vector3 pos = drawLoc + dir * 2.4f;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor() - 0.06f;
            float r = Mathf.Lerp(2.5f, 9.5f, t);
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(pos, Quaternion.identity, new Vector3(r, 1f, r));
            Graphics.DrawMesh(MeshPool.plane10, m, ShockwaveMat, 0);
        }

        /// <summary>世界之跃：在落点画出 Boss 残影（让玩家看到「要跳到这里」）。</summary>
        private void DrawLeapGhost(Vector3 drawLoc)
        {
            if (currentSkill != GaiaSkill.Leap || !leapLanding.IsValid)
            {
                return;
            }
            float prog = Mathf.Clamp01((Now - skillStageStart) / (float)GaiaSkills.LeapWarn);
            Vector3 pos = leapLanding.ToVector3Shifted();
            pos.y = AltitudeLayer.Pawn.AltitudeFor() + 0.01f;
            float scale = Mathf.Lerp(3.2f, 4.0f, prog);
            int idx = Rotation == Rot4.South ? 0 : (Rotation == Rot4.East ? 1 : (Rotation == Rot4.West ? 1 : 2));
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(pos, Quaternion.AngleAxis(0f, Vector3.up), new Vector3(scale, 1f, scale));
            Graphics.DrawMesh(MeshPool.plane10, m, LeapGhostMats[idx], 0);
        }

        /// <summary>阶段切换：脚下扩散的大环。</summary>
        private void DrawPhaseIntro(Vector3 drawLoc)
        {
            if (phaseIntroUntil < 0 || Now >= phaseIntroUntil)
            {
                return;
            }
            float t = 1f - (phaseIntroUntil - Now) / 90f;
            Vector3 pos = drawLoc;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor() - 0.06f;
            float r = Mathf.Lerp(1.5f, 16f, Mathf.Clamp01(t));
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(pos, Quaternion.identity, new Vector3(r, 1f, r));
            Graphics.DrawMesh(MeshPool.plane10, m, ShockwaveMat, 0);
        }

        /// <summary>沉默（兜底突进后 5 秒不能动）：身上盖一层暗色。</summary>
        private void DrawSilenceOverlay(Vector3 drawLoc)
        {
            if (Now >= silencedUntil)
            {
                return;
            }
            Vector3 pos = drawLoc;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.02f;
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(pos, Quaternion.identity, new Vector3(4.4f, 1f, 4.4f));
            Graphics.DrawMesh(MeshPool.plane10, m, SilenceMat, 0);
        }

        /// <summary>护盾气泡（原逻辑）。</summary>
        private void DrawShieldBubble(Vector3 drawLoc)
        {
            if (shield <= 0f)
            {
                return;
            }
            float frac = Mathf.Clamp01(shield / Mathf.Max(1f, ShieldMax));
            float size = Mathf.Lerp(3.6f, 4.6f, frac);
            Vector3 pos = drawLoc;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(pos, Quaternion.AngleAxis(Rand.Range(0f, 360f), Vector3.up),
                new Vector3(size, 1f, size));
            Graphics.DrawMesh(MeshPool.plane10, m, BubbleMat, 0);
        }

        /// <summary>阶段切换时的粒子爆发。</summary>
        private void SpawnTransitionBurst()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            for (int i = 0; i < 18; i++)
            {
                float ang = i * (360f / 18f) * Mathf.Deg2Rad;
                Vector3 p = Position.ToVector3Shifted()
                            + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Rand.Range(2.5f, 6.5f);
                SpawnMoteAt("Botania_Mote_GaiaSpark", p, Rand.Range(1.2f, 1.8f));
            }
            for (int i = 0; i < 6; i++)
            {
                IntVec3 c = Position + GenRadial.RadialPattern[i + 1] * 2;
                if (c.InBounds(map))
                {
                    SpawnMoteAt("Botania_Mote_GaiaCrack", c.ToVector3Shifted(), 1.5f);
                }
            }
        }

        /// <summary>死亡时的粒子爆发（尸体已移除，用粒子表现「崩塌」）。</summary>
        private void SpawnDeathBurst(Map map, IntVec3 pos)
        {
            if (map == null || !pos.IsValid)
            {
                return;
            }
            for (int i = 0; i < 26; i++)
            {
                float ang = Rand.Range(0f, 360f) * Mathf.Deg2Rad;
                float dist = Rand.Range(1f, 7f);
                Vector3 p = pos.ToVector3Shifted()
                            + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;
                SpawnMoteAt(i % 3 == 0 ? "Botania_Mote_GaiaCrack" : "Botania_Mote_GaiaSpark",
                    p, Rand.Range(1.2f, 2.2f));
            }
        }

        // ---------------- 界面 ----------------

        public override string GetInspectString()
        {
            string baseText = base.GetInspectString();
            string extra = worldSoulActive
                ? "Botania.GaiaBossInspect.WorldSoul".Translate(
                    Mathf.CeilToInt((GaiaSkills.WorldSoulCharge - (Now - skillStageStart)) / 60f).ToString())
                : (IsParalyzed
                    ? "Botania.GaiaBossInspect.Paralyzed".Translate()
                    : (shield > 0f
                        ? "Botania.GaiaBossInspect.Shield".Translate(
                            Mathf.RoundToInt(shield).ToString(), Mathf.RoundToInt(ShieldMax).ToString())
                        : "Botania.GaiaBossInspect.NoShield".Translate()));
            string phase = "Botania.GaiaBossInspect.Phase".Translate(PhaseNumber);
            return baseText.NullOrEmpty() ? phase + "\n" + extra : baseText + "\n" + phase + "\n" + extra;
        }

        // ---------------- Gizmo（像原版小人技能一样挂在 Boss 身上） ----------------

        private static Texture2D SkillIcon(string name)
        {
            Texture2D tex = ContentFinder<Texture2D>.Get("UI/Gaia/" + name, false);
            return tex ?? BaseContent.BadTex;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            // 技能与测试工具只给开发者用：必须同时开「开发者模式」和 god mode
            if (!Prefs.DevMode || !DebugSettings.godMode)
            {
                yield break;
            }

            // 五个技能：开发者模式下选中 Boss 就能看到
            yield return EarthWrathGizmo();
            yield return SkillTargetGizmo(GaiaSkill.Entangle, "Botania.GaiaSkillEntangle.Label",
                "Entangle", "Botania.GaiaSkillEntangle.Desc", GaiaSkills.EntangleRange);
            yield return SkillTargetGizmo(GaiaSkill.ManaBeam, "Botania.GaiaSkillManaBeam.Label",
                "ManaBeam", "Botania.GaiaSkillManaBeam.Desc", GaiaSkills.ManaBeamRange);
            yield return SkillGizmo(GaiaSkill.SummonSeeds, "Botania.GaiaSkillSummon.Label",
                "SummonSeeds", "Botania.GaiaSkillSummon.Desc");
            yield return SkillGizmo(GaiaSkill.WorldSoul, "Botania.GaiaWorldSoulStart.Label",
                "WorldSoul", "Botania.GaiaWorldSoulStart.Desc");

            // 开发工具：同样挂在 Boss 身上
            yield return new Command_Action
            {
                defaultLabel = "[DEV] 清除冷却",
                defaultDesc = "把所有技能冷却清零。",
                icon = TexCommand.ClearPrioritizedWork,
                action = DebugClearCooldowns
            };
            yield return new Command_Action
            {
                defaultLabel = "[DEV] 打断当前技能",
                defaultDesc = "取消正在进行的预警或蓄力。",
                icon = TexCommand.ClearPrioritizedWork,
                action = DebugCancelSkill
            };
            yield return new Command_Action
            {
                defaultLabel = "[DEV] 查看技能状态",
                defaultDesc = "把阶段、冷却、当前技能打印到日志。",
                icon = TexCommand.GatherSpotActive,
                action = () => BotaniaDebug.Log("[Botania] " + DebugStatus())
            };
        }

        /// <summary>大地之怒：点按钮后再点地图选方向（扇形朝该点展开）。</summary>
        private Gizmo EarthWrathGizmo()
        {
            int remain = Mathf.Max(0, skillCooldownUntil[(int)GaiaSkill.EarthWrath] - Now);
            Command_Target cmd = new Command_Target();
            cmd.defaultLabel = "Botania.GaiaSkillEarthWrath.Label".Translate();
            string desc = "Botania.GaiaSkillEarthWrath.Desc".Translate();
            if (CurrentSkill == GaiaSkill.EarthWrath)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Casting".Translate();
            }
            else if (remain > 0)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Cooldown".Translate(remain.ToStringTicksToPeriod());
            }
            cmd.defaultDesc = desc;
            cmd.icon = SkillIcon("EarthWrath");
            cmd.targetingParams = new TargetingParameters
            {
                canTargetLocations = true,
                canTargetPawns = false,
                canTargetBuildings = false,
                canTargetAnimals = false,
                canTargetMechs = false,
                canTargetSelf = false,
                validator = ti => ti.Cell.DistanceTo(Position) <= GaiaSkills.EarthWrathRadius + 6f
            };
            cmd.onUpdate = ti =>
            {
                if (ti.IsValid && Prefs.DevMode && DebugSettings.godMode)
                {
                    SetPreview(GaiaSkill.EarthWrath, ti.Cell);
                }
                else
                {
                    ClearPreview();
                }
            };
            cmd.action = ti =>
            {
                ClearPreview();
                if (Prefs.DevMode)
                {
                    OrderSkillAt(GaiaSkill.EarthWrath, ti.Cell);
                }
                else
                {
                    Messages.Message("Botania.GaiaSkillCommon.BossOnly".Translate(),
                        MessageTypeDefOf.RejectInput, false);
                }
            };
            return cmd;
        }

        /// <summary>需要玩家点一个落点的技能（根须缠绕 / 魔力射线）。</summary>
        private Gizmo SkillTargetGizmo(GaiaSkill skill, string labelKey, string iconName, string descKey, float maxDist)
        {
            int remain = Mathf.Max(0, skillCooldownUntil[(int)skill] - Now);
            Command_Target cmd = new Command_Target();
            cmd.defaultLabel = labelKey.Translate();
            string desc = descKey.Translate();
            if (CurrentSkill == skill)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Casting".Translate();
            }
            else if (remain > 0)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Cooldown".Translate(remain.ToStringTicksToPeriod());
            }
            cmd.defaultDesc = desc;
            cmd.icon = SkillIcon(iconName);
            cmd.targetingParams = new TargetingParameters
            {
                canTargetLocations = true,
                canTargetPawns = false,
                canTargetBuildings = false,
                canTargetAnimals = false,
                canTargetMechs = false,
                canTargetSelf = false,
                validator = ti => ti.Cell.DistanceTo(Position) <= maxDist
            };
            cmd.onUpdate = ti =>
            {
                if (ti.IsValid && Prefs.DevMode && DebugSettings.godMode)
                {
                    SetPreview(skill, ti.Cell);
                }
                else
                {
                    ClearPreview();
                }
            };
            cmd.action = ti =>
            {
                ClearPreview();
                if (Prefs.DevMode && DebugSettings.godMode)
                {
                    // 先走过去再放，避免站在原地朝远处空放
                    OrderSkillAt(skill, ti.Cell);
                }
            };
            return cmd;
        }

        private Gizmo SkillGizmo(GaiaSkill skill, string labelKey, string iconName, string descKey)
        {
            int remain = Mathf.Max(0, skillCooldownUntil[(int)skill] - Now);
            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = labelKey.Translate();
            string desc = descKey.Translate();
            if (CurrentSkill == skill)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Casting".Translate();
            }
            else if (remain > 0)
            {
                desc += "\n\n" + "Botania.GaiaSkillCommon.Cooldown".Translate(remain.ToStringTicksToPeriod());
            }
            cmd.defaultDesc = desc;
            cmd.icon = SkillIcon(iconName);
            // 平常由 Boss 自己施放；玩家点按钮只在开发者模式下真的施放
            cmd.action = () =>
            {
                if (Prefs.DevMode)
                {
                    DebugForceSkill(skill);
                }
                else
                {
                    Messages.Message("Botania.GaiaSkillCommon.BossOnly".Translate(),
                        MessageTypeDefOf.RejectInput, false);
                }
            };
            return cmd;
        }

        // ---------------- 开发者工具接口 ----------------

        public bool DebugForceSkill(GaiaSkill skill)
        {
            if (Dead || Map == null)
            {
                return false;
            }
            EndSkill(GaiaSkill.None, 0);
            switch (skill)
            {
                case GaiaSkill.EarthWrath:
                    StartEarthWrath(Position + IntVec3.North * 5);
                    return true;
                case GaiaSkill.Entangle:
                    if (!TryFindEntangleTargets(out List<Pawn> targets))
                    {
                        return false;
                    }
                    StartEntangle(targets);
                    return true;
                case GaiaSkill.ManaBeam:
                    if (!TryFindBeamTarget(out IntVec3 beamTarget))
                    {
                        return false;
                    }
                    StartManaBeam(beamTarget);
                    return true;
                case GaiaSkill.SummonSeeds:
                    CastSummonSeeds();
                    return true;
                case GaiaSkill.WorldSoul:
                    StartWorldSoul();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>开发者：朝/在指定格子施放技能（根须缠绕取落点附近目标，魔力射线朝该点打线）。</summary>
        public bool DebugForceSkillAt(GaiaSkill skill, IntVec3 target)
        {
            if (Dead || Map == null)
            {
                return false;
            }
            EndSkill(GaiaSkill.None, 0);
            switch (skill)
            {
                case GaiaSkill.EarthWrath:
                {
                    // 手动落点也要求扇形内真的有目标，避免空放
                    bool hasTarget = false;
                    List<Thing> candidates = Map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        Thing th = candidates[i];
                        if (th == null || th == this || th.Destroyed || !th.Spawned || !IsEnemyOfBoss(th))
                        {
                            continue;
                        }
                        if (GaiaSkills.IsInCone(this, target, th.Position,
                                GaiaSkills.EarthWrathRadius, GaiaSkills.EarthWrathHalfAngle))
                        {
                            hasTarget = true;
                            break;
                        }
                    }
                    if (!hasTarget)
                    {
                        return false;
                    }
                    StartEarthWrath(target);
                    return true;
                }
                case GaiaSkill.ManaBeam:
                    StartManaBeam(target);
                    return true;
                case GaiaSkill.Entangle:
                {
                    List<Pawn> picked = new List<Pawn>();
                    List<Pawn> all = HostilePawnsInRange(GaiaSkills.EntangleRange);
                    all.Sort((a, b) => a.Position.DistanceToSquared(target).CompareTo(b.Position.DistanceToSquared(target)));
                    for (int i = 0; i < all.Count && picked.Count < GaiaSkills.EntangleMaxTargets; i++)
                    {
                        if (all[i].Position.DistanceTo(target) <= 3.5f)
                        {
                            picked.Add(all[i]);
                        }
                    }
                    if (picked.Count == 0)
                    {
                        return false;
                    }
                    StartEntangle(picked);
                    return true;
                }
                default:
                    return DebugForceSkill(skill);
            }
        }

        /// <summary>开发者：朝指定格子施放大地之怒。</summary>
        public bool DebugForceEarthWrathAt(IntVec3 target)
        {
            if (Dead || Map == null)
            {
                return false;
            }
            EndSkill(GaiaSkill.None, 0);
            StartEarthWrath(target);
            return true;
        }

        public void DebugClearCooldowns()
        {
            for (int i = 0; i < skillCooldownUntil.Count; i++)
            {
                skillCooldownUntil[i] = 0;
            }
        }

        public void DebugCancelSkill()
        {
            ClearPreview();
            orderedSkill = GaiaSkill.None;
            orderedCell = IntVec3.Invalid;
            EndSkill(GaiaSkill.None, 0);
            worldSoulActive = false;
            skillCells = new List<IntVec3>();
        }

        public string DebugStatus()
        {
            int cdEarth = Math.Max(0, skillCooldownUntil[(int)GaiaSkill.EarthWrath] - Now);
            int cdRoot = Math.Max(0, skillCooldownUntil[(int)GaiaSkill.Entangle] - Now);
            int cdBeam = Math.Max(0, skillCooldownUntil[(int)GaiaSkill.ManaBeam] - Now);
            return $"阶段={PhaseNumber} 当前技能={CurrentSkill} 护盾={shield:F0}/{ShieldMax:F0} " +
                   $"冷却[怒={cdEarth} 缠={cdRoot} 射={cdBeam}] 世界之魂={(worldSoulActive ? "进行中" : (worldSoulDone ? "已用" : "未用"))}";
        }

        // ---------------- 掉落 ----------------

        /// <summary>
        /// 掉落必须挂在 Kill 上：Pawn 死亡后会被 Corpse 替换并离开地图，
        /// Tick 不再执行，写在 Tick 里的掉落永远不会触发（实测踩过）。
        /// </summary>
        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            Map map = Map;
            IntVec3 pos = Position;
            base.Kill(dinfo, exactCulprit);
            if (map != null && pos.IsValid)
            {
                GiveDropsOnce(map, pos);
                SpawnDeathBurst(map, pos);
            }

            // 尸体消失：世界之魂本就不该留下能屠宰的遗体
            try
            {
                Corpse corpse = Corpse;
                if (corpse != null && !corpse.Destroyed)
                {
                    corpse.Destroy(DestroyMode.Vanish);
                    BotaniaDebug.Log("[Botania] 盖亚的遗体已消散");
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[Botania] 移除遗体失败：" + e);
            }
        }

        private void GiveDropsOnce(Map map, IntVec3 pos)
        {
            if (dropsGiven)
            {
                return;
            }
            dropsGiven = true;

            SpawnItem(map, pos, "Botania_GaiaCore", 1);
            SpawnItem(map, pos, "Botania_PixieDust", Rand.RangeInclusive(8, 15));
            SpawnItem(map, pos, "Botania_TerrasteelIngot", Rand.RangeInclusive(3, 5));

            // 三级护符：盖亚·世界之魂必掉一枚（主人 2026-12-07 定）
            SpawnItem(map, pos, "Botania_TalismanGaia", 1);

            ResearchProjectDef gaia = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Botania_Gaia");
            bool unlocked = gaia != null && gaia.IsFinished;
            if (!unlocked || Rand.Chance(0.25f))
            {
                SpawnItem(map, pos, "Botania_GaiaSpirit", 1);
            }
        }

        private static void SpawnItem(Map map, IntVec3 pos, string defName, int count)
        {
            if (count <= 0)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                Log.Warning("[Botania] 盖亚掉落找不到物品: " + defName);
                return;
            }
            Thing thing = ThingMaker.MakeThing(def);
            thing.stackCount = count;
            GenSpawn.Spawn(thing, pos, map, WipeMode.VanishOrMoveAside);
        }

        // ---------------- 护盾 Hediff ----------------

        /// <summary>
        /// 「盖亚之躯」：把关键能力垫到 100%，保证 Boss 只会被打死、不会倒地。
        /// </summary>
        private void EnsureUnstoppable()
        {
            if (health == null || health.hediffSet == null)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("Botania_GaiaUnstoppable");
            if (def == null)
            {
                return;
            }
            for (int i = 0; i < health.hediffSet.hediffs.Count; i++)
            {
                if (health.hediffSet.hediffs[i].def == def)
                {
                    return;
                }
            }
            Hediff hediff = HediffMaker.MakeHediff(def, this);
            hediff.Severity = 1f;
            health.AddHediff(hediff);
        }

        private void SyncShieldHediff()
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(ShieldHediffDefName);
            if (def == null || health == null || health.hediffSet == null)
            {
                return;
            }
            Hediff existing = null;
            for (int i = 0; i < health.hediffSet.hediffs.Count; i++)
            {
                if (health.hediffSet.hediffs[i].def == def)
                {
                    existing = health.hediffSet.hediffs[i];
                    break;
                }
            }

            if (shield <= 0f)
            {
                if (existing != null)
                {
                    health.RemoveHediff(existing);
                }
                return;
            }

            float severity = shield / Mathf.Max(1f, ShieldMax);
            if (existing == null)
            {
                Hediff hediff = HediffMaker.MakeHediff(def, this);
                hediff.Severity = severity;
                health.AddHediff(hediff);
            }
            else
            {
                existing.Severity = severity;
            }
        }

        // ---------------- 存档 ----------------

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref shield, "gaiaShield", 300f);
            Scribe_Values.Look(ref phaseIndex, "gaiaPhaseIndex", 0);
            Scribe_Values.Look(ref invulnerableUntil, "gaiaInvulnUntil", -1);
            Scribe_Values.Look(ref paralyzedUntil, "gaiaParalyzedUntil", -1);
            Scribe_Values.Look(ref dropsGiven, "gaiaDropsGiven", false);
            Scribe_Values.Look(ref initialized, "gaiaInitialized", false);
            Scribe_Values.Look(ref currentSkill, "gaiaCurrentSkill", GaiaSkill.None);
            Scribe_Values.Look(ref skillWarnUntil, "gaiaSkillWarnUntil", 0);
            Scribe_Values.Look(ref worldSoulActive, "gaiaWorldSoulActive", false);
            Scribe_Values.Look(ref worldSoulRadius, "gaiaWorldSoulRadius", 1f);
            Scribe_Values.Look(ref worldSoulDone, "gaiaWorldSoulDone", false);
            Scribe_Values.Look(ref seedsPhase2Done, "gaiaSeeds2", false);
            Scribe_Values.Look(ref seedsPhase3Done, "gaiaSeeds3", false);
            Scribe_Collections.Look(ref worldSoulHit, "gaiaWorldSoulHit", LookMode.Reference);
            Scribe_Collections.Look(ref skillCooldownUntil, "gaiaSkillCdList", LookMode.Value);
            Scribe_Values.Look(ref lastCastSkill, "gaiaLastCastSkill", GaiaSkill.None);
            Scribe_Values.Look(ref castsSinceRoot, "gaiaCastsSinceRoot", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (skillCooldownUntil == null || skillCooldownUntil.Count != 6)
                {
                    skillCooldownUntil = new List<int> { 0, 0, 0, 0, 0, 0 };
                }
                if (skillLastCast == null || skillLastCast.Count != 6)
                {
                    skillLastCast = new List<int> { 0, 0, 0, 0, 0, 0 };
                }
                if (worldSoulHit == null)
                {
                    worldSoulHit = new HashSet<Pawn>();
                }
            }
        }
    }
}
