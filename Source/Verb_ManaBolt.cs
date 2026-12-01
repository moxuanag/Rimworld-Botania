using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// 魔力弹的发射逻辑：开火前先扣 50 魔力。
    /// 扣不出来就不开火（并把原因提示给玩家），而不是打出一发空气弹。
    /// </summary>
    public class Verb_ManaBolt : Verb_Shoot
    {
        private const int WarnIntervalTicks = 180;

        private int lastWarnTick = -99999;

        /// <summary>
        /// 点得太远时原版是静默丢弃，玩家只会觉得"没反应"。
        /// 这里给一条明确提示，和技能那边的"超出施法范围"保持一致。
        /// </summary>
        public override void OrderForceTarget(LocalTargetInfo target)
        {
            Pawn caster = CasterPawn;
            if (caster == null || !target.IsValid)
            {
                base.OrderForceTarget(target);
                return;
            }
            if (!CanHitTargetFrom(caster.Position, target))
            {
                if (Find.TickManager != null && Find.TickManager.TicksGame - lastWarnTick > WarnIntervalTicks)
                {
                    lastWarnTick = Find.TickManager.TicksGame;
                    Messages.Message(
                        "Botania.BoltOutOfRange".Translate(EffectiveRange.ToString("F0")),
                        MessageTypeDefOf.RejectInput, false);
                }
                return;
            }
            base.OrderForceTarget(target);
        }

        /// <summary>
        /// [T13] 这里**不能**用「魔力不够就让 Available() 返回 false」来实现「不再重试」。
        ///
        /// 踩过的坑（栈溢出 0xc00000fd，狩猎时必崩）：
        ///   JobDriver_Hunt 的 toil 顺序里有一对循环——
        ///     gotoCastPos = Toils_Combat.GotoCastPosition(...)         （JobDriver_Hunt.cs:87）
        ///     ...
        ///     Toils_Jump.JumpIfTargetNotHittable(TargetIndex.A, gotoCastPos)  （:99）
        ///   JumpIfTargetNotHittable 的判定是
        ///     `curJob.verbToUse == null || !IsStillUsableBy(actor) || !CanHitTarget(target)`
        ///     （Toils_Jump.cs:57-66），而 Verb.IsStillUsableBy 第一行就是 `if (!Available()) return false;`
        ///     （Verse/Verb.cs:263-266）。
        ///   于是 Available() 恒 false 时，这个 toil 每次都判定「打不到」→ JumpToToil 跳回 gotoCastPos；
        ///   而 Toils_Jump 生成的 toil 是 Instant 完成模式，TryActuallyStartNextToil 结尾会
        ///   同步递归调用 ReadyForNextToil（Verse/JobDriver.cs:565-568），
        ///   所以跳转不是下一帧重来，而是在**同一个调用栈里**一层层压下去，直到栈耗尽。
        ///
        /// 所以 Available() 保持原版语义（= base.Available()，只看燃料/装备角色限制）。
        /// 「魔力不够时不反复开火」改由 TryCastShot 返回 false 实现——那条路径不会递归：
        ///   TryCastNextBurstShot 在 TryCastShot 失败时把 burstShotsLeft 置 0 并回到 Idle
        ///   （Verse/Verb.cs:517-520），狩猎随后按 FailOn(5000 tick) 超时结束。
        /// 提示也不再弹窗（见下），因此不会刷屏。
        /// </summary>
        public override bool Available()
        {
            // [T13] 递归守卫：万一别的路径造成重入，这里挡住而不是让进程崩掉。
            if (availableDepth > 4)
            {
                Log.ErrorOnce("[Botania] Verb_ManaBolt.Available() 递归深度异常，已强制返回 true。请把这条日志发给作者。",
                    GetType().GetHashCode() ^ 0x5B17);
                return true;
            }
            availableDepth++;
            try
            {
                return base.Available();
            }
            finally
            {
                availableDepth--;
            }
        }

        private int availableDepth;

        protected override bool TryCastShot()
        {
            CompManaWeapon weapon = FindWeapon();
            if (weapon == null)
            {
                // 不是以法杖形态使用（比如 NPC 或其他情况），走原版逻辑
                return base.TryCastShot();
            }

            float cost = weapon.Props.manaPerShot;
            if (!weapon.TrySpend(cost))
            {
                // [T13] 魔力不够这一发：返回 false 让本次射击失败，并**结束当前工作**。
                //
                // 为什么必须结束工作，而不能只返回 false：
                //   狩猎/战斗的 toil 会在 TryCastShot 失败后继续循环重试，直到 JobDriver_Hunt
                //   的 FailOn(TicksGame > jobStartTick + 5000)（:87/:100）超时为止——
                //   那期间小人站着不动、每 0.5 秒试一次，白耗 5 秒。
                //   直接结束工作，小人立刻去做别的事。
                //
                // 为什么用 EndCurrentJob 而不是别的：
                //   Toils_Combat.TrySetJobToUseAttackVerb（Toils_Combat.cs:9-24）里
                //   「拿不到 verb」的既有写法就是 actor.jobs.EndCurrentJob(JobCondition.Incompletable)，
                //   这里沿用同一语义（打不了 → 这个工作做不下去）。
                //   注意：这条路径**不经过** JumpIfTargetNotHittable 的 toil 跳转，
                //   所以不会触发 Toils_Jump + Instant toil 的递归栈溢出（见 Available() 的注释）。
                Pawn caster = CasterPawn;
                if (caster != null && caster.jobs != null && caster.CurJob != null)
                {
                    // [T14] 狩猎 + 未征召 + 附近有池子 → 转去充能，而不是单纯放弃。
                    // 充能工作会占住小人，避免「领任务→放弃→再领」的每 tick 抖动
                    // （工作分配器不看魔力，见 JobDriver_RechargeWand 的类注释）。
                    // 征召模式下这里返回 false，保持原行为：小人改用近战砸。
                    if (JobDriver_RechargeWand.ShouldRechargeInsteadOfGivingUp(caster, weapon))
                    {
                        Thing pool = JobDriver_RechargeWand.FindClosestManaPool(caster, weapon);
                        if (pool != null)
                        {
                            Job recharge = JobMaker.MakeJob(BotaniaJobDefOf.Botania_RechargeWand, pool);
                            caster.jobs.StartJob(
                                recharge,
                                JobCondition.InterruptForced,
                                null,
                                resumeCurJobAfterwards: false,
                                cancelBusyStances: true,
                                null,
                                null,
                                fromQueue: false,
                                canReturnCurJobToPool: false,
                                keepCarryingThingOverride: null,
                                continueSleeping: false,
                                addToJobsThisTick: false);
                            BotaniaDebug.Log($"[Botania] {caster.LabelShort} 法杖没魔，转去 {pool.def?.label} 充能");
                            return false;
                        }
                    }
                    caster.jobs.EndCurrentJob(JobCondition.Incompletable);
                }
                return false;
            }

            bool fired = base.TryCastShot();
            if (!fired)
            {
                // 没真正打出去就把魔力退回去，避免白扣
                weapon.AddMana(cost);
            }
            return fired;
        }

        private CompManaWeapon FindWeapon()
        {
            Pawn pawn = CasterPawn;
            if (pawn == null || pawn.equipment == null)
            {
                return null;
            }
            ThingWithComps primary = pawn.equipment.Primary;
            if (primary == null)
            {
                return null;
            }
            return primary.GetComp<CompManaWeapon>();
        }
    }
}
