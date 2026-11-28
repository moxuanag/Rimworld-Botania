using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 造物花的「汇聚流 + 中央魔力球」表现（规格 M6）。
    ///
    /// 汇聚流：每 SpawnEveryTicks tick 在 SpawnRadius 处随机方向生成 SpawnPerBatch 个 mote，
    /// 逐 tick 把 exactPosition 从起点直线插值到花心 —— 四面八方向中心汇聚。
    /// 中央球：每 OrbRefreshTicks tick 在花心 OrbRadius×pulse 内重铺 OrbCount 个粒子，
    /// 位置固定不移动，只随 refresh 重新铺，pulse 用正弦缓慢呼吸。
    ///
    /// 不用 mote 自带的 velocity：本引擎的 MoteThrown.TimeInterval 只在 IntVec3 变化时
    /// 推进位置，花心是建筑会走 WallHit 打断；直接改 exactPosition 更稳
    /// （Mote.DrawMote 按 exactPosition 绘制，见 decomp/Verse/Mote.cs:242）。
    ///
    /// 失败兜底（M6.2）：整段 try/catch + Log.ErrorOnce 只报一次，动画异常绝不影响 GUI。
    /// </summary>
    public static class MatterFlowerOverlay
    {
        private const string MatterMoteDefName = "Botania_Mote_MatterMote";
        private const string BlueMoteDefName = "Mote_SparkThrownFastBlue";
        private const string FallbackMoteDefName = "Botania_Mote_TurretManaSpark";

        private const float SpawnRadius = 2.5f;
        private const float MoteScale = 1.3f;
        /// <summary>实体能量球的球心抬高（格）；粒子终点也抬到这个高度，才叫「汇入球心」。</summary>
        private const float OrbHeight = 0.35f;

        /// <summary>
        /// 平面偏移：贴图里花萼圆心比几何中心偏上，粒子终点要跟能量球
        /// （Building_MatterFlower.OrbOffsetZ）保持一致，否则粒子会飘到球下方、看起来没汇进球里。
        /// 2026-11-28：用户实测 +0.25 仍偏低，按要求再上移两倍该距离 → **0.75 格**。
        /// </summary>
        private const float OrbOffsetZ = 0.75f;
        private const int MaxParticles = 140;
        private const int MaxLifeTicks = 320;   // 原 160，再放慢一倍（约 5.3 秒从外圈飘到球心）
        private const int SpawnEveryTicks = 16; // 8 → 16：数量再减一半（2026-11-28 用户要求）
        private const int SpawnPerBatch = 2;
        private const float OrbRadius = 1.0f;   // 原 0.6 → 球更大，占据花心
        private const int OrbCount = 20;        // 40 → 20：数量再减一半（2026-11-28 用户要求）
        private const int OrbRefreshTicks = 6;  // 原 8
        private const float OrbPulseMin = 0.88f; // 呼吸幅度收窄（球是实心的，别忽大忽小太夸张）
        private const float OrbPulseMax = 1.0f;
        private const float OrbFlattenY = 0.72f; // 关键：Y 方向压扁，模拟从斜上方看球体的透视

        // 注意：本引擎 Mote.DrawMote 每帧把 exactPosition.y 覆写为 altitude + yOffset，
        // 所以高度偏移只能写 mote.yOffset（见 MakeMote）；球体自身的 sy 用世界 XZ 的
        // "屏幕纵向"近似：压扁后放进 Z 分量，做出从斜上方看扁球的透视感。

        // 越靠中心越亮：起点色 → 终点色。
        private static readonly Color FlowStartColor = new Color(0.45f, 0.65f, 1.0f);
        private static readonly Color FlowEndColor = new Color(0.85f, 0.95f, 1.0f);

        private struct Particle
        {
            public Mote Mote;
            public Vector3 Origin;
            public Vector3 Target;
            public int StartTick;
            public bool IsOrb;
        }

        /// <summary>按花分桶：键 = 花本体 Thing，每朵花一份独立粒子表，跨花/跨图彻底隔离。</summary>
        private static readonly Dictionary<Thing, List<Particle>> Buckets = new Dictionary<Thing, List<Particle>>();

        private static ThingDef moteDef;
        private static int lifeTicks = MaxLifeTicks;
        private static bool defResolved;
        private static bool defMissing;
        private static int errorOnceKey;

        // 有些引擎提供 color 字段，本引擎实测只有 instanceColor；两者都没有就跳过着色。
        private static FieldInfo moteColorField;
        private static bool colorFieldResolved;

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

        /// <summary>每 tick 由花的 CompTick 调用一次。</summary>
        public static void Tick(Thing flower, Map map, IntVec3 center, int intervalTicks)
        {
            try
            {
                // 花已销毁/无效：清掉本花的桶，绝不残留粒子。
                if (flower == null || flower.DestroyedOrNull())
                {
                    PurgeBucket(flower);
                    return;
                }
                if (map == null || !center.IsValid)
                {
                    return;
                }
                if (!Buckets.TryGetValue(flower, out List<Particle> bucket))
                {
                    bucket = new List<Particle>();
                    Buckets.Add(flower, bucket);
                }
                int now = GenTicks.TicksGame;
                if (now % Mathf.Max(1, SpawnEveryTicks) == 0)
                {
                    SpawnStream(map, center, now, bucket);
                }
                if (now % Mathf.Max(1, OrbRefreshTicks) == 0)
                {
                    SpawnOrb(map, center, now, bucket);
                }
                UpdateParticles(map, now, bucket);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Botania] 造物花粒子动画异常（已忽略，不影响功能）：" + ex, ErrorKey);
            }
        }

        /// <summary>清掉某朵花的整桶粒子：销毁全部存活 mote，清空列表并移除字典键。</summary>
        private static void PurgeBucket(Thing flower)
        {
            if (flower == null || !Buckets.TryGetValue(flower, out List<Particle> bucket))
            {
                return;
            }
            for (int i = 0; i < bucket.Count; i++)
            {
                Particle p = bucket[i];
                if (p.Mote != null && !p.Mote.Destroyed)
                {
                    p.Mote.Destroy();
                }
            }
            bucket.Clear();
            Buckets.Remove(flower);
        }

        /// <summary>汇聚流：随机方向生成 SpawnPerBatch 个粒子，直线冲向花心。</summary>
        private static void SpawnStream(Map map, IntVec3 center, int now, List<Particle> bucket)
        {
            ThingDef def = ResolveMoteDef();
            if (def == null)
            {
                return;
            }
            // 终点抬到球心高度（与 Building_MatterFlower 一致）。y 分量只用于插值起点，
            // 真正绘制高度由 mote.yOffset 决定（DrawMote 每帧覆写 exactPosition.y）。
            Vector3 target = center.ToVector3Shifted() + Vector3.up * OrbHeight + new Vector3(0f, 0f, OrbOffsetZ);
            for (int i = 0; i < SpawnPerBatch; i++)
            {
                float angle = Rand.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                // 半径加一点随机抖动，避免粒子起点太整齐。
                float radius = SpawnRadius + Rand.Range(-0.3f, 0.3f);
                Vector3 origin = target + dir * radius;

                Mote mote = MakeMote(def, map, center, origin, MoteScale);
                if (mote == null)
                {
                    continue;
                }
                // 让粒子飘到球的高度：DrawMote 会把 exactPosition.y 覆写为 altitude+yOffset，
                // 所以高度只能靠 yOffset 表达（写 exactPosition.y 无效）。
                mote.yOffset = OrbHeight;
                bucket.Add(new Particle
                {
                    Mote = mote,
                    Origin = origin,
                    Target = target,
                    StartTick = now,
                    IsOrb = false
                });
            }
            TrimParticles(bucket);
        }

        /// <summary>
        /// 中央魔力球：用「多层球」透视错觉铺一颗悬浮的实心球。
        /// 球坐标体积均匀采样 → Y 方向按 OrbFlattenY 压扁 → 投影到斜上方俯视的平面。
        /// 不移动位置，只按 OrbRefreshTicks 重铺；重铺的随机分布 + 正弦呼吸产生「活球」质感。
        /// </summary>
        private static void SpawnOrb(Map map, IntVec3 center, int now, List<Particle> bucket)
        {
            ThingDef def = ResolveMoteDef();
            if (def == null)
            {
                return;
            }
            // 先清本桶旧球体粒子：只清 IsOrb，不碰汇聚流。
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                Particle old = bucket[i];
                if (old.IsOrb)
                {
                    bucket.RemoveAt(i);
                    if (old.Mote != null && !old.Mote.Destroyed)
                    {
                        old.Mote.Destroy();
                    }
                }
            }

            float pulse = Mathf.Lerp(
                OrbPulseMin,
                OrbPulseMax,
                0.5f + 0.5f * Mathf.Sin(now * 0.08f));
            float r = OrbRadius * pulse;
            Vector3 target = center.ToVector3Shifted() + new Vector3(0f, 0f, OrbOffsetZ);

            for (int i = 0; i < OrbCount; i++)
            {
                // 均匀球体内部采样（避免只堆在表面）。
                float u = Rand.Value;
                float rr = r * Mathf.Pow(u, 1f / 3f);            // 体积均匀：半径的立方与体积成正比
                float theta = Rand.Range(0f, 2f * Mathf.PI);      // 方位角 0..2PI
                float phi = Mathf.Acos(Rand.Range(-1f, 1f));     // 极角 0..PI
                float sx = rr * Mathf.Sin(phi) * Mathf.Cos(theta);
                float sz = rr * Mathf.Sin(phi) * Mathf.Sin(theta);
                float sy = rr * Mathf.Cos(phi) * OrbFlattenY;    // Y 压扁 → 透视球

                // 本引擎 XZ 是地面平面、Y 是高度，但 exactPosition.y 会被 DrawMote 覆写，
                // 所以把压扁后的 sy 折进屏幕纵向（Z 分量）当作扁球投影；悬浮高度走 mote.yOffset。
                Vector3 pos = target + new Vector3(sx, 0f, sz + sy * 0.35f);

                Mote mote = MakeMote(def, map, center, pos, MoteScale * 0.9f);
                if (mote == null)
                {
                    continue;
                }
                // DrawMote 每帧把 y 覆写为 altitude + yOffset，悬浮高度只能靠 yOffset 实现。
                mote.yOffset = 0.35f;                              // 约 0.35 格高，飘在花萼上
                bucket.Add(new Particle
                {
                    Mote = mote,
                    Origin = pos,
                    Target = target,
                    StartTick = now,
                    IsOrb = true
                });
            }
            TrimParticles(bucket);
        }

        /// <summary>生成并放置一个 mote；失败返回 null。</summary>
        private static Mote MakeMote(ThingDef def, Map map, IntVec3 spawnCell, Vector3 pos, float scale)
        {
            Thing thing = ThingMaker.MakeThing(def, null);
            Mote mote = thing as Mote;
            if (mote == null)
            {
                return null;
            }
            mote.exactPosition = pos;
            mote.Scale = scale;
            // 生成格用中心格：exactPosition 才是绘制位置，避免花贴着地图边缘时生成到界外。
            GenSpawn.Spawn(mote, spawnCell, map, WipeMode.Vanish);
            return mote;
        }

        /// <summary>上限保护：从本桶头部 FIFO 销毁，球体与流线统一按加入顺序处理。</summary>
        private static void TrimParticles(List<Particle> bucket)
        {
            while (bucket.Count > MaxParticles)
            {
                Particle oldest = bucket[0];
                bucket.RemoveAt(0);
                if (oldest.Mote != null && !oldest.Mote.Destroyed)
                {
                    oldest.Mote.Destroy();
                }
            }
        }

        private static void UpdateParticles(Map map, int now, List<Particle> bucket)
        {
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                Particle p = bucket[i];
                Mote mote = p.Mote;
                if (mote == null || mote.Destroyed)
                {
                    bucket.RemoveAt(i);
                    continue;
                }
                // 别的地图上的 mote 由那朵花自己推进，这里不碰。
                if (mote.Map != map)
                {
                    continue;
                }
                // 球体粒子不插值位置，也不按寿命销毁（由 SpawnOrb 统一刷新）。
                if (p.IsOrb)
                {
                    continue;
                }
                float ageTicks = now - p.StartTick;
                float progress = ageTicks / (float)lifeTicks;
                if (ageTicks >= MaxLifeTicks || progress >= 1f)
                {
                    bucket.RemoveAt(i);
                    mote.Destroy();
                    continue;
                }
                // 直线插值（先快后慢，越靠近中心越缓），末帧精确落到格心。
                float t = 1f - (1f - progress) * (1f - progress);
                mote.exactPosition = Vector3.Lerp(p.Origin, p.Target, t);
                ApplyFlowColor(mote, progress);
            }
        }

        /// <summary>
        /// 按进度把颜色从冷蓝插到近白（越靠中心越亮）。
        /// 本引擎 Mote 实测只有 instanceColor、没有 color，用反射兼容两种字段名；都没有就跳过。
        /// </summary>
        private static void ApplyFlowColor(Mote mote, float progress)
        {
            if (!colorFieldResolved)
            {
                colorFieldResolved = true;
                Type t = typeof(Mote);
                moteColorField = t.GetField("color", BindingFlags.Public | BindingFlags.Instance)
                    ?? t.GetField("instanceColor", BindingFlags.Public | BindingFlags.Instance);
            }
            if (moteColorField == null)
            {
                return;
            }
            moteColorField.SetValue(mote, Color.Lerp(FlowStartColor, FlowEndColor, progress));
        }

        private static ThingDef ResolveMoteDef()
        {
            if (defResolved)
            {
                return defMissing ? null : moteDef;
            }
            defResolved = true;
            // 首选模组自带的长寿命 mote（2.5 秒），否则回退原版短寿命火花（0.2 秒）。
            moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(MatterMoteDefName);
            if (moteDef == null)
            {
                moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(BlueMoteDefName);
            }
            if (moteDef == null)
            {
                moteDef = DefDatabase<ThingDef>.GetNamedSilentFail(FallbackMoteDefName);
            }
            if (moteDef == null)
            {
                defMissing = true;
                Log.ErrorOnce(
                    "[Botania] 造物花：找不到可用的 mote def（" + MatterMoteDefName + " / " + BlueMoteDefName + " / " + FallbackMoteDefName + "），粒子动画已停用。",
                    ErrorKey);
                return null;
            }
            // 插值寿命跟 mote def 的 Lifespan 对齐，免得「我们还在推它、它已经自己消失了」。
            // 但汇聚流最长 MaxLifeTicks，球体不按此寿命销毁。
            float lifespanSecs = moteDef.mote != null ? moteDef.mote.Lifespan : 0.2f;
            lifeTicks = Mathf.Clamp(Mathf.CeilToInt(lifespanSecs * 60f), 6, MaxLifeTicks);
            return moteDef;
        }
    }
}
