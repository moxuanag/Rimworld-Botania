using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>追击交给寻路系统，施法和近战连段由各自的 Pawn 控制。</summary>
    public class JobGiver_BotaniaBossCombat : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
            {
                return null;
            }

            if (pawn is Pawn_ElfStag stag)
            {
                Thing target = stag.AITarget;
                if (stag.IsBusyCasting || !BossSkillGeometry.IsEnemy(pawn, target)
                    || !pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                {
                    return JobMaker.MakeJob(JobDefOf.Wait, 15);
                }
                Job melee = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
                melee.expiryInterval = 90;
                melee.maxNumMeleeAttacks = 1;
                return melee;
            }

            if (pawn is Pawn_TerrasteelWarden warden)
            {
                Thing target = warden.AITarget;
                if (warden.IsBusyCasting || !BossSkillGeometry.IsEnemy(pawn, target)
                    || warden.CanAttackFromHere(target))
                {
                    return JobMaker.MakeJob(JobDefOf.Wait, 15);
                }
                IntVec3 dest = CellFinder.RandomClosewalkCellNear(target.Position, pawn.Map, 2,
                    c => c != target.Position && c != pawn.Position && !c.Fogged(pawn.Map)
                        && c.StandableBy(pawn.Map, pawn) && pawn.CanReach(c, PathEndMode.OnCell, Danger.Deadly));
                if (dest.IsValid && dest != target.Position && dest != pawn.Position)
                {
                    // 接近时定期重新追踪移动目标。进入射程时 BeginSkill 会立即打断移动。
                    return JobMaker.MakeJob(JobDefOf.Goto, dest, 90);
                }
                return JobMaker.MakeJob(JobDefOf.Wait, 30);
            }
            return null;
        }
    }
}
