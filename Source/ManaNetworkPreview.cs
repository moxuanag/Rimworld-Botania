using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 放置中继塔 / 魔力池时，把它即将连成的那张网络的**合并边界**画出来
    /// （逆重飞船那种「整片区域只描外轮廓、内部无线条」的画法）。
    ///
    /// <para><b>为什么必须画合并边界，而不是逐节点画圆</b></para>
    /// 早先这里是一跳一跳地给每个节点画自己的圆（<c>GenDraw.DrawRadiusRing</c>），
    /// 于是网络一长就是一堆圆互相交叉重叠，玩家看不出「这片到底算不算一个网络」。
    /// 用户明确要求按逆重飞船的模式设计：**设备只拓展边界**，看到的应该是
    /// 一整片合并后的外轮廓。现在改为收集分量内所有覆盖格 → 去重 →
    /// 一次 <c>GenDraw.DrawFieldEdges</c> 描边。
    ///
    /// <para><b>连接规则必须与运行时完全一致</b></para>
    /// <see cref="MapComponent_ManaNetwork"/> 的重建用的是「覆盖圆相交」：
    /// <code>dist &lt;= r1 + r2 + 0.01f</code>
    /// 这里逐字照抄同一条判据，保证「预览看到的 = 建成后实际的」。
    /// 早先的逐跳遍历还有个独立错误：每一跳都用幽灵自己的 <c>selfRadius</c>
    /// 去搜邻居（<c>RadialDistinctThingsAround(from, map, selfRadius, true)</c>），
    /// 而不是 <c>from</c> 那个节点自己的半径 —— 魔力池半径 7、中继塔 11，
    /// 用 11 去搜池子的邻居会连出一堆实际连不上的节点。
    ///
    /// <para><b>为什么自己扫建筑而不用 MapComponent_ManaNetwork.Nodes</b></para>
    /// 那个组件是「每 250 tick 重建 + 建筑增删打 dirty」，放置预览这一帧
    /// 完全可能拿到上一轮的旧快照（甚至刚进图时是空的）。
    /// 预览要的是「此刻地图上真实有什么」，所以这里自己走一遍
    /// <c>listerThings.ThingsInGroup(BuildingArtificial)</c>，与重建逻辑同一套取节点方式，
    /// 但保证是即时数据。
    /// </summary>
    public static class ManaNetworkPreview
    {
        /// <summary>描边格子数上限，防止超长网络把一帧的绘制拖爆。</summary>
        private const int MaxOutlineCells = 20000;

        /// <summary>合并边界的外轮廓色（浅蓝，与 MapComponent_ManaNetwork 的选中态一致）。</summary>
        private static readonly Color BoundaryColor = new Color(0.55f, 0.85f, 1f, 0.70f);

        /// <summary>接不上任何网络的警示色（红）。</summary>
        private static readonly Color IsolatedColor = new Color(0.95f, 0.45f, 0.4f, 0.85f);

        /// <summary>
        /// 画预览。<paramref name="center"/> 是幽灵（还没建成的蓝图）所在格，
        /// <paramref name="selfRadius"/> 是它自己的网络半径。
        /// </summary>
        public static void Draw(Map map, IntVec3 center, float selfRadius)
        {
            if (map == null || !center.IsValid || selfRadius <= 0f)
            {
                return;
            }

            List<ManaNetworkNode> list = CollectNodes(map);
            int count = list.Count + 1;             // 索引 0 留给幽灵
            int[] parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
            }

            // 幽灵(0) ↔ 已建成节点：覆盖圆相交即连通
            for (int i = 0; i < list.Count; i++)
            {
                float reach = selfRadius + list[i].radius;
                if (center.DistanceTo(list[i].cell) <= reach + 0.01f)
                {
                    Union(parent, 0, i + 1);
                }
            }

            // 已建成节点两两：同一条判据
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    float reach = list[i].radius + list[j].radius;
                    if (list[i].cell.DistanceTo(list[j].cell) <= reach + 0.01f)
                    {
                        Union(parent, i + 1, j + 1);
                    }
                }
            }

            int ghostRoot = Find(parent, 0);

            // 幽灵所在分量：收集成员 + 看有没有魔力池
            bool hasPool = false;
            List<int> members = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                if (Find(parent, i + 1) != ghostRoot)
                {
                    continue;
                }
                members.Add(i);
                if (list[i].isPool)
                {
                    hasPool = true;
                }
            }

            if (!hasPool)
            {
                // 接不上任何含魔力池的网络 → 只画自己这一圈并标红，
                // 告诉玩家「放这里没网可用」（与建成后 IsNodeConnected == false 的红圈一致）。
                GenDraw.DrawRadiusRing(center, selfRadius, IsolatedColor);
                return;
            }

            // 合并边界：幽灵圆 + 分量内所有节点圆的并集，只描外轮廓
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            AddCircle(cells, map, center, selfRadius);
            for (int i = 0; i < members.Count; i++)
            {
                ManaNetworkNode n = list[members[i]];
                AddCircle(cells, map, n.cell, n.radius);
                if (cells.Count > MaxOutlineCells)
                {
                    break;
                }
            }

            if (cells.Count > 0)
            {
                GenDraw.DrawFieldEdges(new List<IntVec3>(cells), BoundaryColor);
            }

            // 幽灵自己那一圈再描一遍亮色：合并边界看不出「我要放在哪」，
            // 单独一圈能立刻定位落点。
            GenDraw.DrawRadiusRing(center, selfRadius, BoundaryColor);
        }

        /// <summary>
        /// 收集地图上所有「已建成」的网络节点。
        /// 与 <see cref="MapComponent_ManaNetwork"/> 的重建逻辑同一套取法：
        /// 建筑类 → 有 <see cref="CompManaStorage"/> 或 <see cref="CompManaRelay"/> 就是节点。
        /// </summary>
        private static List<ManaNetworkNode> CollectNodes(Map map)
        {
            List<ManaNetworkNode> list = new List<ManaNetworkNode>();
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
                list.Add(new ManaNetworkNode
                {
                    thing = thing,
                    node = node,
                    cell = thing.Position,
                    radius = node.NetworkRadius,
                    isPool = node.IsPoolNode,
                });
            }
            return list;
        }

        private static void AddCircle(HashSet<IntVec3> cells, Map map, IntVec3 center, float radius)
        {
            if (radius <= 0f)
            {
                return;
            }
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                cells.Add(c);
                if (cells.Count > MaxOutlineCells)
                {
                    return;
                }
            }
        }

        private static int Find(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static void Union(int[] parent, int a, int b)
        {
            int ra = Find(parent, a);
            int rb = Find(parent, b);
            if (ra != rb)
            {
                parent[rb] = ra;
            }
        }
    }
}
