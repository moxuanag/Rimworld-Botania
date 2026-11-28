using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 把魔力中继塔连成的网络「逐跳」画出来：
    /// 自己这一环 → 范围内已建成的上游中继塔 → 魔力池，越远越淡。
    /// 放置蓝图时和左键选中时都用这一套，保证看到的是同一张图。
    /// </summary>
    public static class ManaNetworkPreview
    {
        private const int MaxHops = 8;

        private static readonly Color SelfColor = new Color(0.45f, 0.80f, 1f, 0.85f);
        private static readonly Color PoolColor = new Color(0.95f, 0.85f, 0.45f, 0.85f);

        public static void Draw(Map map, IntVec3 center, float selfRadius)
        {
            if (map == null || !center.IsValid)
            {
                return;
            }

            // 自己这一环
            GenDraw.DrawRadiusRing(center, selfRadius, SelfColor);

            HashSet<IntVec3> visited = new HashSet<IntVec3> { center };
            List<IntVec3> frontier = new List<IntVec3> { center };

            for (int hop = 0; hop < MaxHops; hop++)
            {
                List<IntVec3> next = new List<IntVec3>();
                for (int i = 0; i < frontier.Count; i++)
                {
                    IntVec3 from = frontier[i];
                    foreach (Thing other in GenRadial.RadialDistinctThingsAround(from, map, selfRadius, true))
                    {
                        if (!IsNetworkNode(other))
                        {
                            continue;
                        }
                        IntVec3 pos = other.Position;
                        if (!visited.Add(pos))
                        {
                            continue;
                        }
                        float alpha = Mathf.Lerp(0.8f, 0.25f, hop / (float)MaxHops);
                        // 池子用暖黄色、中继塔用蓝色；按组件判断，**不要**按 defName 硬编码
                        // （否则简易魔力池会被当成中继塔，画成蓝色）。
                        Color color = other.TryGetComp<CompManaStorage>() != null
                            ? new Color(PoolColor.r, PoolColor.g, PoolColor.b, alpha)
                            : new Color(SelfColor.r, SelfColor.g, SelfColor.b, alpha);
                        GenDraw.DrawRadiusRing(pos, RadiusOf(other.def, selfRadius), color);
                        next.Add(pos);
                    }
                }
                if (next.Count == 0)
                {
                    break;
                }
                frontier = next;
            }
        }

        /// <summary>
        /// 能当网络节点的：中继塔与**任何**魔力池。
        ///
        /// 旧版用 <c>defName == "Botania_ManaPool"</c> 硬判断，**漏掉了简易魔力池**
        /// （<c>Botania_ManaPoolSimple</c>），导致简易池在预览里既不被画圈、也不被当作上游节点继续遍历。
        /// 改成按组件识别：有 <see cref="CompManaStorage"/> 或 <see cref="CompManaRelay"/> 就是节点。
        /// </summary>
        private static bool IsNetworkNode(Thing thing)
        {
            if (thing == null || thing.Destroyed || !thing.Spawned)
            {
                return false;
            }
            if (thing.TryGetComp<CompManaStorage>() != null)
            {
                return true;
            }
            return thing.TryGetComp<CompManaRelay>() != null;
        }

        /// <summary>
        /// 取这个 Def 自己的供给半径，取不到就用调用方给的默认值。
        ///
        /// 注意：**必须同时认魔力池**（<see cref="CompProperties_ManaStorage.networkRadius"/>）。
        /// 旧版只认 <see cref="CompProperties_ManaRelay"/>，魔力池会掉进 fallback —— 而调用方传的
        /// fallback 是「中继塔自己的半径 11」，于是给魔力池画出一个 11~12 格的假圈
        /// （魔力池真实网络半径是 7）。这是纯显示错误，不影响 MapComponent_ManaNetwork 的实际计算。
        /// </summary>
        private static float RadiusOf(ThingDef def, float fallback)
        {
            if (def?.comps != null)
            {
                for (int i = 0; i < def.comps.Count; i++)
                {
                    if (def.comps[i] is CompProperties_ManaRelay relay)
                    {
                        return relay.radius;
                    }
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
