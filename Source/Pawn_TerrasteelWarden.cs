using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// 泰拉守望者使用自有的铳和大剑。武器跟随姿态切换，不占装备槽，也不会掉落给玩家。
    /// 远程蓄力射击，敌人近身时挥剑四次再后跳。跳跃只位移，落点不造成伤害。
    /// </summary>
    public class Pawn_TerrasteelWarden : Pawn
    {
        private Thing currentTarget;
        private int nextTargetScanTick = -1;
        private WardenSkill currentSkill;
        private IntVec3 aim = IntVec3.Invalid;
        private IntVec3 leapOrigin = IntVec3.Invalid;
        private List<IntVec3> skillCells = new List<IntVec3>();
        private int resolveAt = -1;
        private int nextShotTick = -1;
        private int nextSlashTick = -1;
        private int nextLeapTick = -1;
        private int swings;
        private bool bladeDrawn;
        private int lastStrikeTick = -100;
        private static Material gunMat;
        private static Material bladeMat;

        private int Now => Find.TickManager.TicksGame;
        public bool IsBusyCasting => currentSkill != WardenSkill.None;
        public Thing AITarget => currentTarget;
        public WardenSkill CurrentSkill => currentSkill;

        // 握点比重甲图心低 0.05 格，武器和枪口共用这个锚点。
        private Vector3 WeaponOrigin(Vector3 drawLoc) =>
            drawLoc + BossSkillFx.BodyOffset(this) + Vector3.back * 0.05f;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (respawningAfterLoad)
            {
                // 旧版破盾或读档时可能留下没有期限的钢之壁减伤。
                HediffDef wall = DefDatabase<HediffDef>.GetNamedSilentFail("Botania_WardenBulwark");
                Hediff stale = wall == null ? null : health?.hediffSet.GetFirstHediffOfDef(wall);
                if (stale != null)
                {
                    health.RemoveHediff(stale);
                }
            }
        }

        public bool CanAttackFromHere(Thing target) =>
            BossSkillGeometry.IsEnemy(this, target)
            && Position.DistanceTo(target.Position) <= WardenSkills.GunRange
            && GenSight.LineOfSightToThing(Position, target, Map, true);

        protected override void Tick()
        {
            base.Tick();
            if (Dead || Map == null)
            {
                return;
            }
            if (Downed || stances?.stunner?.Stunned == true)
            {
                if (IsBusyCasting)
                {
                    EndSkill();
                }
                swings = 0;
                return;
            }
            if (currentSkill == WardenSkill.Leap)
            {
                AdvanceLeap();
                return;
            }

            if (currentTarget != null && !BossSkillGeometry.IsEnemy(this, currentTarget))
            {
                EndSkill();
                nextTargetScanTick = Now;
            }
            if (Now >= nextTargetScanTick && currentSkill != WardenSkill.Slash)
            {
                nextTargetScanTick = Now + 15;
                currentTarget = BossSkillGeometry.FindNearestEnemy(this);
            }

            if (!CanAttackFromHere(currentTarget))
            {
                bladeDrawn = false;
                swings = 0;
                if (IsBusyCasting)
                {
                    EndSkill();
                }
                return;
            }

            bool close = Position.DistanceTo(currentTarget.Position) <= WardenSkills.MeleeRange;
            if (close != bladeDrawn)
            {
                // 贴身打断瞄准；退出近战范围时不隔空补刀。
                EndSkill();
                bladeDrawn = close;
                swings = 0;
            }

            if (IsBusyCasting)
            {
                rotationTracker?.FaceCell(aim);
                if (Now >= resolveAt)
                {
                    ResolveAttack();
                }
                return;
            }
            rotationTracker?.FaceTarget(currentTarget);
            if (close && swings >= WardenSkills.ComboLength)
            {
                TryBeginLeap(currentTarget.Position);
                return;
            }
            if (Now < (close ? nextSlashTick : nextShotTick))
            {
                return;
            }
            BeginSkill(close ? WardenSkill.Slash : WardenSkill.Shoot, currentTarget.Position,
                close ? WardenSkills.SlashWindup : WardenSkills.AimTicks);
        }

        private void BeginSkill(WardenSkill skill, IntVec3 target, int duration)
        {
            currentSkill = skill;
            aim = target;
            resolveAt = Now + duration;
            skillCells = skill == WardenSkill.Leap
                ? BossSkillGeometry.DiscCells(Map, target, 1.5f)
                : BossSkillGeometry.Line(Position, target);
            BossSkillGeometry.StopPursuit(this);
        }

        private void EndSkill()
        {
            currentSkill = WardenSkill.None;
            skillCells.Clear();
            resolveAt = -1;
            leapOrigin = IntVec3.Invalid;
        }

        private void ResolveAttack()
        {
            Thing target = currentTarget;
            bool slash = currentSkill == WardenSkill.Slash;
            EndSkill();
            lastStrikeTick = Now;
            if (!slash)
            {
                // 朝预警位置发射真弹丸。允许侧移躲避，沿途掩体和护盾由原版处理。
                nextShotTick = Now + WardenSkills.ShotInterval - WardenSkills.AimTicks;
                if (!GenSight.LineOfSight(Position, aim, Map, true))
                {
                    return;
                }
                ThingDef bolt = DefDatabase<ThingDef>.GetNamed("Botania_TerrasteelBolt");
                Projectile shot = (Projectile)GenSpawn.Spawn(bolt, Position, Map);
                // 原版对仅指定格子的弹丸会再掷一次误伤概率。未躲开时按瞄准命中处理。
                LocalTargetInfo destination = target.Position == aim
                    ? new LocalTargetInfo(target) : new LocalTargetInfo(aim);
                shot.Launch(this, destination, target, ProjectileHitFlags.All);
                BossSkillFx.PlaySoundAt("Shot_ChargeRifle", this, 0.8f);
                Vector3 muzzle = WeaponOrigin(DrawPos) + (aim.ToVector3Shifted() - Position.ToVector3Shifted()).normalized * 0.95f;
                BossSkillFx.SpawnMote("Botania_Mote_TurretFlash", Map, muzzle, 0.85f);
                return;
            }

            nextSlashTick = Now + WardenSkills.SlashInterval - WardenSkills.SlashWindup;
            swings++;
            if (target.Position == aim)
            {
                BossSkillFx.PlaySoundAt("MeleeHit_Metal_Sharp", this);
                target.TakeDamage(new DamageInfo(DamageDefOf.Cut, WardenSkills.SwordDamage,
                    WardenSkills.SwordArmorPen, (aim - Position).AngleFlat, this,
                    weapon: DefDatabase<ThingDef>.GetNamed("Botania_TerraBlade")));
            }
            if (Spawned && !Dead && !Downed && swings >= WardenSkills.ComboLength)
            {
                TryBeginLeap(aim);
            }
        }

        private void TryBeginLeap(IntVec3 enemy)
        {
            // 冷却期间收剑，避免贴身时在同一个连段里继续砍出第五、第六刀。
            if (Now < nextLeapTick)
            {
                return;
            }
            swings = 0;
            IntVec3 landing = FindLanding(enemy);
            if (!landing.IsValid)
            {
                // 密闭房间里没有合法落点，下一轮连斩后再试。
                return;
            }
            leapOrigin = Position;
            BeginSkill(WardenSkill.Leap, landing, WardenSkills.LeapWindup + WardenSkills.LeapFlight);
        }

        private IntVec3 FindLanding(IntVec3 enemy)
        {
            Vector3 away = (Position.ToVector3Shifted() - enemy.ToVector3Shifted()).normalized;
            if (away.sqrMagnitude < 0.01f)
            {
                away = Vector3.forward;
            }
            // 先找正后方，再检查两侧；无十格空间时逐步缩短，绝不穿墙。
            for (int distance = WardenSkills.LeapRange; distance >= 4; distance--)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float degrees = ((i + 1) / 2) * (i % 2 == 0 ? 22.5f : -22.5f);
                    Vector3 offset = away.RotatedBy(degrees) * distance;
                    IntVec3 cell = Position + new IntVec3(Mathf.RoundToInt(offset.x), 0, Mathf.RoundToInt(offset.z));
                    if (cell.DistanceTo(Position) <= WardenSkills.LeapRange && CanLand(cell))
                    {
                        return cell;
                    }
                }
            }
            return IntVec3.Invalid;
        }

        private bool CanLand(IntVec3 cell)
        {
            Map map = Map;
            if (!cell.InBounds(map) || !cell.StandableBy(map, this) || cell.Fogged(map)
                || cell.GetFirstPawn(map) != null || cell.GetDoor(map) != null
                || !GenSight.LineOfSight(Position, cell, map, true)
                || !this.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
            {
                return false;
            }
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Position.DistanceTo(cell) <= 3f && BossSkillGeometry.IsEnemy(this, pawn))
                {
                    return false;
                }
            }
            return true;
        }

        private void AdvanceLeap()
        {
            if (Position != leapOrigin || !aim.IsValid)
            {
                EndSkill();
                return;
            }
            if (Now == resolveAt - WardenSkills.LeapFlight)
            {
                FleckMaker.ThrowDustPuff(Position, Map, 1.8f);
            }
            if (Now < resolveAt)
            {
                return;
            }
            IntVec3 landing = aim;
            bool canLand = CanLand(landing);
            EndSkill();
            if (canLand)
            {
                Position = landing;
                Notify_Teleported();
                FleckMaker.ThrowDustPuff(Position, Map, 1.8f);
                nextLeapTick = Now + WardenSkills.LeapCooldown;
                bladeDrawn = false;
                nextTargetScanTick = Now;
            }
            nextShotTick = Now + 15;
        }

        public bool TryGetTelegraph(out List<IntVec3> cells, out Color color)
        {
            cells = skillCells;
            color = currentSkill == WardenSkill.Leap
                ? new Color(0.4f, 1f, 0.85f, 0.85f)
                : new Color(1f, 0.62f, 0.13f, 0.8f);
            return IsBusyCasting && !Downed && cells.Count > 0;
        }

        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            if (currentSkill == WardenSkill.Leap && leapOrigin.IsValid && aim.IsValid)
            {
                float t = Mathf.Clamp01(1f - (resolveAt - Now) / (float)WardenSkills.LeapFlight);
                drawLoc += (aim - leapOrigin).ToVector3() * t;
                drawLoc.z += 4f * 1.6f * t * (1f - t);
            }
            base.DynamicDrawPhaseAt(phase, drawLoc, flip);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (!Spawned || Dead || Downed || !BossSkillGeometry.IsEnemy(this, currentTarget))
            {
                return;
            }
            IntVec3 focus = currentSkill == WardenSkill.Shoot || currentSkill == WardenSkill.Slash
                ? aim : currentTarget.Position;
            Vector3 dir = (focus.ToVector3Shifted() - Position.ToVector3Shifted()).normalized;
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector3.back;
            }
            float facing = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            bool left = dir.x < 0f;
            float follow = Mathf.Clamp01(1f - (Now - lastStrikeTick) / 16f);
            Vector3 hand = WeaponOrigin(drawLoc);
            hand.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Mesh mesh = MeshPool.plane10;
            Material mat;
            float angle;
            float size;
            if (bladeDrawn)
            {
                bladeMat ??= MaterialPool.MatFrom("Things/Item/Equipment/WeaponMelee/Botania/TerrasteelSword", ShaderDatabase.Transparent);
                mat = bladeMat;
                size = 1.65f;
                float windup = currentSkill == WardenSkill.Slash
                    ? Mathf.Clamp01(1f - (resolveAt - Now) / (float)WardenSkills.SlashWindup) : 0f;
                float swing = (left ? -1f : 1f) * (40f + 45f * windup - 110f * follow);
                Vector3 axis = dir.RotatedBy(swing);
                hand += axis * 0.54f;
                angle = facing + swing - 36f;
            }
            else
            {
                gunMat ??= MaterialPool.MatFrom("Things/Item/Equipment/WeaponRanged/Botania/TerrasteelGun", ShaderDatabase.Transparent);
                mat = gunMat;
                size = 1.25f;
                mesh = left ? MeshPool.plane10Flip : MeshPool.plane10;
                hand += dir * (0.47f - 0.16f * follow);
                angle = facing + (left ? 90f : -90f);
            }
            Matrix4x4 matrix = default;
            matrix.SetTRS(hand, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(size, 1f, size));
            Graphics.DrawMesh(mesh, matrix, mat, 0);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref currentTarget, "wardenTarget");
            Scribe_Values.Look(ref nextTargetScanTick, "wardenNextScan", -1);
            Scribe_Values.Look(ref currentSkill, "wardenAction", WardenSkill.None);
            Scribe_Values.Look(ref aim, "wardenAim", IntVec3.Invalid);
            Scribe_Values.Look(ref leapOrigin, "wardenLeapOrigin", IntVec3.Invalid);
            Scribe_Collections.Look(ref skillCells, "wardenCells", LookMode.Value);
            skillCells ??= new List<IntVec3>();
            Scribe_Values.Look(ref resolveAt, "wardenResolveAt", -1);
            Scribe_Values.Look(ref nextShotTick, "wardenNextShot", -1);
            Scribe_Values.Look(ref nextSlashTick, "wardenNextSlash", -1);
            Scribe_Values.Look(ref nextLeapTick, "wardenNextLeap", -1);
            Scribe_Values.Look(ref swings, "wardenSwings");
            Scribe_Values.Look(ref bladeDrawn, "wardenBlade");
            Scribe_Values.Look(ref wardenTalismanDropped, "wardenTalismanDropped", false);
        }

        // ---------------- 击杀掉落护符 ----------------

        /// <summary>
        /// 击杀时掉落一枚护符（泰拉守望者 → Botania_TalismanTerrasteel）。
        ///
        /// 为什么挂在 Kill 上而不是 Tick：Pawn 死亡后会被 Corpse 替换并离开地图，
        /// Tick 不再执行，写在 tick 里的掉落永远不会触发（盖亚 Boss 那边实测踩过）。
        /// </summary>
        private bool wardenTalismanDropped;

        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            Map map = Map;
            IntVec3 pos = Position;
            bool already = wardenTalismanDropped;
            wardenTalismanDropped = true;
            base.Kill(dinfo, exactCulprit);
            if (!already)
            {
                BossTalismanDrop.SpawnOne(map, pos, "Botania_TalismanTerrasteel");
            }
        }
    }
}
