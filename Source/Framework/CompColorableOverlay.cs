using System;
using System.Collections.Generic;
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
    /// · overlayTexPath    变色层（纯白透明底；颜色来源见 preferGlowColor 与
    ///                     CompManaLamp.FollowGlowColor：跟随用 GlowColor，固定用 CompColorable.Color）。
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

        // 颜色来源偏好：true = 优先 CompGlower.GlowColor（跟随模式）；false = 优先 CompColorable.Color。
        // 仅当 parent 上没有 CompManaLamp 时生效——有 ManaLamp 时听它的运行时 FollowGlowColor 开关。
        public bool preferGlowColor;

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
    /// 颜色每帧在 PostDraw 内从 parent 重新读取（跟随模式取 CompGlower.GlowColor，
    /// 固定模式取 CompColorable.Color，都没有用白色），**绝不缓存 tint 本身**，
    /// 因此玩家用原版颜色按钮改灯光色后下一帧地板自动跟着变。
    /// 地灯的跟随/固定由玩家 Gizmo 开关（CompManaLamp.FollowGlowColor）决定；
    /// 没有 ManaLamp 的建筑由 XML 的 preferGlowColor 决定。
    ///
    /// 染色方式：把颜色**烤进材质**（MaterialPool.MatFrom(tex, shader, color)），
    /// 按「量化后的颜色」做材质缓存；MaterialPropertyBlock.SetColor 仅保留作辅助手段，
    /// 在本引擎的 Cutout shader 上它不生效，因此**不能**作为唯一染色途径。
    /// 颜色每帧重新计算并查桶：灯光换色时取到不同颜色的材质，地板立即跟着变。
    ///
    /// 整段绘制 try/catch + Log.ErrorOnce，异常绝不冒到 GUI 层。
    /// </summary>
    [StaticConstructorOnStartup]
    public class CompColorableOverlay : ThingComp
    {
        private const int ErrorKey = 0x4D41_4F4C; // "MAOL"

        private static readonly MaterialPropertyBlock PropertyBlock = new MaterialPropertyBlock();

        // 变色层材质缓存：颜色直接烤进材质（MaterialPool.MatFrom 的 color 参数），
        // 按量化后的颜色分桶；桶数上限 256，超过就清空重来。
        // 路径来自 CompProperties，代码里没有硬编码；路径变化时整表失效。
        // 固定层通常由 Def 的 graphicData 负责画；baseOnTop 时再用 baseTexPath 补画一次。
        private const int ColorBucketLimit = 256;
        private readonly Dictionary<int, Material> overlayMatsByColor = new Dictionary<int, Material>();
        private string resolvedOverlayPath2;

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

                // 颜色来源（四分支，每帧在 PostDraw 内重新读取，绝不缓存 tint）：
                // 1) 跟随模式（prefer）且有 CompGlower → GlowColor；
                // 2) 否则有 CompColorable → Color；
                // 3) 否则有 CompGlower → GlowColor；
                // 4) 都没有 → 白色。
                // 地灯的跟随开关是运行时状态：有 CompManaLamp 时听它，其它建筑用 XML 的 preferGlowColor。
                CompGlower glower = parent.TryGetComp<CompGlower>();
                CompColorable colorable = parent.TryGetComp<CompColorable>();
                CompManaLamp lamp = parent.TryGetComp<CompManaLamp>();
                bool prefer = lamp != null ? lamp.FollowGlowColor : p.preferGlowColor;

                Color tint;
                if (prefer && glower != null)
                {
                    tint = glower.GlowColor.ToColor;
                }
                else if (colorable != null)
                {
                    tint = colorable.Color;
                }
                else if (glower != null)
                {
                    tint = glower.GlowColor.ToColor;
                }
                else
                {
                    tint = Color.white;
                }
                // 颜色烤进材质：按每帧算出的 tint 量化分桶取材质（不缓存 tint 本身）。
                Material overlay = GetOverlayMaterial(p.overlayTexPath, tint);
                if (overlay == null)
                {
                    return;
                }

                // PropertyBlock 仅作辅助：本引擎 Cutout shader 上它不生效，
                // 真正让颜色生效的是上面 MatFrom 时烤进材质的颜色。
                PropertyBlock.SetColor(ShaderPropertyIDs.Color, tint);

                float offset = Mathf.Abs(p.overlayAltitudeOffset);
                Vector3 loc = parent.DrawPos;
                float size = Mathf.Max(0.01f, p.overlayDrawSize);
                Vector3 scale = new Vector3(size, 1f, size);

                Matrix4x4 matrix = default(Matrix4x4);

                if (!p.OverlayOnTop)
                {
                    // 方案 A（baseOnTop / 地灯）：不依赖深度测试。先用抬高的 y 画发光方块，
                    // 再用 graphicData 的贴图在原深度补画一次固定层（铁皮框画两次）。
                    // 视觉顺序：框(Def先画) → 方块(抬高) → 框(补画)，方块从镂空处露出、边缘被框遮住。
                    // 不写死地灯：任何 renderOrder=baseOnTop 的灯都走这条路。
                    Material baseMat = GetBaseMaterial(p.baseTexPath);
                    Vector3 overlayLoc = loc;
                    overlayLoc.y += offset;
                    matrix.SetTRS(overlayLoc, Quaternion.identity, scale);
                    Graphics.DrawMesh(MeshPool.plane10, matrix, overlay, 0, null, 0, PropertyBlock);

                    // 固定层始终补画：baseTexPath 缺失/贴图未找到时也能保住方框。
                    matrix.SetTRS(loc, Quaternion.identity, scale);
                    if (baseMat != null)
                    {
                        Graphics.DrawMesh(MeshPool.plane10, matrix, baseMat, 0, null, 0);
                    }
                    else if (parent.Graphic != null)
                    {
                        parent.Graphic.Draw(loc, parent.Rotation, parent);
                    }
                }
                else
                {
                    // 路灯 / 壁灯：灯头/灯罩盖在柱身/外壳上。绘制路径与改动前完全一致。
                    loc.y += offset;
                    matrix.SetTRS(loc, Quaternion.identity, scale);
                    Graphics.DrawMesh(MeshPool.plane10, matrix, overlay, 0, null, 0, PropertyBlock);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Botania: CompColorableOverlay.PostDraw failed: " + e, ErrorKey);
            }
        }

        /// <summary>
        /// 取「变色层」材质。颜色直接烤进材质（MaterialPool.MatFrom 的 color 参数），
        /// 因为本引擎 Cutout shader 上 MaterialPropertyBlock.SetColor 不生效。
        /// tint 每帧重算、绝不缓存；颜色先量化（每通道 1/32 步进）后作 key，
        /// 桶数有限，超过上限就整表清空重来。
        /// </summary>
        private Material GetOverlayMaterial(string path, Color tint)
        {
            if (overlayMatsByColor == null)
            {
                return null;
            }
            if (resolvedOverlayPath2 != path)
            {
                overlayMatsByColor.Clear();
                resolvedOverlayPath2 = path;
            }

            // 量化颜色：每通道 1/32 步进，避免每帧生成新材质。
            Color q = new Color(
                Mathf.Round(tint.r * 31f) / 31f,
                Mathf.Round(tint.g * 31f) / 31f,
                Mathf.Round(tint.b * 31f) / 31f,
                tint.a);
            int key = (Mathf.RoundToInt(q.r * 255f) << 16) | (Mathf.RoundToInt(q.g * 255f) << 8) | Mathf.RoundToInt(q.b * 255f);

            Material mat;
            if (!overlayMatsByColor.TryGetValue(key, out mat) || mat == null)
            {
                if (overlayMatsByColor.Count >= ColorBucketLimit)
                {
                    overlayMatsByColor.Clear();
                }
                Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
                if (tex == null)
                {
                    return null;
                }
                mat = MaterialPool.MatFrom(tex, ShaderDatabase.Cutout, q);
                overlayMatsByColor[key] = mat;
            }
            return mat;
        }

        // baseOnTop 补画固定层用的材质；路径来自 CompProperties.baseTexPath，无硬编码。
        private Material baseMat;
        private string resolvedBasePath;

        private Material GetBaseMaterial(string path)
        {
            if (path.NullOrEmpty())
            {
                return null;
            }
            if (baseMat == null || resolvedBasePath != path)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
                if (tex == null)
                {
                    return null;
                }
                resolvedBasePath = path;
                baseMat = MaterialPool.MatFrom(tex, ShaderDatabase.Cutout, Color.white);
            }
            return baseMat;
        }
    }
}
