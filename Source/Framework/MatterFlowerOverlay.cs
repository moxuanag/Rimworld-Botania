using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 造物花的「中央 3×3 汇聚」表现（规格 M6）。
    ///
    /// 做什么：每 <c>particleIntervalTicks</c> tick 在中央 3×3 的**外缘**（半径 1.5 格）
    /// 按当前旋转角生成 2 个蓝色魔力 mote，然后由花的 <c>CompTick</c> 逐 tick 把
    /// <c>Mote.exactPosition</c> 从外缘插值到中心格 —— 也就是「向内汇聚」。
    ///
    /// 为什么不用 mote 自带的 velocity：本引擎的 <c>MoteThrown.TimeInterval</c> 只在
    /// IntVec3 变化时才推进位置，而花的中心 3×3 会「Filled」判定（花自己是建筑），
    /// 走 velocity 会被 WallHit 打断；直接把 <c>exactPosition</c> 插值更稳、也更好看
    /// （<c>Mote.DrawMote</c> 就是按 exactPosition 画的，见 decomp/Verse/Mote.cs:242）。
    ///
    /// 复用现有贴图：仓库里的 mote（TurretManaSpark/GaiaSpark）都是绿白色，没有蓝色；
    /// 这里优先用原版现成的蓝色 SparkThrownBlue，取不到才退回仓库的 TurretManaSpark。
    /// **不新增任何贴图 / Def**。
    ///
    /// 失败兜底（M6.2）：整段 try/catch + <see cref="Log.ErrorOnce"/> 只报一次，
    /// 动画出问题也绝不会打断 GUI。
    /// </summary>
    public static class MatterFlowerOverlay
    {
        /// <summary>蓝色魔力 mote（原版 Core 自带，贴图 Things/Mote/SparkThrownBlue）。</summary>
        private const string BlueMoteDefName = "Mote_SparkThrownFastBlue";

        /// <summary>兜底 mote：仓库自带的绿白魔力微光，保证不会「完全没有动画」。</summary>
        private const string FallbackMoteDefName = "Botania_Mote_TurretManaSpark";

        /// <summary>生成半径（格）：中央 3×3 的外缘，中心到边缘 1.5 格。</summary>
        private const float SpawnRadius = 1.5f;

        /// <summary>单个 mote 的绘制大小（原版 mote 默认 1，缩小一点更精致）。</summary>
        private const float MoteScale = 0.55f;

        /// <summary>同时在场的 mote 上限（防止异常情况下无限堆积）。</summary>
        private const int MaxParticles = 96;

        /// <summary>插值寿命的硬上限（tick）；实际寿命还会按 mote def 的 Lifespan 收窄。</summary>
        private const int MaxLifeTicks = 40;

        private sealed class Particle
        {
            public Mote Mote;
            public Vector3 Origin;
            public Vector3 Target;
            public int StartTick;
        }

        private static readonly List<Particle> Particles = new List<Particle>();

        private static ThingDef moteDef;
        private static int lifeTicks = 12;
        private static bool defResolved;
        private static bool defMissing;
        private static int errorOnceKey;

        private static int ErrorKey
        {
            get
            {
                if (errorOnceKey == 0)
                {
                    errorOnceKey = "Botania.MatterFlowerOverlay".GetHashCode();
                }
                return errorOnceKey;
            }
        }

        /// <summary>
        /// 每 tick 由花的 <c>CompTick</c> 调用一次（M6.1 / M6.3）。
        /// </summary>
        /// <param name="map">花所在地图</param>
        /// <param name="center">花中央格（5×5 的中点）</param>
        /// <param name="intervalTicks">每多少 tick 生成一对 mote</param>
        public static void Tick(Map map, IntVec3 center, int intervalTicks)
        {
            try
            {
                if (map == null || !center.IsValid)
                {
                    return;
                }
                int now = GenTicks.TicksGame;
                int interval = Mathf.Max(1, intervalTicks);
                if (now % interval == 0)
                {
                    SpawnPair(map, center, now);
                }
                UpdateParticles(map, now);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Botania] 造物花粒子动画异常（已忽略，不影响功能）：" + ex, ErrorKey);
            }
        }

        private static void SpawnPair(Map map, IntVec3 center, int now)
        {
            ThingDef def = ResolveMoteDef();
            if (def == null)
            {
                return;
            }
            Vector3 target = center.ToVector3Shifted();
            // 旋转角随时间慢慢转，一对 mote 各取对径，看起来像绕花心转着往下吸。
            float angleBase = now * 0.9f * Mathf.Deg2Rad;
            for (int i = 0; i < 2; i++)
            {
                float angle = angleBase + i * Mathf.PI;
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Vector3 origin = target + dir * SpawnRadius;

                Thing thing = ThingMaker.MakeThing(def, null);
                Mote mote = thing as Mote;
                if (mote == null)
                {
                    return;
                }
                mote.exactPosition = origin;
                mote.Scale = MoteScale;
                // 生成格用中心格：exactPosition 才是绘制位置，Position 只影响剔除，
                // 用中心格可避免花贴着地图边缘时生成到界外。
                GenSpawn.Spawn(mote, center, map, WipeMode.Vanish);
                Particles.Add(new Particle
                {
                    Mote = mote,
                    Origin = origin,
                    Target = target,
                    StartTick = now
                });
            }
            // 上限保护：真出问题（例如某帧反复触发）也不至于越堆越多。
            while (Particles.Count > MaxParticles)
            {
                Particle oldest = Particles[0];
                Particles.RemoveAt(0);
                if (oldest?.Mote != null && !oldest.Mote.Destroyed)
                {
                    oldest.Mote.Destroy();
                }
            }
        }

        private static void UpdateParticles(Map map, int now)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                Mote mote = p.Mote;
                if (mote == null || mote.Destroyed)
                {
                    Particles.RemoveAt(i);
                    continue;
                }
                // 别的地图上的 mote 由那朵花自己推进，这里不碰。
                if (mote.Map != map)
                {
                    continue;
                }
                float progress = (now - p.StartTick) / (float)lifeTicks;
                if (progress >= 1f)
                {
                    Particles.RemoveAt(i);
                    mote.Destroy();
                    continue;
                }
                // 先快后慢（越靠近中心越缓），并在最后一帧落到格心。
                float t = 1f - (1f - progress) * (1f - progress);
                mote.exactPosition = Vector3.Lerp(p.Origin, p.Target, t);
            }
        }

        private static ThingDef ResolveMoteDef()
        {
            if (defResolved)
            {
                return defMissing ? null : moteDef;
            }
            defResolved = true;
            moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(BlueMoteDefName);
            if (moteDef == null)
            {
                moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(FallbackMoteDefName);
            }
            if (moteDef == null)
            {
                defMissing = true;
                Log.ErrorOnce(
                    "[Botania] 造物花：找不到可用的 mote def（" + BlueMoteDefName + " / " + FallbackMoteDefName + "），粒子动画已停用。",
                    ErrorKey);
                return null;
            }
            // 插值寿命跟 mote def 的 Lifespan 对齐，免得「我们还在推它、它已经自己消失了」。
            float lifespanSecs = moteDef.mote != null ? moteDef.mote.Lifespan : 0.2f;
            lifeTicks = Mathf.Clamp(Mathf.CeilToInt(lifespanSecs * 60f), 6, MaxLifeTicks);
            return moteDef;
        }
    }
}
