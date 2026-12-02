using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 新 Boss（魔鹿 / 守望者）的技能预警绘制。
    ///
    /// 为什么不复用 MapComponent_GaiaTelegraph：
    ///   那个组件遍历的是 `as Pawn_GaiaBoss`，还调用了盖亚专属的
    ///   TryGetWorldSoulZones。新 Boss 走进去会被直接跳过。
    ///   两个组件各画各的，互不干扰，改动面最小。
    ///
    /// 绘制整体 try/catch，异常只报一次，绝不打断 GUI。
    /// </summary>
    public class MapComponent_BossTelegraph : MapComponent
    {
        public MapComponent_BossTelegraph(Map map) : base(map)
        {
        }

        public override void MapComponentDraw()
        {
            try
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead)
                    {
                        continue;
                    }

                    List<IntVec3> cells;
                    Color color;

                    if (p is Pawn_ElfStag stag)
                    {
                        if (!stag.TryGetTelegraph(out cells, out color))
                        {
                            continue;
                        }
                    }
                    else if (p is Pawn_TerrasteelWarden warden)
                    {
                        if (!warden.TryGetTelegraph(out cells, out color))
                        {
                            continue;
                        }
                    }
                    else
                    {
                        continue;
                    }

                    if (cells == null || cells.Count == 0)
                    {
                        continue;
                    }
                    GenDraw.DrawFieldEdges(cells, color);
                }
            }
            catch (System.Exception e)
            {
                Log.ErrorOnce("[Botania] Boss 技能预警绘制失败：" + e, 7712003);
            }
        }
    }
}
