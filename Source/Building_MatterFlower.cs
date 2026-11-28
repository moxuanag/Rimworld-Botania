using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 造物花：在花心上方绘制一颗「会呼吸的蓝色能量球」，作为粒子汇聚的视觉焦点。
    ///
    /// 绘制走 <see cref="Building.DrawAt"/>（本引擎建筑重写 DrawAt，见 Building_ManaPool），
    /// 用 MeshPool.plane10 + Graphics.DrawMesh 画一张朝上的 quad；颜色通过
    /// MaterialPropertyBlock 每帧写入，避免修改 MaterialPool 里共享的材质。
    ///
    /// 呼吸周期 2.4 秒：缩放 0.85~1.15、透明度 0.75~1.0（同相）；
    /// 外圈涟漪反相：球越大越淡、球越小越亮。
    ///
    /// 存档兼容：本类不新增任何 Scribe 字段，只是换了 thingClass，
    /// 老档里花的组件状态仍由 <see cref="CompMatterFlower"/> 保存。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Building_MatterFlower : Building
    {
        /// <summary>亮白核心 + 青蓝中层 + 深蓝边缘 + 柔光晕的贴图（128×128 RGBA）。</summary>
        private static readonly Material OrbMat =
            MaterialPool.MatFrom("Things/Building/Botania/MatterOrb", ShaderDatabase.Transparent);

        /// <summary>用于每帧写入 alpha 的属性块；共享缓存材质绝不直接改色。</summary>
        private static readonly MaterialPropertyBlock OrbPropertyBlock = new MaterialPropertyBlock();

        /// <summary>球心相对花心的抬高（世界单位，格）。</summary>
        private const float OrbHeight = 0.35f;

        /// <summary>
        /// 平面偏移：贴图里花萼的圆心比贴图几何中心**偏上 16px**（448px 图 = 0.25 格），
        /// 所以球要沿 +Z（北）挪才落在萼口正中。
        /// 2026-11-28 用户实测：先 +0.25 仍偏低，按「再上移两倍该距离」加到 **0.75 格**（0.25 + 2×0.25）。
        /// </summary>
        private const float OrbOffsetZ = 0.75f;

        /// <summary>球的基础直径（世界单位，格）。</summary>
        private const float OrbDiameter = 1.15f;

        /// <summary>呼吸周期（秒）。</summary>
        private const float PulsePeriod = 2.4f;

        /// <summary>外圈涟漪直径范围。</summary>
        private const float RippleMin = 1.6f;
        private const float RippleMax = 1.9f;

        /// <summary>Log.ErrorOnce 用的稳定 key。</summary>
        private const int ErrorKey = 0x4D41_5446; // "MATF"

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);

            try
            {
                // TrueCenter 才是 7×7 建筑的正中心（drawLoc 是 Position 的 shifted 值，偏左后角）。
                Vector3 center = this.TrueCenter();
                center.y += OrbHeight;
                center.z += OrbOffsetZ;   // 对齐贴图里偏上 0.25 格的花萼圆心

                // 呼吸：0.85~1.15，透明度 0.75~1.0，两者同相。
                float now = Time.realtimeSinceStartup;
                float wave = 0.5f + 0.5f * Mathf.Sin(now * 2f * Mathf.PI / PulsePeriod);
                float pulse = 0.85f + 0.30f * wave;
                float alpha = 0.75f + 0.25f * wave;

                // 外圈涟漪：反相——球大时淡、球小时亮。
                float alphaRipple = 0.25f * (1f - (pulse - 0.85f) / 0.30f);
                float rippleDiameter = Mathf.Lerp(RippleMin, RippleMax, wave);
                DrawQuad(center, rippleDiameter, alphaRipple);

                // 本体：同位置、同贴图，略小的直径与更高的不透明度。
                DrawQuad(center, OrbDiameter * pulse, alpha);
            }
            catch (System.Exception e)
            {
                // 每帧绘制抛异常会打断整层 GUI：只报一次，然后静默放弃这一帧。
                Log.ErrorOnce("Botania: Building_MatterFlower.DrawAt failed: " + e, ErrorKey);
            }
        }

        /// <summary>在中心画一张朝上的 quad，用属性块注入透明度（共享材质保持不变）。</summary>
        private static void DrawQuad(Vector3 center, float diameter, float alpha)
        {
            OrbPropertyBlock.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, alpha));
            Matrix4x4 m = default(Matrix4x4);
            m.SetTRS(center, Quaternion.identity, new Vector3(diameter, 1f, diameter));
            Graphics.DrawMesh(MeshPool.plane10, m, OrbMat, 0, null, 0, OrbPropertyBlock);
        }
    }
}
