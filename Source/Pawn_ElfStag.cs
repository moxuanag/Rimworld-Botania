using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>阿尔夫海姆之鹿。法阵独立计时，冲锋、冰浪和缠根在预警开始时锁定范围。</summary>
    public class Pawn_ElfStag : Pawn, IGroundTelegraphSource
    {
        private Thing currentTarget;
        private int nextTargetScanTick = -1;
        private int nextRuneTick = -1;
        private int runeWarnUntil = -1;
        private StagSkill skill;
        private IntVec3 skillAim = IntVec3.Invalid;
        private int resolveAt = -1;
        private int nextSkillTick = -1;
        private int nextChargeTick = -1;
        private int nextIceTick = -1;
        private int nextRootsTick = -1;
        private List<IntVec3> skillCells = new List<IntVec3>();
        private List<IntVec3> chargePath = new List<IntVec3>();
        private HashSet<int> chargeHits = new HashSet<int>();
        private int chargeStep;
        private int Now => Find.TickManager.TicksGame;

        public Thing AITarget => currentTarget;
        public bool IsCastingRune => Now < runeWarnUntil;
        public bool IsBusyCasting => IsCastingRune || skill != StagSkill.None;

        protected override void Tick()
        {
            base.Tick();
            if (Dead || Map == null)
            {
                return;
            }
            if (Downed || stances?.stunner?.Stunned == true)
            {
                if (skill != StagSkill.None)
                {
                    EndSkill();
                }
                return;
            }
            if (nextRuneTick < 0)
            {
                nextRuneTick = Now + StagRune.Interval;
                nextSkillTick = Now + 90;
            }
            if (skill != StagSkill.None)
            {
                AdvanceSkill();
                return;
            }
            if (IsCastingRune)
            {
                return;
            }
            if (Now >= nextTargetScanTick || currentTarget != null && !BossSkillGeometry.IsEnemy(this, currentTarget))
            {
                nextTargetScanTick = Now + 30;
                currentTarget = BossSkillGeometry.FindNearestEnemy(this);
            }
            if (currentTarget == null)
            {
                return;
            }
            if (Now >= nextRuneTick)
            {
                nextRuneTick = Now + StagRune.Interval;
                SpawnRuneAt(Map, currentTarget.Position);
                return;
            }
            if (Now >= nextSkillTick && currentTarget is Pawn)
            {
                nextSkillTick = Now + 15;
                TryBeginSkill();
            }
        }

        private void TryBeginSkill()
        {
            IntVec3 target = currentTarget.Position;
            float distance = Position.DistanceTo(target);
            if (distance > StagSkills.RootsRange || !GenSight.LineOfSight(Position, target, Map, true))
            {
                return;
            }
            int beforeRune = nextRuneTick - Now;
            if (Now >= nextChargeTick && distance >= 4f && distance <= StagSkills.ChargeRange
                && beforeRune > StagSkills.ChargeWarn + StagSkills.ChargeRange * 2 * StagSkills.ChargeStep
                && PrepareCharge(target))
            {
                nextChargeTick = Now + StagSkills.ChargeCooldown;
                BeginSkill(StagSkill.Charge, target, StagSkills.ChargeWarn);
                return;
            }
            if (Now >= nextIceTick && distance > 0f && distance <= StagSkills.IceRange
                && beforeRune > StagSkills.IceWarn)
            {
                // 90 度扇形，不越过墙角。预警后只会缩小，不随目标转向。
                Vector3 forward = (target - Position).ToVector3().normalized;
                skillCells = BossSkillGeometry.DiscCells(Map, Position, StagSkills.IceRange);
                skillCells.RemoveAll(c => c == Position || Vector3.Dot((c - Position).ToVector3().normalized, forward) < 0.7071f
                    || !GenSight.LineOfSight(Position, c, Map, true));
                nextIceTick = Now + StagSkills.IceCooldown;
                BeginSkill(StagSkill.IceWave, target, StagSkills.IceWarn);
                return;
            }
            if (Now >= nextRootsTick && beforeRune > StagSkills.RootsWarn + StagSkills.RootsDuration)
            {
                skillCells = BossSkillGeometry.DiscCells(Map, target, StagSkills.RootsRadius);
                skillCells.RemoveAll(c => !GenSight.LineOfSight(target, c, Map, true));
                nextRootsTick = Now + StagSkills.RootsCooldown;
                BeginSkill(StagSkill.Roots, target, StagSkills.RootsWarn);
            }
        }

        private bool PrepareCharge(IntVec3 target)
        {
            Vector3 direction = (target - Position).ToVector3().normalized;
            IntVec3 end = Position + new IntVec3(Mathf.RoundToInt(direction.x * StagSkills.ChargeRange),
                0, Mathf.RoundToInt(direction.z * StagSkills.ChargeRange));
            IntVec3 side = Mathf.Abs(direction.x) >= Mathf.Abs(direction.z) ? IntVec3.North : IntVec3.East;
            chargePath.Clear();
            skillCells.Clear();
            foreach (IntVec3 cell in BossSkillGeometry.Line(Position, end))
            {
                if (!CanChargeThrough(cell))
                {
                    break;
                }
                chargePath.Add(cell);
                for (int offset = -1; offset <= 1; offset++)
                {
                    IntVec3 hit = cell + side * offset;
                    if (hit != Position && hit.InBounds(Map) && !skillCells.Contains(hit)
                        && GenSight.LineOfSight(Position, hit, Map, true))
                    {
                        skillCells.Add(hit);
                    }
                }
            }
            return chargePath.Count >= 3 && skillCells.Contains(target);
        }

        private bool CanChargeThrough(IntVec3 cell) =>
            cell.InBounds(Map) && cell.WalkableBy(Map, this) && cell.GetDoor(Map)?.Open != false;

        private void BeginSkill(StagSkill selected, IntVec3 target, int warning)
        {
            skill = selected;
            skillAim = target;
            resolveAt = Now + warning;
            BossSkillGeometry.StopPursuit(this);
            rotationTracker?.FaceCell(target);
            BossSkillFx.PlaySoundAt("Pawn_Deer_Angry", this);
        }

        private void AdvanceSkill()
        {
            if (Now < resolveAt)
            {
                rotationTracker?.FaceCell(skillAim);
                return;
            }
            if (skill == StagSkill.Charge)
            {
                TickCharge();
                return;
            }

            bool ice = skill == StagSkill.IceWave;
            IntVec3 origin = ice ? Position : skillAim;
            skillCells.RemoveAll(c => !GenSight.LineOfSight(origin, c, Map, true));
            HediffDef status = DefDatabase<HediffDef>.GetNamed(ice ? "Botania_StagChill" : "Botania_StagRoots");
            BossSkillGeometry.ApplyHediffInCells(Map, Faction, skillCells, status,
                ice ? 180 : StagSkills.RootsDuration, status.defName);
            List<Pawn> victims = new List<Pawn>();
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
            {
                if (BossSkillGeometry.IsEnemy(this, p) && skillCells.Contains(p.Position))
                {
                    victims.Add(p);
                }
            }
            foreach (Pawn p in victims)
            {
                if (ice)
                {
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, StagSkills.IceDamage, 0.2f, -1f, this));
                }
                else
                {
                    BossSkillFx.AttachMote("Botania_Mote_GaiaRoots", p, Vector3.zero);
                }
            }
            if (ice)
            {
                BossSkillFx.PlaySoundAt("EmergeFromWater", this);
                for (int i = 0; i < skillCells.Count; i += 5)
                {
                    FleckMaker.ThrowDustPuffThick(skillCells[i].ToVector3Shifted(), Map, 1.2f, new Color(0.57f, 0.9f, 1f));
                }
            }
            else
            {
                BossSkillFx.SpawnMotesAlong(skillCells, Map, "Botania_Mote_TurretManaSpark", 2, 0.8f);
            }
            EndSkill();
        }

        private void TickCharge()
        {
            if (Now < resolveAt + chargeStep * StagSkills.ChargeStep)
            {
                return;
            }
            if (chargeStep >= chargePath.Count || !CanChargeThrough(chargePath[chargeStep])
                || !Position.AdjacentTo8Way(chargePath[chargeStep]))
            {
                EndSkill();
                return;
            }

            IntVec3 step = chargePath[chargeStep++];
            // 按实际冲锋进度逐格命中。伤害或击退会改变原格内容，先保留受击者快照。
            List<Pawn> victims = new List<Pawn>();
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Position.DistanceTo(step) <= 1f && skillCells.Contains(p.Position)
                    && BossSkillGeometry.IsEnemy(this, p) && chargeHits.Add(p.thingIDNumber))
                {
                    victims.Add(p);
                }
            }
            foreach (Pawn p in victims)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, StagSkills.ChargeDamage, 0.25f, -1f, this));
                if (!p.Dead && !p.Downed && p.Map == Map)
                {
                    KnockAside(p, step);
                }
            }
            if (step.GetFirstPawn(Map) != null)
            {
                EndSkill();
                return;
            }
            rotationTracker?.FaceCell(step);
            Position = step;
            Notify_Teleported(endCurrentJob: false, resetTweenedPos: false);
            FleckMaker.ThrowDustPuff(step, Map, 1.2f);
            if (chargeStep >= chargePath.Count)
            {
                EndSkill();
            }
        }

        private void KnockAside(Pawn p, IntVec3 step)
        {
            IntVec3 dir = step - Position;
            IntVec3 side = new IntVec3(-dir.z, 0, dir.x);
            for (int sign = 1; sign >= -1; sign -= 2)
            {
                IntVec3 cell = p.Position + side * sign;
                if (cell.InBounds(Map) && cell.StandableBy(Map, p) && cell.GetFirstPawn(Map) == null
                    && cell.GetDoor(Map) == null && !chargePath.Contains(cell))
                {
                    p.Position = cell;
                    p.Notify_Teleported();
                    break;
                }
            }
        }

        private void EndSkill()
        {
            skill = StagSkill.None;
            skillCells.Clear();
            chargePath.Clear();
            chargeHits.Clear();
            chargeStep = 0;
            resolveAt = -1;
            nextSkillTick = Now + StagSkills.Recovery;
            nextTargetScanTick = Now;
        }

        public bool TryGetTelegraph(out List<IntVec3> cells, out Color color)
        {
            cells = skillCells;
            Color bright = skill switch
            {
                StagSkill.IceWave => new Color(0.38f, 0.9f, 1f),
                StagSkill.Roots => new Color(0.48f, 1f, 0.35f),
                _ => new Color(1f, 0.38f, 0.16f)
            };
            color = BossSkillFx.BlinkColor(bright, Color.Lerp(bright, Color.white, 0.6f), 24);
            return skill != StagSkill.None && !Downed && cells.Count > 0;
        }


        /// <summary>在指定格放一座法阵，常规施法和调试按钮共用。</summary>
        private void SpawnRuneAt(Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map))
            {
                return;
            }
            GroundTelegraph.Add(map, cell, StagRune.WarnTicks,
                StagRune.RuneTexture, StagRune.DiameterCells,
                StagRune.StartColor, StagRune.EndColor, 1f,
                ResolveTelegraph, StagRune.ImpactTicks, StagRune.ImpactTexture);
            runeWarnUntil = Now + StagRune.WarnTicks;
            BossSkillGeometry.StopPursuit(this);
        }

        /// <summary>法阵到点爆炸：35 点伤害、半径 3 格。</summary>
        public void ResolveTelegraph(Map map, IntVec3 cell)
        {
            // ignoredThings 传自己：爆炸不该伤到放法阵的鹿。
            // 命名参数写法已用编译探针验证（ignoredThings 是第 24 个参数）。
            GenExplosion.DoExplosion(cell, map, StagRune.Radius, DamageDefOf.Bomb, this,
                (int)StagRune.Damage,
                ignoredThings: new List<Thing> { this });
        }

        // ================= 开发者调试按钮 =================

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            // 技能调试按钮只给开发者：必须同时开开发者模式和 god mode（与盖亚一致）。
            if (!Prefs.DevMode || !DebugSettings.godMode)
            {
                yield break;
            }

            yield return StagRuneGizmo();
        }

        /// <summary>调试按钮：点一下再点地图任意格，在该格放一座爆炸法阵。</summary>
        private Command_Target StagRuneGizmo()
        {
            Texture2D icon = ContentFinder<Texture2D>.Get(StagRune.RuneTexture);
            Command_Target cmd = new Command_Target
            {
                defaultLabel = "Botania.StagRune.Label".Translate(),
                defaultDesc = "Botania.StagRune.Desc".Translate(),
                icon = icon,
                targetingParams = new TargetingParameters
                {
                    canTargetLocations = true,
                    canTargetPawns = false,
                    canTargetBuildings = false,
                    canTargetAnimals = false,
                    canTargetMechs = false,
                    canTargetSelf = false
                }
            };
            cmd.action = ti =>
            {
                if (ti.IsValid && Map != null)
                {
                    SpawnRuneAt(Map, ti.Cell);
                }
            };
            return cmd;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref stagTalismanDropped, "stagTalismanDropped", false);
            Scribe_References.Look(ref currentTarget, "stagTarget");
            Scribe_Values.Look(ref nextTargetScanTick, "stagNextScan", -1);
            Scribe_Values.Look(ref nextRuneTick, "stagNextRune", -1);
            Scribe_Values.Look(ref runeWarnUntil, "stagRuneWarnUntil", -1);
            Scribe_Values.Look(ref skill, "stagSkill", StagSkill.None);
            Scribe_Values.Look(ref skillAim, "stagAim", IntVec3.Invalid);
            Scribe_Values.Look(ref resolveAt, "stagResolveAt", -1);
            Scribe_Values.Look(ref nextSkillTick, "stagNextSkill", -1);
            Scribe_Values.Look(ref nextChargeTick, "stagNextCharge", -1);
            Scribe_Values.Look(ref nextIceTick, "stagNextIce", -1);
            Scribe_Values.Look(ref nextRootsTick, "stagNextRoots", -1);
            Scribe_Values.Look(ref chargeStep, "stagChargeStep");
            Scribe_Collections.Look(ref skillCells, "stagCells", LookMode.Value);
            Scribe_Collections.Look(ref chargePath, "stagPath", LookMode.Value);
            Scribe_Collections.Look(ref chargeHits, "stagHits", LookMode.Value);
            skillCells ??= new List<IntVec3>();
            chargePath ??= new List<IntVec3>();
            chargeHits ??= new HashSet<int>();
        }

        // ---------------- 击杀掉落护符 ----------------

        /// <summary>
        /// 击杀时掉落一枚护符（阿尔夫海姆之鹿 → Botania_TalismanElf）。
        ///
        /// 为什么挂在 Kill 上而不是 Tick：Pawn 死亡后会被 Corpse 替换并离开地图，
        /// Tick 不再执行，写在 tick 里的掉落永远不会触发（盖亚 Boss 那边实测踩过）。
        /// </summary>
        private bool stagTalismanDropped;

        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            Map map = Map;
            IntVec3 pos = Position;
            bool already = stagTalismanDropped;
            stagTalismanDropped = true;
            base.Kill(dinfo, exactCulprit);
            if (!already)
            {
                BossTalismanDrop.SpawnOne(map, pos, "Botania_TalismanElf");
            }
        }

        
    }
}
