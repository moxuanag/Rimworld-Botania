using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Botania
{
    /// <summary>
    /// Boss 技能的「表现层」工具：音效 + 粒子 + 闪烁。
    ///
    /// ============ 为什么要单独一层 ============
    /// 魔鹿三个技能、守望者三个技能，一共六个技能都要播预警音、命中音、撒粒子。
    /// 每个技能各写一遍 SoundDef.Named + try/catch + MoteMaker 会重复六份，
    /// 而且以后调音效要改六处。全部收进这里，技能代码只写一行 PlayWarn(...)。
    ///
    /// ============ 为什么全部 try/catch ============
    /// 表现层失败绝不能影响机制。音效 Def 名字写错、贴图缺失，
    /// 顶多没声音没粒子，技能该掉血还是掉血。
    ///
    /// ============ 为什么不自制音效 ============
    /// 自制需要 .ogg 素材文件，本机没有可靠来源。原版 SoundDef 已经过
    /// 混音、音量归一、距离衰减、maxVoices 抢占配置，直接 PlayOneShot 即成品级。
    /// 复用原版还省掉了 AudioClip 加载失败的风险。
    /// </summary>
    public static class BossSkillFx
    {
        // 这些单位共用 Animal 身体节点。手绘附件按同一朝向读取身体偏移，
        // 地面预警、判定和原版阴影仍用原始格坐标。
        internal static Vector3 BodyOffset(Pawn pawn) =>
            pawn.ageTracker.CurKindLifeStage.bodyGraphicData.DrawOffsetForRot(pawn.Rotation);

        /// <summary>
        /// 在指定位置播一次音效（带距离衰减）。
        ///
        /// 用 SoundInfo.InMap 而不是 OnCamera：InMap 带 Maker 位置，
        /// 引擎会按与摄像机的距离自动衰减音量并做左右声像 —— 远处的技能声小、左边来的声偏左。
        /// OnCamera 则永远满音量，三个 Boss 同时放技能会糊成一片。
        /// </summary>
        public static void PlaySound(string defName, Map map, IntVec3 cell,
            float pitch = 1f, float volume = 1f)
        {
            if (map == null || defName.NullOrEmpty() || !cell.IsValid)
            {
                return;
            }
            try
            {
                SoundDef def = SoundDef.Named(defName);
                if (def == null || def.defName.NullOrEmpty())
                {
                    return;
                }
                SoundInfo info = SoundInfo.InMap(new TargetInfo(cell, map));
                info.pitchFactor = pitch;
                info.volumeFactor = volume;
                def.PlayOneShot(info);
            }
            catch (System.Exception)
            {
                // 音效失败不影响机制，也不刷日志（每 tick 可能触发，刷屏更糟）
            }
        }

        /// <summary>在 pawn 当前位置播一次音效。</summary>
        public static void PlaySoundAt(string defName, Pawn pawn,
            float pitch = 1f, float volume = 1f)
        {
            if (pawn == null || !pawn.Spawned)
            {
                return;
            }
            PlaySound(defName, pawn.Map, pawn.Position, pitch, volume);
        }

        /// <summary>在指定位置撒一个粒子。</summary>
        public static void SpawnMote(string defName, Map map, Vector3 pos, float scale = 1f)
        {
            if (map == null || defName.NullOrEmpty())
            {
                return;
            }
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def == null)
                {
                    return;
                }
                MoteMaker.MakeStaticMote(pos, map, def, scale);
            }
            catch (System.Exception)
            {
                // 同音效：表现失败不影响机制
            }
        }

        /// <summary>在格子中心撒一个粒子。</summary>
        public static void SpawnMoteAt(string defName, Map map, IntVec3 cell, float scale = 1f)
        {
            if (!cell.IsValid)
            {
                return;
            }
            SpawnMote(defName, map, cell.ToVector3Shifted(), scale);
        }

        /// <summary>
        /// 挂一个跟随 pawn 的粒子（光环）。
        /// 用于「林间疾驰」这种自身增益：粒子跟着鹿走，玩家一眼看出它身上有状态。
        /// </summary>
        public static void AttachMote(string defName, Pawn pawn, Vector3 offset, float scale = 1f)
        {
            if (pawn == null || !pawn.Spawned || defName.NullOrEmpty())
            {
                return;
            }
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def == null)
                {
                    return;
                }
                MoteMaker.MakeAttachedOverlay(pawn, def, offset, scale);
            }
            catch (System.Exception)
            {
            }
        }

        /// <summary>
        /// 沿一条格子路径均匀撒粒子。
        ///
        /// stride 是「每隔几格撒一个」：路径 8 格、stride 2 -> 撒 4 个。
        /// 为什么不用每格都撒：8 格 × 3 宽 = 24 个粒子同一 tick 生成，
        /// 会明显掉帧，而且视觉上糊成一片反而看不出方向。
        /// </summary>
        public static void SpawnMotesAlong(List<IntVec3> cells, Map map, string defName,
            int stride = 2, float scale = 1f)
        {
            if (cells == null || cells.Count == 0 || map == null)
            {
                return;
            }
            for (int i = 0; i < cells.Count; i += Mathf.Max(1, stride))
            {
                SpawnMoteAt(defName, map, cells[i], scale);
            }
        }

        /// <summary>
        /// 在圆周上撒一个粒子，angleDeg 是当前角度。
        ///
        /// 用于「惊鹿回望」的预警圈：每 10 tick 角度前进一段，
        /// 视觉上是一个光点绕圈跑，比静态色块更能提示「正在蓄力」。
        /// </summary>
        public static void SpawnMoteOnCircle(IntVec3 center, float radius, float angleDeg,
            Map map, string defName, float scale = 1f)
        {
            if (map == null)
            {
                return;
            }
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 pos = center.ToVector3Shifted()
                          + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radius;
            SpawnMote(defName, map, pos, scale);
        }

        /// <summary>
        /// 预警闪烁：按时间在明暗两个 alpha 之间切换。
        ///
        /// 为什么用 tick 取模而不是 Time.realtimeSinceStartup：
        /// tick 在暂停时停止，暂停时红区不会继续闪 —— 玩家暂停观察时画面是静的，更符合直觉。
        /// </summary>
        public static Color BlinkColor(Color bright, Color dim, int period)
        {
            int t = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            bool on = (t % Mathf.Max(2, period)) < (Mathf.Max(2, period) / 2);
            return on ? bright : dim;
        }
    }
}
