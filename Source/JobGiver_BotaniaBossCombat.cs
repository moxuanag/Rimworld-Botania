using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// 新 Boss（魔鹿 / 守望者）共用的行为节点。
    ///
    /// 为什么单独写一个而不是复用 JobGiver_GaiaCombat：
    ///   那个类第一行就是 `pawn as Pawn_GaiaBoss`，非盖亚直接返回 null。
    ///   新 Boss 用它只会「站着不动」。
    ///
    /// 逻辑与盖亚同构（接近 → 站定 → 技能由 Tick 驱动），
    /// 但读的是两个新 Boss 各自的 AITarget / IsBusyCasting / EngageRange。
    /// </summary>
    public class JobGiver_BotaniaBossCombat : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null)
            {
                return null;
            }

            // 施法期间：站定
            if (pawn is Pawn_ElfStag stag)
            {
                return GiveJobFor(pawn, stag.AITarget, stag.IsCastingRune, Pawn_ElfStag.EngageRange);
            }
            if (pawn is Pawn_TerrasteelWarden warden)
            {
                return GiveJobFor(pawn, warden.AITarget, warden.IsBusyCasting, WardenSkills.EngageRange);
            }
            return null;
        }

        private static Job GiveJobFor(Pawn pawn, Thing target, bool busyCasting, float engageRange)
        {
            if (busyCasting)
            {
                return JobMaker.MakeJob(JobDefOf.Wait, 20);
            }
            if (target == null || target.Destroyed || !target.Spawned)
            {
                // 没有目标：原地待命，不游荡
                return JobMaker.MakeJob(JobDefOf.Wait, 60);
            }
            float dist = target.Position.DistanceTo(pawn.Position);
            if (dist <= engageRange)
            {
                // 已经在交战距离内：站定让技能放出来
                return JobMaker.MakeJob(JobDefOf.Wait, 30);
            }

            Map map = pawn.Map;
            // 不能走到目标所在格（被目标占着，永远不可达），走到它旁边
            IntVec3 dest = CellFinder.RandomClosewalkCellNear(target.Position, map, 2,
                c => c.Walkable(map) && !c.Fogged(map) && c != target.Position);

            if (!dest.IsValid
                || !pawn.CanReach(new LocalTargetInfo(dest), PathEndMode.OnCell, Danger.Deadly, true, true))
            {
                // 走不到：找一个朝目标方向、自己走得到的中转格逐步靠近
                IntVec3 staging = FindStagingCell(pawn, target);
                if (staging.IsValid)
                {
                    return JobMaker.MakeJob(JobDefOf.Goto, staging);
                }
                return JobMaker.MakeJob(JobDefOf.Wait, 30);
            }

            return JobMaker.MakeJob(JobDefOf.Goto, dest);
        }

        /// <summary>目标不可达时找一个「朝目标方向、自己走得到」的中转格。</summary>
        private static IntVec3 FindStagingCell(Pawn pawn, Thing target)
        {
            Map map = pawn.Map;
            IntVec3 origin = pawn.Position;
            IntVec3 toward = target.Position - origin;
            if (toward.LengthHorizontal <= 0)
            {
                return IntVec3.Invalid;
            }
            float len = toward.LengthHorizontal;
            for (int step = 10; step >= 2; step--)
            {
                float scale = System.Math.Min(1f, step / len);
                IntVec3 candidate = new IntVec3(
                    origin.x + UnityEngine.Mathf.RoundToInt(toward.x * scale),
                    0,
                    origin.z + UnityEngine.Mathf.RoundToInt(toward.z * scale));
                if (!candidate.InBounds(map) || !candidate.Walkable(map))
                {
                    continue;
                }
                if (pawn.CanReach(new LocalTargetInfo(candidate), PathEndMode.OnCell, Danger.Deadly, true, true))
                {
                    return candidate;
                }
            }
            return IntVec3.Invalid;
        }
    }
}
