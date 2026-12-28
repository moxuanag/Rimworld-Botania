using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 把「一个连通网络分量」包装成 IManaSource，并对抽取做「离原点最近优先」排序。
    /// 这样设备侧的 <c>Core.FindSource(...).DrainMana(...)</c> 不用改任何调用点。
    /// </summary>
    public class ManaNetworkSource : IManaSource
    {
        private readonly ManaNetworkGroup group;
        private readonly IntVec3 origin;

        public ManaNetworkSource(ManaNetworkGroup group, IntVec3 origin)
        {
            this.group = group;
            this.origin = origin;
        }

        public ManaNetworkGroup Group => group;

        public IntVec3 Origin => origin;

        public float ManaAmount => group.ManaAmount;

        public float FreeSpace => group.FreeSpace;

        public float AddMana(float amount)
        {
            return group.AddMana(amount);
        }

        public float DrainMana(float amount)
        {
            return group.DrainManaFrom(amount, origin);
        }
    }

    /// <summary>
    /// 魔力网络的地图级宿主。
    ///
    /// 职责：
    ///   1. 收集本图的网络节点（魔力池 = 种子，中继塔 = 扩展）；
    ///   2. 按「覆盖圆相交」计算连通分量（并集查集），只有**含至少一个魔力池**的分量才算有效网络；
    ///   3. 提供查询：某格是否在网络内、从该格取/送魔力；
    ///   4. 选中网络节点时画**整片网络的边界**（只画边界，内部无线条，效果类似逆重飞船区域）。
    ///
    /// 重建时机：建筑增删打 dirty + 每 250 tick 保底，避免每帧全图扫描。
    /// </summary>
    public class MapComponent_ManaNetwork : MapComponent
    {
        private const int RebuildIntervalTicks = 250;
        private const int MaxOutlineCells = 8000;
        // [T6] 魔力网络清理周期（约 1 分钟）；节流只此一处，见 MapComponentTick
        private const int FilthCleanIntervalTicks = 2500;
        // [T12] 装备法杖充能周期：30 tick = 0.5 秒，与 CompManaWeapon.RechargeIntervalTicks 一致，
        // 这样「拿在手里」和「放在地上」的充能速度完全相同（每秒 25 点，20 秒充满 500）。
        private const int RechargeTickInterval = 30;

        private static readonly Color OutlineColor = new Color(0.55f, 0.85f, 1f, 0.55f);
        private static readonly Color IsolatedColor = new Color(0.95f, 0.45f, 0.4f, 0.85f);

        private readonly List<ManaNetworkNode> nodes = new List<ManaNetworkNode>();
        private readonly List<ManaNetworkGroup> groups = new List<ManaNetworkGroup>();
        private bool dirty = true;
        private int rebuildCountdown = RebuildIntervalTicks;

        public MapComponent_ManaNetwork(Map map) : base(map)
        {
        }

        public IReadOnlyList<ManaNetworkNode> Nodes
        {
            get
            {
                EnsureCurrent();
                return nodes;
            }
        }

        /// <summary>池或中继塔增删时标记。下次查询或地图 tick 合并重建一次。</summary>
        public void MarkDirty()
        {
            dirty = true;
        }

        public override void FinalizeInit()
        {
            dirty = true;
        }

        public override void MapComponentTick()
        {
            if (--rebuildCountdown <= 0)
            {
                rebuildCountdown = RebuildIntervalTicks;
                dirty = true;
            }
            EnsureCurrent();

            // [T12] 装备中的法杖充能：每 RechargeTickInterval 跑一次。
            // 为什么必须在这里做、而不是 CompManaWeapon.CompTick：
            //   Pawn.Tick → Pawn_EquipmentTracker.EquipmentTrackerTick()（Verse/Pawn.cs:1598）
            //   只对 tickerType != Normal 的装备调 VerbsTick（Pawn_EquipmentTracker.cs:108-110），
            //   法杖 tickerType=Normal 所以拿到手里后 CompTick / VerbTick 都不会执行
            //   （Thing.DoTick 的 Normal 分支只在 Spawned 时走，Verse/Thing.cs:730）。
            //   放在地图组件里就绕开了这个问题，且三把法杖共用同一条路径，不用各改 Def。
            if (Find.TickManager.TicksGame % RechargeTickInterval == 0)
            {
                RechargeEquippedWands();
            }

            // [T6] 节流只此一处：不与重建倒计时的 IsHashIntervalTick 叠加（AGENTS.md §6 铁律 3）
            if (Find.TickManager.TicksGame % FilthCleanIntervalTicks != 0)
            {
                return;
            }
            CleanFilthInNetworks();
        }

        /// <summary>
        /// [T12] 给「拿在手里」的法杖从所在格魔力网络补魔。
        ///
        /// 规则（与 CompManaWeapon.PullFromSource 完全一致，只是入口换成这里）：
        ///   · 只充到 maxMana 为止；
        ///   · 网络里不足 1 点视为空源，不充；
        ///   · 绝不拿杖自身储量给自己充电（IsOwnStorageSource 判定）。
        /// 三把法杖（森林 / 狙击 / 爆裂）都挂 CompManaWeapon，所以这一处覆盖全部。
        /// </summary>
        private void RechargeEquippedWands()
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null || pawn.equipment == null || pawn.Dead || !pawn.Spawned)
                {
                    continue;
                }
                List<ThingWithComps> equipped = pawn.equipment.AllEquipmentListForReading;
                if (equipped == null)
                {
                    continue;
                }
                for (int j = 0; j < equipped.Count; j++)
                {
                    CompManaWeapon weapon = equipped[j]?.TryGetComp<CompManaWeapon>();
                    if (weapon == null)
                    {
                        continue;
                    }
                    weapon.PullFromSource(weapon.RechargePerTick);
                }
            }
        }

        // ---------------- 重建 ----------------

        // 暂停时也能放置或拆除节点。按节点和按格查询必须命中同一份快照，
        // 否则充能任务在遍历 Nodes 途中调用 SourceAt 时会切到另一批节点。
        private void EnsureCurrent()
        {
            if (dirty)
                Rebuild();
        }

        private void Rebuild()
        {
            dirty = false;
            nodes.Clear();
            groups.Clear();

            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial))
            {
                if (thing == null || thing.Destroyed || !thing.Spawned)
                {
                    continue;
                }
                IManaNetworkNode node = thing.TryGetComp<CompManaStorage>() as IManaNetworkNode
                                        ?? thing.TryGetComp<CompManaRelay>() as IManaNetworkNode;
                if (node == null)
                {
                    continue;
                }
                nodes.Add(new ManaNetworkNode
                {
                    thing = thing,
                    node = node,
                    cell = thing.Position,
                    radius = node.NetworkRadius,
                    isPool = node.IsPoolNode,
                    connected = false,
                    component = -1,
                });
            }

            int count = nodes.Count;
            if (count == 0)
            {
                return;
            }

            // 并查集：覆盖圆相交的节点属于同一分量
            int[] parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    float reach = nodes[i].radius + nodes[j].radius;
                    if (nodes[i].cell.DistanceTo(nodes[j].cell) <= reach + 0.01f)
                    {
                        UnionRoots(parent, i, j);
                    }
                }
            }

            // 每个分量是否含魔力池
            Dictionary<int, bool> hasPool = new Dictionary<int, bool>();
            for (int i = 0; i < count; i++)
            {
                int root = FindRoot(parent, i);
                bool isPool = nodes[i].isPool;
                if (!hasPool.TryGetValue(root, out bool existing) || (!existing && isPool))
                {
                    hasPool[root] = existing || isPool;
                }
            }

            // 组装分量对象
            Dictionary<int, ManaNetworkGroup> byRoot = new Dictionary<int, ManaNetworkGroup>();
            for (int i = 0; i < count; i++)
            {
                int root = FindRoot(parent, i);
                bool alive = hasPool.TryGetValue(root, out bool flag) && flag;
                nodes[i].connected = alive;
                if (!alive)
                {
                    continue;
                }
                if (!byRoot.TryGetValue(root, out ManaNetworkGroup group))
                {
                    group = new ManaNetworkGroup();
                    byRoot[root] = group;
                    groups.Add(group);
                }
                group.Add(nodes[i]);
            }

            // 回填分量编号（给预览/调试用）
            for (int i = 0; i < groups.Count; i++)
            {
                foreach (ManaNetworkNode n in groups[i].Nodes)
                {
                    n.component = i;
                }
            }
        }

        private static int FindRoot(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static void UnionRoots(int[] parent, int a, int b)
        {
            int ra = FindRoot(parent, a);
            int rb = FindRoot(parent, b);
            if (ra != rb)
            {
                parent[rb] = ra;
            }
        }

        // ---------------- 查询 ----------------

        /// <summary>某格所在的网络分量（取覆盖它的最近节点所属分量），没有则 null。</summary>
        public ManaNetworkGroup GroupAt(IntVec3 cell)
        {
            EnsureCurrent();
            ManaNetworkNode best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                ManaNetworkNode n = nodes[i];
                if (!n.connected)
                {
                    continue;
                }
                float dist = n.cell.DistanceTo(cell);
                if (dist > n.radius || dist >= bestDist)
                {
                    continue;
                }
                best = n;
                bestDist = dist;
            }
            if (best == null || best.component < 0 || best.component >= groups.Count)
            {
                return null;
            }
            return groups[best.component];
        }

        /// <summary>把某格包装成可用的魔力源；不在网络内返回 null。</summary>
        public IManaSource SourceAt(IntVec3 cell)
        {
            ManaNetworkGroup group = GroupAt(cell);
            return group == null ? null : new ManaNetworkSource(group, cell);
        }

        public bool IsInsideNetwork(IntVec3 cell)
        {
            return GroupAt(cell) != null;
        }

        /// <summary>该节点是否已连入有效网络（给中继塔的提示用）。</summary>
        public bool IsNodeConnected(Thing thing)
        {
            EnsureCurrent();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].thing == thing)
                {
                    return nodes[i].connected;
                }
            }
            return false;
        }

        /// <summary>某节点所在网络的全部覆盖格（用于画边界）。</summary>
        public List<IntVec3> CoverageCellsOf(Thing thing)
        {
            EnsureCurrent();
            ManaNetworkGroup group = null;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].thing == thing && nodes[i].connected)
                {
                    group = groups[nodes[i].component];
                    break;
                }
            }
            if (group == null)
            {
                return null;
            }
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            foreach (ManaNetworkNode n in group.Nodes)
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(n.cell, n.radius, true))
                {
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    cells.Add(c);
                    if (cells.Count > MaxOutlineCells)
                    {
                        return new List<IntVec3>(cells);
                    }
                }
            }
            return new List<IntVec3>(cells);
        }

        // ---------------- [T6] 周期性清理魔力网络范围内的污渍 ----------------

        /// <summary>
        /// [T6][T19] 每个连通网络扫一次：取组内所有节点覆盖格的并集（去重），
        /// 清理范围内的**所有**污渍（岩屑、血迹、灰尘、粪便、呕吐物、尸液……一律清）。
        /// 节流在 MapComponentTick 里只做一处，这里不自带任何计数。
        ///
        /// [T19] 移除了两条主代理擅自加的限制（用户从未要求）：
        ///   · 「只清居住区」——导致 Home 区外的岩屑永远不清；
        ///   · 「跳过血迹」——血迹也是污渍，没有特殊对待的理由。
        /// </summary>
        private void CleanFilthInNetworks()
        {
            // [T6] groups 是 Rebuild() 里并查集重建后缓存的连通分量列表（每个网络恰好一个 group），
            // 直接按 group 遍历一遍 = 每个网络只扫一次；内部用 HashSet 合并组内节点覆盖格并去重，
            // 避免同一网络被多个节点重复扫描。
            for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                ManaNetworkGroup group = groups[groupIndex];
                HashSet<IntVec3> cells = new HashSet<IntVec3>();
                foreach (ManaNetworkNode n in group.Nodes)
                {
                    foreach (IntVec3 c in GenRadial.RadialCellsAround(n.cell, n.radius, true))
                    {
                        if (c.InBounds(map))
                        {
                            cells.Add(c); // HashSet 去重：组内重叠覆盖只算一次
                        }
                    }
                }

                int count = 0;
                foreach (IntVec3 cell in cells)
                {
                    // [T19] 这一格范围内**所有** Filth 一律清理，不设任何白/黑名单。
                    //
                    // 历史（两条限制都是主代理自己加的，用户从未要求，已全部删除）：
                    //   · 原先限制「只清居住区（map.areaManager.Home）」——
                    //     实测用户存档：地图 325×325 = 105625 格，Home 区只圈了 1529 格
                    //     （x 122..181 / z 168..212），而全图 2012 处 Filth_RubbleRock
                    //     分布在 x 77..324 / z 0..324，落在 Home 区内的岩屑是 **0 处**，
                    //     于是每次清理都被 continue 跳过，玩家盯着看当然毫无反应。
                    //   · 原先还额外跳过血迹（Filth_Blood / Filth_BloodInsect）——
                    //     同样是主代理擅自加的设计，用户的原话只有「自动清理垃圾」，
                    //     血迹也是污渍、也带 Beauty 惩罚，没有特殊对待的理由。
                    //
                    // 现在只保留一条判定：必须真的是 Filth。
                    // 这样物品、建筑、植物、尸体都不会被碰到，范围之外的东西更不会。
                    List<Thing> things = map.thingGrid.ThingsListAt(cell);
                    if (things == null || things.Count == 0)
                    {
                        continue;
                    }
                    // [T6] 倒序遍历：Destroy 会把污渍从 thingGrid 列表移除，正序会漏检
                    for (int i = things.Count - 1; i >= 0; i--)
                    {
                        Thing t = things[i];
                        if (t == null || t.Destroyed || !(t is Filth))
                        {
                            continue;
                        }
                        // [T6] 消失式销毁，不留残骸
                        t.Destroy(DestroyMode.Vanish);
                        count++;
                    }
                }
                // [T6] 只在真正清理了 ≥1 处时输出（BotaniaDebug 内部已读调试开关）
                if (count > 0)
                {
                    BotaniaDebug.Log($"[Botania] 魔力网络清理: 网络#{groupIndex} 清理 {count} 处污渍");
                }
            }
        }

        // ---------------- 绘制 ----------------

        public override void MapComponentDraw()
        {
            if (Find.Selector == null || Find.Selector.SelectedObjects == null)
            {
                return;
            }
            List<object> selected = Find.Selector.SelectedObjects;
            for (int i = 0; i < selected.Count; i++)
            {
                if (!(selected[i] is Thing thing))
                {
                    continue;
                }
                if (!(thing.TryGetComp<CompManaStorage>() is IManaNetworkNode)
                    && !(thing.TryGetComp<CompManaRelay>() is IManaNetworkNode))
                {
                    continue;
                }
                DrawForNode(thing);
            }
        }

        private void DrawForNode(Thing thing)
        {
            bool connected = IsNodeConnected(thing);
            if (!connected)
            {
                // 未连上的中继塔：只画自己的圈并标红，说明「我能覆盖到这里，但还没接上」
                foreach (ManaNetworkNode n in nodes)
                {
                    if (n.thing == thing)
                    {
                        BotaniaOverlays.DrawRadiusRingSafe(n.cell, n.radius, IsolatedColor);
                        break;
                    }
                }
                return;
            }

            List<IntVec3> cells = CoverageCellsOf(thing);
            if (cells != null && cells.Count > 0)
            {
                // 只画边界（内部无线条），效果类似逆重飞船区域
                GenDraw.DrawFieldEdges(cells, OutlineColor);
            }
        }
    }
}
