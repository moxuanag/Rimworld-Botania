using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>可随地图存档的施法来源。委托本身不能通过 Scribe 保存。</summary>
    public interface IGroundTelegraphSource
    {
        void ResolveTelegraph(Map map, IntVec3 cell);
    }

    /// <summary>
    /// 地面预警由各地图独立持有。引爆只走游戏 tick，镜头和渲染帧率不影响结算。
    /// </summary>
    public static class GroundTelegraph
    {
        internal sealed class Entry : IExposable
        {
            public Thing source;
            public Action<Map, IntVec3> callback;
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
            public bool exploded;
            public Material mat;
            public Material fadeMat;

            // 偏移属于轰击贴图本身。读档时施法者可能已经消失，仍可按路径定位。
            // 预警和引爆回调始终使用原始目标格。
            internal Vector3 DrawPosition(bool warnDone)
            {
                Vector3 pos = cell.ToVector3Shifted();
                if (warnDone && fadeTexturePath == StagRune.ImpactTexture)
                {
                    pos.z += StagRune.ImpactOffsetZ;
                }
                return pos;
            }

            public void ExposeData()
            {
                Scribe_References.Look(ref source, "source");
                Scribe_Values.Look(ref cell, "cell", IntVec3.Invalid);
                Scribe_Values.Look(ref startTick, "startTick");
                Scribe_Values.Look(ref warnTicks, "warnTicks", 1);
                Scribe_Values.Look(ref fadeTicks, "fadeTicks");
                Scribe_Values.Look(ref texturePath, "texturePath");
                Scribe_Values.Look(ref fadeTexturePath, "fadeTexturePath");
                Scribe_Values.Look(ref diameterCells, "diameterCells");
                Scribe_Values.Look(ref startColor, "startColor", Color.white);
                Scribe_Values.Look(ref endColor, "endColor", Color.white);
                Scribe_Values.Look(ref spinTurns, "spinTurns");
                Scribe_Values.Look(ref exploded, "exploded");
            }
        }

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
        /// <param name="onExplode">到点回调。需跨读档时由实现 IGroundTelegraphSource 的 Thing 提供。</param>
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

            map.GetComponent<MapComponent_GroundTelegraph>().Entries.Add(new Entry
            {
                source = onExplode?.Target is IGroundTelegraphSource ? onExplode.Target as Thing : null,
                callback = onExplode,
                cell = cell,
                startTick = now,
                warnTicks = warn,
                fadeTicks = fade,
                texturePath = texturePath,
                fadeTexturePath = fadeTexturePath,
                diameterCells = diameterCells,
                startColor = startColor,
                endColor = endColor,
                spinTurns = spinTurns
            });
        }

        internal static void TickFor(Map map, List<Entry> entries)
        {
            int now = Find.TickManager.TicksGame;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry e = entries[i];
                int elapsed = now - e.startTick;
                if (elapsed < e.warnTicks)
                {
                    continue;
                }
                if (!e.exploded)
                {
                    e.exploded = true;
                    // 正常运行时兼容既有委托。读档后只通过已保存的施法者恢复回调。
                    try
                    {
                        if (e.callback != null)
                        {
                            e.callback(map, e.cell);
                        }
                        else if (e.source is IGroundTelegraphSource caster)
                        {
                            caster.ResolveTelegraph(map, e.cell);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.ErrorOnce("[Botania] GroundTelegraph 回调异常: " + ex, ErrorKey + 1);
                    }
                    e.callback = null;
                    e.source = null;
                }
                if (elapsed >= e.warnTicks + e.fadeTicks)
                {
                    entries.RemoveAt(i);
                }
            }
        }

        public static void Clear()
        {
            foreach (Map map in Find.Maps)
            {
                map.GetComponent<MapComponent_GroundTelegraph>()?.Entries.Clear();
            }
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
                List<Entry> entries = map.GetComponent<MapComponent_GroundTelegraph>().Entries;

                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    Entry e = entries[i];
                    int elapsed = now - e.startTick;
                    bool warnDone = elapsed >= e.warnTicks;
                    if (elapsed >= e.warnTicks + e.fadeTicks)
                    {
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
                        mat = e.mat ??= MaterialPool.MatFrom(e.texturePath, ShaderDatabase.Transparent);
                    }
                    else
                    {
                        float t = e.fadeTicks > 0 ? (float)(elapsed - e.warnTicks) / e.fadeTicks : 1f;
                        color = string.IsNullOrEmpty(e.fadeTexturePath) ? e.endColor : Color.white;
                        alpha = 1f - t;
                        mat = e.fadeMat ??= MaterialPool.MatFrom(string.IsNullOrEmpty(e.fadeTexturePath)
                            ? e.texturePath : e.fadeTexturePath, ShaderDatabase.Transparent);
                    }

                    // 预警期按倒计时旋转，轰击时固定方向。
                    float angle = warnDone
                        ? e.spinTurns * 360f
                        : e.spinTurns * 360f * (float)elapsed / e.warnTicks;

                    Vector3 pos = e.DrawPosition(warnDone);
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    block.SetColor(ShaderPropertyIDs.Color, new Color(color.r, color.g, color.b, color.a * alpha));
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
    }
}
