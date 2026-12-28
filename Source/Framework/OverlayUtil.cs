using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 地图范围环共用入口。小范围沿用引擎格线，超过预计算表的范围在
    /// <c>MetaOverlays</c> 层用线段绘制，避免被地形盖住。
    /// </summary>
    public static class BotaniaOverlays
    {
        /// <summary>线段环的分段数（128 段在 100 格半径下仍然平滑）。</summary>
        private const int LineSegments = 128;

        /// <summary>
        /// 安全的半径环绘制：自动处理引擎半径上限与渲染高度问题。
        /// </summary>
        /// <param name="center">圆心格</param>
        /// <param name="radius">半径（格）</param>
        public static void DrawRadiusRingSafe(IntVec3 center, float radius)
        {
            DrawRadiusRingSafe(center, radius, Color.white);
        }

        public static void DrawRadiusRingSafe(IntVec3 center, float radius, Color color)
        {
            if (!float.IsFinite(radius) || radius <= 0.1f)
            {
                return;
            }
            // 1.7 的 NumCellsInRadius 在恰好等于上限时也会报错。
            if (radius < GenRadial.MaxRadialPatternRadius)
            {
                GenDraw.DrawRadiusRing(center, radius, color);
                return;
            }
            DrawRingWithLines(center, radius, color);
        }

        /// <summary>超限半径用线段画圆（抬到 MetaOverlays，保证可见）。</summary>
        private static void DrawRingWithLines(IntVec3 center, float radius, Color color)
        {
            float layer = AltitudeLayer.MetaOverlays.AltitudeFor();
            Material material = SolidColorMaterials.SimpleSolidColorMaterial(color);
            Vector3 c = center.ToVector3Shifted();
            c.y = 0f;
            Vector3 first = c + new Vector3(radius, 0f, 0f);
            Vector3 prev = first;
            for (int i = 1; i < LineSegments; i++)
            {
                float ang = i * Mathf.PI * 2f / LineSegments;
                Vector3 cur = c + new Vector3(
                    Mathf.Cos(ang) * radius,
                    0f,
                    Mathf.Sin(ang) * radius);
                GenDraw.DrawLineBetween(prev, cur, layer, material, 0.2f);
                prev = cur;
            }
            GenDraw.DrawLineBetween(prev, first, layer, material, 0.2f);
        }
    }
}
