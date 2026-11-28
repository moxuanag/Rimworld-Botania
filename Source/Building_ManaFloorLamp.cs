using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力地灯：一块纯色发光地板，颜色可跟随灯光、也可固定自选。
    ///
    /// **实现方式（第 4 版，终于走的是引擎正规路子）**：
    /// 之前三版都失败，根因是**在 comp 的 PostDraw 里额外叠一层**（PropertyBlock.SetColor /
    /// MaterialPool 烤色 / 自绘 DrawMesh 不调 base），这些都不是引擎认可的染色路径。
    ///
    /// 引擎真正的染色入口是 **`Thing.DrawColor`**：
    /// `GraphicData.GraphicColoredFor(Thing t)`（decomp Verse/GraphicData.cs:206）会读
    /// `t.DrawColor`，与 `Graphic.Color` 不一致时返回 `Graphic.GetColoredVersion(shader, t.DrawColor, ...)`。
    /// 所以我们只要**重写 `DrawColor`**，把当前 tint 返回给引擎，Def 的 graphicData 就会自动被染成该颜色 ——
    /// 不需要自绘、不需要叠加层、不需要造材质，也不会被任何东西盖住。
    ///
    /// 颜色来源（每帧重算，无缓存）：
    ///   · 跟随模式 → `CompGlower.GlowColor`
    ///   · 固定模式 → `CompColorable.Color`
    /// 跟随/固定由 `CompManaLamp.FollowGlowColor` 的运行时开关决定；
    /// 若没有 CompManaLamp（其它用本类的建筑），回退到 XML 的 `preferGlowColor`。
    ///
    /// 存档兼容：本类不新增任何 Scribe 字段，只重写了绘制用的只读属性。
    /// </summary>
    public class Building_ManaFloorLamp : Building
    {
        // 限频诊断：每 5 秒最多一条，避免每帧刷屏；只对选中的地灯输出，方便定位。
        private const int DiagIntervalTicks = 300;
        private int lastDiagTick = -9999;

        /// <summary>
        /// 引擎通过这个属性决定贴图染成什么颜色（见类注释里的 GraphicColoredFor 链路）。
        /// **必须每帧重算**，这样玩家改灯光色 / 用原版换色 UI 改色后立刻生效。
        /// </summary>
        public override Color DrawColor
        {
            get
            {
                Color result = base.DrawColor;
                string source = "base";
                try
                {
                    CompGlower glower = GetComp<CompGlower>();
                    CompColorable colorable = GetComp<CompColorable>();
                    CompManaLamp lamp = GetComp<CompManaLamp>();

                    // 有没有 CompManaLamp 决定听运行时开关还是默认跟随
                    bool follow = lamp == null || lamp.FollowGlowColor;

                    if (follow && glower != null)
                    {
                        result = glower.GlowColor.ToColor;
                        source = "GlowColor(follow)";
                    }
                    else if (colorable != null)
                    {
                        result = colorable.Color;
                        source = "Colorable(fixed)";
                    }
                    else if (glower != null)
                    {
                        result = glower.GlowColor.ToColor;
                        source = "GlowColor(fallback)";
                    }

                    // 只对选中的地灯限频输出：把「跟随开关 / 各颜色源 / 最终返回值」都打出来。
                    if (Find.Selector != null && Find.Selector.IsSelected(this))
                    {
                        int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
                        if (now - lastDiagTick >= DiagIntervalTicks)
                        {
                            lastDiagTick = now;
                            Color glow = glower != null ? glower.GlowColor.ToColor : new Color(-1f, -1f, -1f);
                            Color col = colorable != null ? colorable.Color : new Color(-1f, -1f, -1f);
                            Log.Message(string.Format(
                                "[Botania][地灯诊断] follow={0} source={1} result=({2:F3},{3:F3},{4:F3},{5:F2}) glow=({6:F3},{7:F3},{8:F3}) colorable=({9:F3},{10:F3},{11:F3})",
                                follow, source,
                                result.r, result.g, result.b, result.a,
                                glow.r, glow.g, glow.b,
                                col.r, col.g, col.b));
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Log.ErrorOnce("Botania: Building_ManaFloorLamp.DrawColor failed: " + e, 0x4D46_4C50);
                }
                // 关键：glowColor 的 alpha 是 0（灯光颜色不用 alpha），
                // 但 DrawColor 的 alpha 决定贴图透明度 —— 直接返回会让整块砖透明/消失。
                result.a = 1f;
                return result;
            }
        }
    }
}
