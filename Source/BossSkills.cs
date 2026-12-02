using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 两个新 Boss（精灵魔鹿 / 泰拉守望者）共用的技能枚举与数值表。
    ///
    /// 为什么单独开一个文件而不是塞进 GaiaSkills：
    ///   GaiaSkills 里全是盖亚的数值（EarthWrath / Entangle / ManaBeam / WorldSoul），
    ///   混进来会让「哪个技能属于哪个 Boss」看不清。这里按 Boss 分组，各自独立。
    ///   几何与伤害工具仍然复用 GaiaSkills 的静态方法（ConeCells / RingCells /
    ///   DamagePawnsInCells / Knockback），不重复实现。
    /// </summary>
    public enum StagSkill
    {
        None = 0,
        /// <summary>角冲：向前直线冲锋，撞到的单位受伤并被击退。</summary>
        HornCharge = 1,
        /// <summary>林间疾驰：短时间大幅加速并免疫减速。</summary>
        FleetFooted = 2,
        /// <summary>鹿鸣：范围恐惧，降低工作速度。</summary>
        DreadCall = 3,
    }

    public enum WardenSkill
    {
        None = 0,
        /// <summary>大地之握：范围定身 + 伤害。</summary>
        EarthGrip = 1,
        /// <summary>钢之壁：自身护盾 + 反伤。</summary>
        SteelWall = 2,
        /// <summary>崩地：大范围高伤害 + 击倒。</summary>
        GroundShatter = 3,
    }

    /// <summary>魔鹿数值表。全部带单位，改动时只动这里。</summary>
    public static class StagSkills
    {
        // ---- 角冲 ----
        /// <summary>冲锋距离（格）。</summary>
        public const float ChargeRange = 8f;
        /// <summary>预警时长（tick，1.5 秒）。</summary>
        public const int ChargeWarn = 90;
        /// <summary>冷却（tick，6 秒）。</summary>
        public const int ChargeCd = 360;
        /// <summary>命中伤害。</summary>
        public const float ChargeDamage = 45f;
        /// <summary>护甲穿透。</summary>
        public const float ChargeArmorPen = 0.5f;
        /// <summary>击退格数。</summary>
        public const int ChargeKnockback = 3;
        /// <summary>命中判定宽度（格）。冲锋路径两侧各算这么宽。</summary>
        public const float ChargeHalfWidth = 1.2f;

        // ---- 林间疾驰 ----
        /// <summary>加速倍率。</summary>
        public const float FleetSpeedFactor = 2.5f;
        /// <summary>持续时长（tick，4 秒）。</summary>
        public const int FleetDuration = 240;
        /// <summary>冷却（tick，12 秒）。</summary>
        public const int FleetCd = 720;

        // ---- 鹿鸣 ----
        /// <summary>作用半径（格）。</summary>
        public const float DreadRadius = 12f;
        /// <summary>预警时长（tick，2 秒）。</summary>
        public const int DreadWarn = 120;
        /// <summary>冷却（tick，25 秒）。</summary>
        public const int DreadCd = 1500;
        /// <summary>恐惧 Hediff 持续（tick，20 秒）。</summary>
        public const int DreadHediffTicks = 1200;
        /// <summary>恐惧 Hediff 的 defName。</summary>
        public const string DreadHediffDef = "Botania_StagDread";

        /// <summary>疾驰 Hediff 的 defName（提供移速倍率）。</summary>
        public const string FleetHediffDef = "Botania_StagFleet";

        /// <summary>站立交战距离：比盖亚（4.5）远，因为它是鹿，用角不贴脸。</summary>
        public const float EngageRange = 6f;
        /// <summary>索敌半径。</summary>
        public const float MaxAggroRange = 60f;
    }

    /// <summary>守望者数值表。</summary>
    public static class WardenSkills
    {
        // ---- 大地之握 ----
        /// <summary>作用半径（格）。</summary>
        public const float GripRadius = 6f;
        /// <summary>预警时长（tick，2 秒）。</summary>
        public const int GripWarn = 120;
        /// <summary>冷却（tick，15 秒）。</summary>
        public const int GripCd = 900;
        /// <summary>伤害。</summary>
        public const float GripDamage = 30f;
        /// <summary>护甲穿透。</summary>
        public const float GripArmorPen = 0.4f;
        /// <summary>定身持续（tick，4 秒）。</summary>
        public const int GripRootTicks = 240;
        /// <summary>定身 Hediff 的 defName。</summary>
        public const string GripHediffDef = "Botania_WardenGrip";

        // ---- 钢之壁 ----
        /// <summary>护盾量。</summary>
        public const float WallShield = 400f;
        /// <summary>持续（tick，10 秒）。</summary>
        public const int WallDuration = 600;
        /// <summary>冷却（tick，20 秒）。</summary>
        public const int WallCd = 1200;
        /// <summary>护盾期间反伤比例。</summary>
        public const float WallReflectFactor = 0.25f;

        // ---- 崩地 ----
        /// <summary>作用半径（格）。</summary>
        public const float ShatterRadius = 8f;
        /// <summary>预警时长（tick，3 秒）。</summary>
        public const int ShatterWarn = 180;
        /// <summary>冷却（tick，30 秒）。</summary>
        public const int ShatterCd = 1800;
        /// <summary>伤害。</summary>
        public const float ShatterDamage = 80f;
        /// <summary>护甲穿透。</summary>
        public const float ShatterArmorPen = 0.6f;

        /// <summary>站立交战距离：比盖亚近，因为走得慢，够到就打。</summary>
        public const float EngageRange = 3.5f;
        /// <summary>索敌半径。</summary>
        public const float MaxAggroRange = 60f;
    }

    /// <summary>
    /// 技能几何工具。复用 GaiaSkills 的静态方法，这里只补两个新 Boss 需要、
    /// 而 GaiaSkills 里没有的形状。
    /// </summary>
    public static class BossSkillGeometry
    {
        /// <summary>
        /// 直线冲锋的命中格：从 origin 沿 dir 方向延伸 range 格，
        /// 两侧各 halfWidth 宽。
        /// </summary>
        public static List<IntVec3> ChargeCells(Map map, IntVec3 origin, IntVec3 dir, float range, float halfWidth)
        {
            List<IntVec3> cells = new List<IntVec3>();
            if (map == null || !dir.IsValid)
            {
                return cells;
            }
            // 归一到 8 方向，避免斜向冲锋时格子取样歪掉
            IntVec3 step = NormalizeDir(dir);
            if (!step.IsValid)
            {
                return cells;
            }
            IntVec3 cur = origin;
            int maxSteps = Mathf.RoundToInt(range);
            for (int i = 0; i < maxSteps; i++)
            {
                cur += step;
                if (!cur.InBounds(map))
                {
                    break;
                }
                // 主轴线
                if (cur.InBounds(map))
                {
                    cells.Add(cur);
                }
                // 两侧加宽（垂直于前进方向）
                IntVec3 perp = new IntVec3(-step.z, 0, step.x);
                for (int w = 1; w <= Mathf.FloorToInt(halfWidth); w++)
                {
                    IntVec3 a = cur + perp * w;
                    IntVec3 b = cur - perp * w;
                    if (a.InBounds(map))
                    {
                        cells.Add(a);
                    }
                    if (b.InBounds(map))
                    {
                        cells.Add(b);
                    }
                }
                // 前方不可走（墙）：停在墙前
                if (!cur.Walkable(map))
                {
                    break;
                }
            }
            return cells;
        }

        /// <summary>把任意方向归一到 8 方向之一。</summary>
        public static IntVec3 NormalizeDir(IntVec3 dir)
        {
            if (!dir.IsValid || (dir.x == 0 && dir.z == 0))
            {
                return IntVec3.Invalid;
            }
            int dx = dir.x == 0 ? 0 : (dir.x > 0 ? 1 : -1);
            int dz = dir.z == 0 ? 0 : (dir.z > 0 ? 1 : -1);
            return new IntVec3(dx, 0, dz);
        }

        /// <summary>
        /// 圆盘内的格子（含中心）。radius 单位是格。
        /// 与 GaiaSkills.RingCells 的区别：那个是环带（内外半径），这个是实心圆。
        /// </summary>
        public static List<IntVec3> DiscCells(Map map, IntVec3 center, float radius)
        {
            List<IntVec3> cells = new List<IntVec3>();
            if (map == null)
            {
                return cells;
            }
            int r = Mathf.CeilToInt(radius);
            float r2 = radius * radius;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (dx * dx + dz * dz > r2)
                    {
                        continue;
                    }
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (c.InBounds(map))
                    {
                        cells.Add(c);
                    }
                }
            }
            return cells;
        }
    }
}
