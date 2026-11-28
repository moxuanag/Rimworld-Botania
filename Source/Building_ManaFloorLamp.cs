using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力地灯：**自绘整块地板**，不叠加任何额外图层。
    ///
    /// 为什么不用 CompColorableOverlay：那套逻辑靠 comp 的 PostDraw 在 Def 自己的
    /// graphicData 之上再画一层。无论用 MaterialPropertyBlock 还是把颜色烤进材质，
    /// 这一层都可能被 Def 的原色贴图盖住 / 被深度排序压在下面，玩家看到的永远是原色。
    /// 本类直接重写 DrawAt、**不调 base.DrawAt**（不让 Def 画原色贴图），
    /// 整盏灯只画一层，材质就是当前 tint 对应的那一张，因此颜色必然可见。
    ///
    /// 颜色每帧在 DrawAt 里重算（跟随模式取 CompGlower.GlowColor，固定模式取
    /// CompColorable.Color），**没有 tint 字段缓存**；只有材质按量化颜色分桶缓存，
    /// 所以玩家改灯光色 / 用原版换色 UI 改色后下一帧立刻跟着变。
    ///
    /// 材质创建方式：**不走 MaterialPool**，用 new Material(ShaderDatabase.Transparent)
    /// 并把 color 直接写在这个实例上。理由见 GetTintedMaterial 的注释。
    ///
    /// 存档兼容：本类不新增任何 Scribe 字段，只是换了 thingClass。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Building_ManaFloorLamp : Building
    {
        private const int ColorBucketLimit = 256;
        private const int ErrorKey = 0x4D46_4C50; // "MFLP"

        /// <summary>材质缓存：key = 量化后的 RGB（每通道 1/32 步进），上限 256 桶。</summary>
        private static readonly Dictionary<int, Material> MatsByColor = new Dictionary<int, Material>();

        /// <summary>贴图路径变化时整表失效（同一类可服务不同 graphicData 的地灯）。</summary>
        private static string cachedTexPath;

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // 刻意不调 base.DrawAt：Def 的 graphicData 会把原色贴图盖在我们这一层上面。
            try
            {
                Color tint = CurrentTint();
                Material mat = GetTintedMaterial(defTexPath, tint);
                if (mat == null)
                {
                    return;
                }

                Matrix4x4 matrix = default(Matrix4x4);
                matrix.SetTRS(drawLoc, Quaternion.identity, Vector3.one);
                Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
            }
            catch (Exception e)
            {
                // 每帧绘制抛异常会打断整层 GUI：只报一次，然后静默放弃这一帧。
                Log.ErrorOnce("Botania: Building_ManaFloorLamp.DrawAt failed: " + e, ErrorKey);
            }
        }

        /// <summary>
        /// 每帧重新读取颜色，绝不缓存 tint 本身：
        /// 有 CompManaLamp 时听它的运行时 FollowGlowColor；否则回退到
        /// CompProperties_ColorableOverlay.preferGlowColor（本 Def 已删该组件，
        /// 此分支仅为其它可能复用本类的 Def / 旧档保留，缺省按跟随处理）。
        /// 跟随且有 CompGlower → GlowColor；否则有 CompColorable → Color；
        /// 再回退 GlowColor；都没有 → 白色。
        /// </summary>
        private Color CurrentTint()
        {
            CompManaLamp lamp = this.TryGetComp<CompManaLamp>();
            bool follow;
            if (lamp != null)
            {
                follow = lamp.FollowGlowColor;
            }
            else
            {
                CompProperties_ColorableOverlay p = def.GetCompProperties<CompProperties_ColorableOverlay>();
                follow = p == null || p.preferGlowColor;
            }

            CompGlower glower = this.TryGetComp<CompGlower>();
            CompColorable colorable = this.TryGetComp<CompColorable>();

            if (follow && glower != null)
            {
                return glower.GlowColor.ToColor;
            }
            if (colorable != null)
            {
                return colorable.Color;
            }
            if (glower != null)
            {
                return glower.GlowColor.ToColor;
            }
            return Color.white;
        }

        /// <summary>
        /// 按量化颜色取材质。用 new Material 而不走 MaterialPool.MatFrom(tex, shader, color)：
        /// 上一轮正是 MatFrom + Cutout 失败—— pooled 材质由缓存键决定，
        /// 颜色未必落在最终用于绘制的那个实例上，且 Cutout shader 在本引擎里不保证吃 _Color。
        /// 自建材质则把 color 写在**这一个确切用于 DrawMesh 的实例**上，
        /// 配合 MatterFlower 已实测可绘制、且响应 _Color 的 ShaderDatabase.Transparent，
        /// 颜色一定能进 shader。桶满就清表，避免颜色频繁变化时无限增长。
        /// </summary>
        private static Material GetTintedMaterial(string path, Color tint)
        {
            Color q = new Color(
                Mathf.Round(tint.r * 31f) / 31f,
                Mathf.Round(tint.g * 31f) / 31f,
                Mathf.Round(tint.b * 31f) / 31f,
                1f);
            int key = (Mathf.RoundToInt(q.r * 255f) << 16)
                | (Mathf.RoundToInt(q.g * 255f) << 8)
                | Mathf.RoundToInt(q.b * 255f);

            Material mat;
            if (MatsByColor.TryGetValue(key, out mat) && mat != null)
            {
                return mat;
            }
            if (MatsByColor.Count >= ColorBucketLimit)
            {
                MatsByColor.Clear();
            }

            if (path.NullOrEmpty())
            {
                return null;
            }
            if (cachedTexPath != path)
            {
                MatsByColor.Clear();
                cachedTexPath = path;
            }

            Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
            if (tex == null)
            {
                return null;
            }
            mat = new Material(ShaderDatabase.Transparent) { color = q, mainTexture = tex };
            MatsByColor[key] = mat;
            return mat;
        }

        /// <summary>绘制用的贴图取自 Def 自己的 graphicData，C# 里没有硬编码路径。</summary>
        private string defTexPath => def != null && def.graphicData != null ? def.graphicData.texPath : null;
    }
}
