using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>产能花只接入脚下已有的网络。与中继塔不同，花的作用圈不能把两张网接起来。</summary>
    public class PlaceWorker_ManaProducerNetwork : PlaceWorker
    {
        private static readonly Color Connected = new Color(0.55f, 0.85f, 1f, 0.70f);
        private static readonly Color Disconnected = new Color(0.95f, 0.45f, 0.4f, 0.85f);
        private readonly List<IntVec3> marker = new List<IntVec3>(1);

        // 分量对象只活到网络下次重建，同一张网内移动鼠标时复用轮廓，不持有旧地图。
        private static readonly ConditionalWeakTable<ManaNetworkGroup, Outline> Outlines = new();

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing)
        {
            base.DrawGhost(def, center, rot, ghostCol, thing);
            Map map = Find.CurrentMap;
            if (map == null || !center.InBounds(map))
                return;

            ManaNetworkGroup group = map.GetComponent<MapComponent_ManaNetwork>()?.GroupAt(center);
            if (group == null)
            {
                marker.Clear();
                marker.Add(center);
                GenDraw.DrawFieldEdges(marker, Disconnected);
                return;
            }

            if (!Outlines.TryGetValue(group, out Outline outline))
            {
                outline = new Outline(group, map);
                Outlines.Add(group, outline);
            }
            outline.Draw();
        }

        private sealed class Outline
        {
            private readonly HashSet<IntVec3> coverage = new();
            private readonly List<IntVec3> border = new();

            public Outline(ManaNetworkGroup group, Map map)
            {
                foreach (ManaNetworkNode node in group.Nodes)
                {
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(node.cell, node.radius, true))
                    {
                        if (cell.InBounds(map))
                            coverage.Add(cell);
                    }
                }
                foreach (IntVec3 cell in coverage)
                {
                    if (!coverage.Contains(cell + IntVec3.North) || !coverage.Contains(cell + IntVec3.East)
                        || !coverage.Contains(cell + IntVec3.South) || !coverage.Contains(cell + IntVec3.West))
                        border.Add(cell);
                }
            }

            // 每帧只提交外沿各格，同时屏蔽朝向内部的边，保留网络内真正未覆盖的洞。
            public void Draw() => GenDraw.DrawFieldEdges(border, Connected, ignoreBorderCells: coverage);
        }
    }
}
