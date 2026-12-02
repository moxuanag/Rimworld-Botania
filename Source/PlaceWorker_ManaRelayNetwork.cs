using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 放置魔力中继塔（或魔力池）时，把它连成的那张网的覆盖范围全部画出来，
    /// 这样摆蓝图时就能看出"这一跳接不接得上"。
    /// 具体画法见 <see cref="ManaNetworkPreview"/>。
    /// </summary>
    public class PlaceWorker_ManaRelayNetwork : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing)
        {
            base.DrawGhost(def, center, rot, ghostCol, thing);

            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            ManaNetworkPreview.Draw(map, center, FindRadius(def, 6f));
        }

        private static float FindRadius(ThingDef def, float fallback)
        {
            if (def?.comps != null)
            {
                for (int i = 0; i < def.comps.Count; i++)
                {
                    // 中继塔：CompProperties_ManaRelay.radius
                    if (def.comps[i] is CompProperties_ManaRelay relay)
                    {
                        return relay.radius;
                    }
                    // 魔力池 / 简易池：CompProperties_ManaStorage.networkRadius
                    // 早先只认 ManaRelay，魔力池会掉进 fallback(6)，预览圈比真实半径小，
                    // 玩家以为接不上、实际接得上（或反过来）。
                    if (def.comps[i] is CompProperties_ManaStorage storage)
                    {
                        return storage.networkRadius;
                    }
                }
            }
            return fallback;
        }
    }
}
