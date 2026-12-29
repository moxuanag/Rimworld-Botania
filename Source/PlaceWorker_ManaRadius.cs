using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 保留旧版魔力池放置类以兼容外部 XML。本模组的池用自身的网络半径，
    /// 产能花和耗魔设备均不再用此固定半径。
    /// </summary>
    public class PlaceWorker_ManaRadius : PlaceWorker
    {
        public const float Radius = 6f;

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing)
        {
            base.DrawGhost(def, center, rot, ghostCol, thing);

            // 注意：本引擎传进来的 center 已经是建筑占用区的中点（3x3 时是正中那格），
            // 不能再按 size 偏移，否则圆心会跑到右上角（实机踩过）。
            BotaniaOverlays.DrawRadiusRingSafe(center, Radius);
        }
    }
}
