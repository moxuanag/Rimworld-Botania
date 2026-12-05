using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 地面预警贴图：在格子上画一张会旋转、会变色的贴图，倒计时到点触发回调，随后淡出。
    ///
    /// 通用框架，不绑定任何 Boss：调用方只需 <see cref="Add"/> 登记一条，
    /// 由 <see cref="MapComponent_GroundTelegraph"/> 每帧调 <see cref="DrawFor"/> 绘制。
    ///
    /// 设计参照 <see cref="TransientCellHighlight"/>：静态类 + 全局登记表 + 按 mapId 过滤 +
    /// 每帧 try/catch（绘制异常会打断整层 GUI，绝不能外抛）+ 材质跨帧缓存（绝不每帧 MatFrom）。
    /// </summary>
    public static class GroundTelegraph
    {
        /// <summary>一条待绘制记录。用 class 而不是 struct：要缓存两个 Material 引用。</summary>
        private class Entry
        {
            public int mapId;
            public IntVec3 cell;
            public int startTick;
            public int warnTicks;
            public int fadeTicks;
            public string texturePath;
            public string fadeTexturePath;
            public float diameterCells;
            public Color startColor;
            public Color endColor;
            public float spinTurns;
            public Action<Map, IntVec3> onExplode;
            public bool exploded;
            public Material mat;
            public Material fadeMat;
        }

        /// <summary>全部登记项（所有地图共用；<see cref="DrawFor"/> 里按地图过滤并顺手清过期项）。</summary>
        private static readonly List<Entry> entries = new List<Entry>();

        /// <summary>属性块跨帧复用：颜色每帧变，但块本身不能每帧 new。</summary>
        private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        /// <summary>绘制异常只报一次，避免刷屏。</summary>
        private const int ErrorKey = 738202;

        /// <summary>
        /// 登记一条地面预警。
        /// </summary>
        /// <param name="map">所在地图（null 直接忽略）。</param>
        /// <param name="cell">中心格（越界直接忽略）。</param>
        /// <param name="warnTicks">倒计时 tick 数（≤ 0 按 1 tick 处理，避免除零）。</param>
        /// <param name="texturePath">贴图路径（不含扩展名）。</param>
        /// <param name="diameterCells">贴图直径（格）。</param>
        /// <param name="startColor">起始颜色。</param>
        /// <param name="endColor">结束颜色。</param>
        /// <param name="spinTurns">整个倒计时转几圈（0 = 不转）。</param>
        /// <param name="onExplode">到点回调（可 null）。</param>
        /// <param name="fadeTicks">爆炸后淡出 tick 数（0 = 立即消失）。</param>
        /// <param name="fadeTexturePath">爆炸后切换的贴图（null = 用原贴图淡出）。</param>
        public static void Add(Map map, IntVec3 cell, int warnTicks,
            string texturePath, float diameterCells,
            Color startColor, Color endColor, float spinTurns,
            Action<Map, IntVec3> onExplode = null,
            int fadeTicks = 0, string fadeTexturePath = null)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map) || string.IsNullOrEmpty(texturePath))
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            if (now < 0)
            {
                return;
            }
            int warn = warnTicks > 0 ? warnTicks : 1;
            int fade = fadeTicks > 0 ? fadeTicks : 0;

            // 材质只在这里取一次，存进 Entry；DrawFor 每帧只复用。
            Material mat = MaterialPool.MatFrom(texturePath, ShaderDatabase.Transparent);
            Material fadeMat = string.IsNullOrEmpty(fadeTexturePath)
                ? null
                : MaterialPool.MatFrom(fadeTexturePath, ShaderDatabase.Transparent);

            entries.Add(new Entry
            {
                mapId = map.uniqueID,
                cell = cell,
                startTick = now,
                warnTicks = warn,
                fadeTicks = fade,
                texturePath = texturePath,
                fadeTexturePath = fadeTexturePath,
                diameterCells = diameterCells,
                startColor = startColor,
                endColor = endColor,
                spinTurns = spinTurns,
                onExplode = onExplode,
                exploded = false,
                mat = mat,
                fadeMat = fadeMat
            });
        }

        /// <summary>
        /// 画本图当前仍有效的预警。由 <see cref="MapComponent_GroundTelegraph.MapComponentDraw"/> 每帧调用一次。
        /// </summary>
        public static void DrawFor(Map map)
        {
            if (map == null)
            {
                return;
            }
            try
            {
                int now = Find.TickManager.TicksGame;
                int mapId = map.uniqueID;

                // 倒序遍历：既能就地删过期项，又不会因删除打乱索引。
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    Entry e = entries[i];
                    if (e.mapId != mapId)
                    {
                        continue;
                    }

                    int elapsed = now - e.startTick;
                    bool warnDone = elapsed >= e.warnTicks;

                    // 到点触发一次（回调单独 try/catch：它抛异常也不能中断后面的绘制）。
                    if (warnDone && !e.exploded)
                    {
                        e.exploded = true;
                        try
                        {
                            e.onExplode?.Invoke(map, e.cell);
                        }
                        catch (Exception ex)
                        {
                            Log.ErrorOnce("[Botania] GroundTelegraph 回调异常: " + ex, ErrorKey);
                        }
                    }

                    int total = e.warnTicks + e.fadeTicks;
                    if (elapsed > total)
                    {
                        entries.RemoveAt(i);
                        continue;
                    }

                    // 颜色与 alpha：预警期 start→end 插值、alpha 1；淡出期 end 色、alpha 1→0。
                    Color color;
                    float alpha = 1f;
                    Material mat;
                    if (!warnDone)
                    {
                        float t = (float)elapsed / e.warnTicks;
                        color = Color.Lerp(e.startColor, e.endColor, t);
                        mat = e.mat;
                    }
                    else
                    {
                        float t = e.fadeTicks > 0 ? (float)(elapsed - e.warnTicks) / e.fadeTicks : 1f;
                        color = e.endColor;
                        alpha = 1f - t;
                        mat = e.fadeMat ?? e.mat;
                    }

                    // 预警期：按倒计时旋转；淡出期：角度固定在爆炸瞬间的值，否则水柱会继续转。
                    float angle = warnDone
                        ? e.spinTurns * 360f
                        : e.spinTurns * 360f * (float)elapsed / e.warnTicks;

                    Vector3 pos = e.cell.ToVector3Shifted();
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    block.SetColor(ShaderPropertyIDs.Color, new Color(color.r, color.g, color.b, alpha));
                    Matrix4x4 m = default(Matrix4x4);
                    m.SetTRS(pos, Quaternion.AngleAxis(angle, Vector3.up),
                        new Vector3(e.diameterCells, 1f, e.diameterCells));
                    Graphics.DrawMesh(MeshPool.plane10, m, mat, 0, null, 0, block);
                }
            }
            catch (Exception e)
            {
                // 绘制异常绝不能外抛（会打断 GUI 整层）；ErrorOnce 保证不刷屏。
                Log.ErrorOnce("[Botania] GroundTelegraph.DrawFor: " + e, ErrorKey);
            }
        }

        /// <summary>清空全部登记项（读档时用）。</summary>
        public static void Clear()
        {
            entries.Clear();
        }
    }
}
