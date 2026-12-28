using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// [T14] 法杖没魔了，走到**魔力网络覆盖范围内**的最近一格充能。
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
    /// 充能机制：站进网络覆盖范围就行，**不需要贴着魔力池**。
    ///   判定看的是「小人所在格在不在某个已连接节点的覆盖半径内」
    ///   （MapComponent_ManaNetwork.GroupAt：cell 到 node.cell 的距离 ≤ node.radius），
    ///   所以网络圈里的任何一格都算。CompManaWeapon 在地图组件驱动下
    ///   每 30 tick 从所在格网络抽 12.5 点（MapComponent_ManaNetwork.RechargeEquippedWands）。
    ///
    /// 目标用「格子」而不是「建筑」：既不占建筑 Reservation（避免多人抢池子报错），
    /// 也省掉「绕到池子旁边」的多余路程。
    /// </summary>
    public class JobDriver_RechargeWand : JobDriver
    {
        private const TargetIndex CellInd = TargetIndex.A;

        /// <summary>最长等待时长，防止极端情况（网络被抽干 / 断开）卡死小人。</summary>
        private const int MaxWaitTicks = 2500;

        private const int LogIntervalTicks = 120;

        private IntVec3 TargetCell => job.GetTarget(CellInd).Cell;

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

        /// <summary>脚下的网络是否仍能实际给法杖充能。</summary>
        private bool CanStillRecharge()
        {
            Map map = pawn?.Map;
            if (map == null)
            {
                return false;
            }
            MapComponent_ManaNetwork network = map.GetComponent<MapComponent_ManaNetwork>();
            if (network == null)
            {
                return false;
            }
            return Weapon?.CanRechargeFrom(network.SourceAt(pawn.Position)) == true;
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // 充能不预约任何东西：格子不是可预约对象，网络覆盖圈也不是。
            // 多人同时在同一片网络里充能互不影响（魔力按网络总量扣，不是按格子）。
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            // 法杖没了（被换掉/丢掉）就没必要充了
            this.FailOn(() => Weapon == null);

            // 1) 走到目标格
            yield return Toils_Goto.GotoCell(CellInd, PathEndMode.OnCell);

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
                // 走到位后网络若被拆掉（或池子空了），别干等
                if (!CanStillRecharge())
                {
                    ReadyForNextToil();
                    return;
                }
                if (Find.TickManager.TicksGame % LogIntervalTicks == 0)
                {
                    CompManaWeapon w = Weapon;
                    BotaniaDebug.Log($"[Botania] 充能中：{pawn.LabelShort} 位于 {pawn.Position}，"
                        + $"杖内 {w?.Mana:F0}/{w?.MaxMana:F0}");
                }
            };
            wait.WithProgressBar(CellInd, () =>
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
        /// [T14] 找一个**网络覆盖范围内**的格子去站着充能。
        ///
        /// 为什么不是「找最近的魔力池」：
        ///   充能的判定是「小人所在格在不在某个已连接节点的覆盖半径内」
        ///   （MapComponent_ManaNetwork.GroupAt 按 cell 到 node.cell 的距离比 radius），
        ///   所以网络覆盖内的**任何一格**都能充能，不需要贴着池子站。
        ///   找池子会让人多走冤枉路，而且两个小人会抢同一个池子（Reservation 冲突）。
        ///
        /// 返回值：可站立的格子；找不到返回 IntVec3.Invalid。
        /// 优先挑「网络里还有魔力」的网络，再取离小人最近的可达格。
        /// </summary>
        public static IntVec3 FindClosestRechargeCell(Pawn pawn, CompManaWeapon weapon)
        {
            if (pawn == null || weapon == null || pawn.Map == null)
            {
                return IntVec3.Invalid;
            }
            Map map = pawn.Map;
            MapComponent_ManaNetwork network = map.GetComponent<MapComponent_ManaNetwork>();
            if (network == null)
            {
                return IntVec3.Invalid;
            }
            IReadOnlyList<ManaNetworkNode> nodes = network.Nodes;
            if (nodes == null || nodes.Count == 0)
            {
                return IntVec3.Invalid;
            }

            IntVec3 best = IntVec3.Invalid;
            float bestDist = float.MaxValue;
            // 记录每个网络分量是否还有魔力，避免重复问同一个网络
            Dictionary<int, bool> groupHasMana = new Dictionary<int, bool>();

            for (int i = 0; i < nodes.Count; i++)
            {
                ManaNetworkNode node = nodes[i];
                if (!node.connected || node.thing == null || node.thing.Destroyed)
                {
                    continue;
                }
                // 这个节点所在网络还有没有魔力（同一分量只查一次）
                if (!groupHasMana.TryGetValue(node.component, out bool hasMana))
                {
                    IManaSource src = network.SourceAt(node.cell);
                    hasMana = weapon.CanRechargeFrom(src);
                    groupHasMana[node.component] = hasMana;
                }
                if (!hasMana)
                {
                    continue;
                }
                // 在这个节点的覆盖圆里找离小人最近的可站立、可达格
                foreach (IntVec3 c in GenRadial.RadialCellsAround(node.cell, node.radius, true))
                {
                    if (!c.InBounds(map) || !c.Standable(map) || c.IsForbidden(pawn))
                    {
                        continue;
                    }
                    float dist = c.DistanceTo(pawn.Position);
                    if (dist >= bestDist)
                    {
                        continue;
                    }
                    if (!pawn.CanReach(c, PathEndMode.OnCell, Danger.Deadly))
                    {
                        continue;
                    }
                    best = c;
                    bestDist = dist;
                }
            }
            return best;
        }

        /// <summary>
        /// [T14] 判断「这次开火失败，是不是应该转去充能」。
        /// 三个条件同时满足才触发：在狩猎、没被征召、有网络覆盖格可去。
        /// 征召时不触发——那时保持原行为（改用近战）。
        /// </summary>
        public static bool ShouldRechargeInsteadOfGivingUp(Pawn caster, CompManaWeapon weapon)
        {
            return ShouldRechargeInsteadOfGivingUp(caster, weapon, out _);
        }

        internal static bool ShouldRechargeInsteadOfGivingUp(Pawn caster, CompManaWeapon weapon, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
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
            // 得真有网络覆盖格能去，否则白派工作
            cell = FindClosestRechargeCell(caster, weapon);
            return cell.IsValid;
        }
    }
}
