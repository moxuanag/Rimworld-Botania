using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// [T14] 法杖没魔了，去最近的魔力池充能。
    ///
    /// 触发条件（只在这一个场景触发，见 Verb_ManaBolt.TryCastShot）：
    ///   · 当前工作是狩猎（JobDefOf.Hunt）；
    ///   · 手里的法杖付不起这一发；
    ///   · 小人**没有**被征召（征召时保持原行为：改用近战砸）。
    ///
    /// 为什么需要这个 JobDriver：
    ///   工作分配器（WorkGiver_HunterHunt.ShouldSkip → HasHuntingWeapon）只看
    ///   「是不是远程武器 + 伤害健康 + 非爆炸弹」，**完全不看魔力**，
    ///   所以法杖空魔时它仍会反复派同一个狩猎任务。
    ///   不给小人一件「能占住他的事」，就会变成每 tick 领任务→放弃→再领的抖动。
    ///
    /// 充能机制：站到池子旁边就行。CompManaWeapon 在地图组件的驱动下
    /// 每 30 tick 从「小人所在格的魔力网络」抽 12.5 点（见
    /// MapComponent_ManaNetwork.RechargeEquippedWands），所以这里只需要
    /// 「走到池子旁 + 原地等到满」。
    /// </summary>
    public class JobDriver_RechargeWand : JobDriver
    {
        private const TargetIndex PoolInd = TargetIndex.A;

        /// <summary>最长等待时长，防止极端情况（池子空了 / 网络断开）卡死小人。</summary>
        private const int MaxWaitTicks = 2500;

        private const int LogIntervalTicks = 120;

        private Thing Pool => job.GetTarget(PoolInd).Thing;

        private CompManaWeapon Weapon
        {
            get
            {
                Pawn p = pawn;
                if (p == null || p.equipment == null)
                {
                    return null;
                }
                return p.equipment.Primary?.TryGetComp<CompManaWeapon>();
            }
        }

        /// <summary>法杖是不是已经充满了（充到上限就结束，不白等）。</summary>
        private bool WandFull
        {
            get
            {
                CompManaWeapon w = Weapon;
                return w == null || w.Mana >= w.MaxMana - 0.01f;
            }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // 池子不独占：几个人可以同时站旁边充能，所以 reservation 只要成功即可，
            // 不限制同一建筑只能一个人用。
            return pawn.Reserve(job.GetTarget(PoolInd), job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(PoolInd);
            // 池子没了（被拆/被毁）就放弃
            this.FailOn(() => Pool == null || Pool.Destroyed || !Pool.Spawned);
            // 法杖没了（被换掉/丢掉）就没必要充了
            this.FailOn(() => Weapon == null);

            // 1) 走到池子旁边的可交互格
            yield return Toils_Goto.GotoThing(PoolInd, PathEndMode.Touch);

            // 2) 原地等待，直到充满 / 超时 / 被玩家打断
            Toil wait = new Toil();
            wait.defaultCompleteMode = ToilCompleteMode.Delay;
            wait.defaultDuration = MaxWaitTicks;
            wait.tickAction = () =>
            {
                if (WandFull)
                {
                    ReadyForNextToil();
                    return;
                }
                if (Find.TickManager.TicksGame % LogIntervalTicks == 0)
                {
                    CompManaWeapon w = Weapon;
                    BotaniaDebug.Log($"[Botania] 充能中：{pawn.LabelShort} 在 {Pool?.def?.label} 旁，"
                        + $"杖内 {w?.Mana:F0}/{w?.MaxMana:F0}");
                }
            };
            wait.WithProgressBar(PoolInd, () =>
            {
                CompManaWeapon w = Weapon;
                if (w == null || w.MaxMana <= 0f)
                {
                    return 0f;
                }
                return w.Mana / w.MaxMana;
            });
            yield return wait;
        }

        /// <summary>
        /// 找一个能给这把法杖充能的魔力池：必须已连入网络（有池子才算有效网络）、
        /// 网络里还有魔力、且小人能走过去。
        ///
        /// 用 ClosestThing_Global_Reachable（GenClosest.cs:234）而不是 ClosestThingReachable：
        /// 后者要 ThingRequest，而我们要按「有没有 CompManaStorage」筛，
        /// 用 listerThings 的自定义集合 + 可达性判定更直接。
        /// </summary>
        public static Thing FindClosestManaPool(Pawn pawn, CompManaWeapon weapon)
        {
            if (pawn == null || weapon == null || pawn.Map == null)
            {
                return null;
            }
            Map map = pawn.Map;
            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }
            MapComponent_ManaNetwork network = map.GetComponent<MapComponent_ManaNetwork>();
            if (network == null)
            {
                return null;
            }
            return GenClosest.ClosestThing_Global_Reachable(
                pawn.Position,
                map,
                candidates,
                PathEndMode.Touch,
                TraverseParms.For(pawn, Danger.Deadly, TraverseMode.ByPawn),
                9999f,
                t =>
                {
                    if (t == null || t.Destroyed || !t.Spawned)
                    {
                        return false;
                    }
                    // 只认魔力池节点（中继塔本身不存魔力，去了也充不到）
                    CompManaStorage storage = t.TryGetComp<CompManaStorage>();
                    if (storage == null || !storage.IsPoolNode)
                    {
                        return false;
                    }
                    // 池子里得真有魔力
                    if (storage.ManaAmount <= 0.01f)
                    {
                        return false;
                    }
                    // 且这个池子所在网络必须对「池子自己的格子」有效
                    return network.IsNodeConnected(t);
                });
        }

        /// <summary>
        /// [T14] 判断「这次开火失败，是不是应该转去充能」。
        /// 三个条件同时满足才触发：在狩猎、没被征召、有池子可去。
        /// 征召时不触发——那时保持原行为（改用近战）。
        /// </summary>
        public static bool ShouldRechargeInsteadOfGivingUp(Pawn caster, CompManaWeapon weapon)
        {
            if (caster == null || weapon == null)
            {
                return false;
            }
            // 征召模式：不打断玩家的直接指挥，改用近战
            if (caster.Drafted)
            {
                return false;
            }
            // 只在狩猎时触发（战斗、主动点射都不触发）
            Job curJob = caster.CurJob;
            if (curJob == null || curJob.def != JobDefOf.Hunt)
            {
                return false;
            }
            // 得真有个池子能去，否则白派工作
            return FindClosestManaPool(caster, weapon) != null;
        }
    }
}
