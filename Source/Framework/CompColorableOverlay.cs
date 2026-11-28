using System;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 可配置的两层贴图：固定层 + 染色层。
    ///
    /// 规格 L5：加第 4 盏灯只需写 XML —— C# 里没有任何贴图路径字面量，
    /// 两张贴图路径、上下层关系、缩放与高度偏移全部由本 Properties 提供。
    ///
    /// 字段：
    /// · baseTexPath       固定层（结构件，不染色）。Def 的 graphicData 负责画它；此字段仅作配置说明。
    /// · overlayTexPath    变色层（纯白透明底，颜色来自 parent.CompColorable.Color，
    ///                     取不到时回退到 CompGlower.GlowColor；两者都没有用白色）。
    /// · renderOrder       "overlayOnTop"（默认）或 "baseOnTop"，决定哪一层在上面。
    /// · overlayAltitudeOffset  高度差的正数幅度（默认 0.01）；符号由 renderOrder 决定。
    /// · overlayDrawSize   变色层缩放（默认 1）。
    /// · overlayOnTop      renderOrder 的可选布尔别名（任务书兼容，不写时由 renderOrder 决定）。
    /// </summary>
    public class CompProperties_ColorableOverlay : CompProperties
    {
        public string baseTexPath;
        public string overlayTexPath;
        // null = 由 overlayAltitudeOffset 的符号决定（任务书约定：负数为 baseOnTop）；
        // 写 "overlayOnTop"/"baseOnTop" 时显式覆盖（规格 L5 的 renderOrder）。
        public string renderOrder;
        public float overlayAltitudeOffset = 0.01f;
        public float overlayDrawSize = 1f;

        // 任务书兼容别名：null 表示完全按 renderOrder 决定，true/false 显式覆盖。
        public bool? overlayOnTop;

        public CompProperties_ColorableOverlay()
        {
            compClass = typeof(CompColorableOverlay);
        }

        /// <summary>true = 变色层画在固定层之上；false = 固定层画在变色层之上（地灯铁皮框压住方块）。</summary>
        public bool OverlayOnTop
        {
            get
            {
                if (overlayOnTop.HasValue)
                {
                    return overlayOnTop.Value;
                }
                if (!renderOrder.NullOrEmpty())
                {
                    return !string.Equals(renderOrder, "baseOnTop", StringComparison.OrdinalIgnoreCase);
                }
                // 没写 renderOrder 时看 offset 符号：负数 = baseOnTop（任务书写法）。
                return overlayAltitudeOffset >= 0f;
            }
        }

        public override System.Collections.Generic.IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            if (overlayTexPath.NullOrEmpty())
            {
                yield return parentDef.defName + " has CompProperties_ColorableOverlay without overlayTexPath.";
            }
        }
    }

    /// <summary>
    /// 只把「变色层」染成玩家选的颜色，固定层保持 Def 原色。
    ///
    /// 绘制机制：**Comp.PostDraw()**。decomp 证实 Verse.ThingWithComps.DrawAt（本引擎）
    /// 每帧调用 Comps_PostDraw() → comps[i].PostDraw()，所以建筑上的 comp 钩子是可靠的。
    /// 不用 Building 子类：那会把「加第 4 盏灯」变成写 C#，违反规格 L5。
    ///
    /// 颜色每帧从 parent 的 CompColorable.Color 读取；本引擎 decomp 证实原版换色按钮
    /// 实际只改 CompGlower.GlowColor，故 CompColorable 取不到时回退到它（都没有用白色）。
    /// 颜色通过 **MaterialPropertyBlock** 注入到共享材质，绝不修改 MaterialPool 里的共享实例，
    /// 因此玩家用原版颜色按钮改色后下一帧立刻生效，无需重建。
    ///
    /// 整段绘制 try/catch + Log.ErrorOnce，异常绝不冒到 GUI 层。
    /// </summary>
    [StaticConstructorOnStartup]
    public class CompColorableOverlay : ThingComp
    {
        private const int ErrorKey = 0x4D41_4F4C; // "MAOL"

        private static readonly MaterialPropertyBlock PropertyBlock = new MaterialPropertyBlock();

        // 变色层贴图懒加载 + 缓存；路径来自 CompProperties，代码里没有硬编码。
        // 固定层由 Def 的 graphicData 负责画（baseTexPath 仅作配置说明/未来扩展保留）。
        private Material overlayMat;
        private string resolvedOverlayPath;

        private CompProperties_ColorableOverlay Props => (CompProperties_ColorableOverlay)props;

        public override void PostDraw()
        {
            base.PostDraw();

            if (props == null || !parent.Spawned)
            {
                return;
            }

            try
            {
                CompProperties_ColorableOverlay p = Props;
                if (p.overlayTexPath.NullOrEmpty())
                {
                    return;
                }

                Material overlay = GetOverlayMaterial(p.overlayTexPath);
                if (overlay == null)
                {
                    return;
                }

                // 颜色来源：优先原版 CompColorable.Color；本引擎换色按钮实际只改
                // CompGlower.GlowColor，故取不到时回退到它（都没有用白色）。每帧读，改色即时生效。
                CompColorable colorable = parent.TryGetComp<CompColorable>();
                Color tint;
                if (colorable != null)
                {
                    tint = colorable.Color;
                }
                else
                {
                    CompGlower glower = parent.TryGetComp<CompGlower>();
                    tint = glower != null ? glower.GlowColor.ToColor : Color.white;
                }
                PropertyBlock.SetColor(ShaderPropertyIDs.Color, tint);

                float offset = Mathf.Abs(p.overlayAltitudeOffset);
                Vector3 loc = parent.DrawPos;
                float size = Mathf.Max(0.01f, p.overlayDrawSize);
                Vector3 scale = new Vector3(size, 1f, size);

                if (!p.OverlayOnTop)
                {
                    // 地灯：发光方块在下，铁皮框（Def graphicData 画的固定层）在上。
                    // 把变色层压低一点，让上层框子的镂空处露出方块。
                    loc.y -= offset;
                }
                else
                {
                    // 路灯 / 壁灯：灯头/灯罩盖在柱身/外壳上。
                    loc.y += offset;
                }

                Matrix4x4 matrix = default(Matrix4x4);
                matrix.SetTRS(loc, Quaternion.identity, scale);
                Graphics.DrawMesh(MeshPool.plane10, matrix, overlay, 0, null, 0, PropertyBlock);
                // baseOnTop：固定层（铁皮框）由 Def graphicData 先画，且发光层已压低 y，
                // 深度测试会让镂空处露出方块、框体遮住方块边缘 —— 无需二次重绘固定层。
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Botania: CompColorableOverlay.PostDraw failed: " + e, ErrorKey);
            }
        }

        private Material GetOverlayMaterial(string path)
        {
            if (overlayMat == null || resolvedOverlayPath != path)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
                if (tex == null)
                {
                    return null;
                }
                resolvedOverlayPath = path;
                overlayMat = MaterialPool.MatFrom(tex, ShaderDatabase.Cutout, Color.white);
            }
            return overlayMat;
        }
    }
}
