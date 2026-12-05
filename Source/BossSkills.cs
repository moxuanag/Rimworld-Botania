using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 两个新 Boss（精灵魔鹿 / 泰拉守望者）共用的技能枚举与数值表。
    ///
    /// ============ 设计原则（2026-12 重做） ============
    /// 每个 Boss 三个技能，**必须覆盖四类中的三类**，且每类都有明确作用：
    ///   控制 Control  —— 让玩家失去行动能力（定身 / 眩晕 / 击退 / 倒地）
    ///   伤害 Damage   —— 直接掉血
    ///   增益 Buff     —— 强化 Boss 自己
    ///   减益 Debuff   —— 削弱玩家（必须是战斗属性：命中 / 闪避 / 护甲 / 伤害 / 行动）
    ///
    /// ============ 为什么去掉「降工作速度」 ============
    /// 上一版鹿鸣挂 WorkSpeedGlobal ×0.7。这在战斗里毫无意义：
    /// 战斗中的敌人根本不干活，工作速度对交火没有任何影响。
    /// 减益必须落在**战斗属性**上，否则玩家看不出效果。
    ///
    /// ============ 减益属性的数值量级（读 Data/ 实测） ============
    /// 这些 stat 的 base 值是 0，所以用 statOffsets 时给的是**百分点**，不是百分比：
    ///   ShootingAccuracyPawn  base 0，原版 MarksmanCommandBuff 给 +4，Inspiration 给 +8
    ///   MeleeHitChance        base 0，原版 Brawler 给 +4，BerserkTrance 给 +8
    ///   MeleeDodgeChance      base 0，原版 Nimble 给 +15，BerserkTrance 给 +8
    /// 给 -0.35 只会掉 0.35 个百分点，等于没给。必须按上面这个量级写。
    /// </summary>
    public enum StagSkill
    {
        None = 0,
        /// <summary>角冲：直线冲锋，伤害 + 击退（伤害 + 控制）。</summary>
        HornCharge = 1,
        /// <summary>林间疾驰：加速 + 闪避（增益）。</summary>
        FleetFooted = 2,
        /// <summary>惊鹿回望：范围减益，砍命中与闪避（减益）。</summary>
        DreadCall = 3,
    }

    public enum WardenSkill
    {
        None = 0,
        /// <summary>大地之握：范围定身 + 伤害（控制 + 伤害）。</summary>
        EarthGrip = 1,
        /// <summary>钢之壁：护盾 + 反伤 + 减伤（增益）。</summary>
        SteelWall = 2,
        /// <summary>崩地：大范围伤害 + 击倒（伤害 + 控制）。</summary>
        GroundShatter = 3,
    }

    /// <summary>魔鹿数值表。全部带单位，改动时只动这里。</summary>
    public static class StagSkills
    {
        // ---- 角冲（伤害 + 控制）----
        /// <summary>冲锋距离（格）。</summary>
        public const float ChargeRange = 8f;
        /// <summary>
        /// 预警时长（tick，4.5 秒）。
        ///
        /// ============ 2026-12 调整：×3 ============
        /// 原值 90（1.5 秒）。玩家实测反馈「预警太短，反应不过来」。
        /// 原因：原验算只算了「看见预警 → 开始移动」的理想反应，
        ///       实战中玩家常常正在操作别处、正在看别的单位，
        ///       1.5 秒不足以完成「注意到 → 判断方向 → 侧移出走廊」。
        /// 现 270（4.5 秒），可逃性只会更好不会更差：
        ///   标准移速 3.0 = 20 tick/格，扣 20 tick 反应后 250 tick = 12.5 格，
        ///   而只需侧移出半宽 1.2 格（含余量 1.7 格），余量极大。
        /// </summary>
        public const int ChargeWarn = 270;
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

        // ---- 林间疾驰（增益）----
        /// <summary>加速倍率。</summary>
        public const float FleetSpeedFactor = 2.5f;
        /// <summary>持续时长（tick，4 秒）。</summary>
        public const int FleetDuration = 240;
        /// <summary>冷却（tick，12 秒）。</summary>
        public const int FleetCd = 720;
        /// <summary>拖尾粒子间隔（tick）。4 秒内撒 12 个，够看出残影。</summary>
        public const int FleetTrailInterval = 20;
        /// <summary>光环粒子间隔（tick）。</summary>
        public const int FleetAuraInterval = 40;

        // ---- 惊鹿回望（减益）----
        /// <summary>作用半径（格）。</summary>
        public const float DreadRadius = 12f;
        /// <summary>
        /// 预警时长（tick，12 秒）。**方案 A：让它能逃。**
        ///
        /// ============ 2026-12 调整：×3 ============
        /// 原值 240（4 秒）。玩家实测反馈「预警太短」，统一按 3 倍处理。
        /// 现 720（12 秒），玩家有充足时间跑出半径 12 格的圈。
        ///
        /// 历史沿革：
        ///   120（2 秒）：半径 12 格，玩家站交战距离 6 格，扣反应后只够跑 5 格 &lt; 6 格，逃不掉。
        ///   240（4 秒）：扣反应后 220 tick = 11 格 &gt; 6 格，能逃。
        ///   720（12 秒）：扣反应后 700 tick = 35 格，远超半径，轻松逃。
        /// 它是减益不是伤害，玩家有机会规避才有博弈；逃不掉的减益等于必然命中，体验最差。
        /// </summary>
        public const int DreadWarn = 720;
        /// <summary>冷却（tick，25 秒）。</summary>
        public const int DreadCd = 1500;
        /// <summary>减益 Hediff 持续（tick，20 秒）。</summary>
        public const int DreadHediffTicks = 1200;
        /// <summary>减益 Hediff 的 defName。</summary>
        public const string DreadHediffDef = "Botania_StagDread";
        /// <summary>圆周撒点间隔（tick）。4 秒内撒 24 个，绕圆一圈。</summary>
        public const int DreadRingInterval = 10;

        /// <summary>疾驰 Hediff 的 defName（提供移速倍率 + 闪避）。</summary>
        public const string FleetHediffDef = "Botania_StagFleet";

        /// <summary>站立交战距离：比盖亚（4.5）远，因为它是鹿，用角不贴脸。</summary>
        public const float EngageRange = 6f;
        /// <summary>索敌半径。</summary>
        public const float MaxAggroRange = 60f;

        // ================= 表现层：音效 =================
        // 全部复用原版 SoundDef（Data/Core/Defs 里实测存在，subSound=1，onCamera=false）。
        // 自制音效需要 .ogg 素材，本机没有；原版的已经过混音、音量、距离衰减、maxVoices 抢占配置，
        // 直接 PlayOneShot 就是成品级。

        /// <summary>角冲预警：鹿发怒的低吼。</summary>
        public const string ChargeWarnSound = "Pawn_Deer_Angry";
        /// <summary>角冲发动：鹿鸣。</summary>
        public const string ChargeCastSound = "Pawn_Deer_Call";
        /// <summary>角冲命中：闷响。</summary>
        public const string ChargeHitSound = "Explosion_Thump";
        /// <summary>惊鹿回望预警：精神类动物的蓄力音。</summary>
        public const string DreadWarnSound = "PsychicAnimalPulserCast";
        /// <summary>惊鹿回望生效：眩晕爆。</summary>
        public const string DreadCastSound = "Explosion_Stun";
        /// <summary>林间疾驰开始：鹿鸣（音调抬高，听感更轻）。</summary>
        public const string FleetSound = "Pawn_Deer_Call";

        // ================= 表现层：粒子 =================
        // 全部复用本模组已有的 Mote ThingDef，不新建。
        // 尺寸实测：GaiaSpark 64x64、GaiaSwing 128x128、GaiaCrack 128x128、Thorn 64x64。

        /// <summary>通用光点。用于路径标记、圆周标记、拖尾。</summary>
        public const string MoteSpark = "Botania_Mote_GaiaSpark";
        /// <summary>挥击弧光。用于角冲沿途。</summary>
        public const string MoteSwing = "Botania_Mote_GaiaSwing";
        /// <summary>地面裂纹。用于命中落点。</summary>
        public const string MoteCrack = "Botania_Mote_GaiaCrack";
        /// <summary>荆棘（青绿色，和鹿的配色一致）。用于蹄下。</summary>
        public const string MoteThorn = "Botania_Mote_Thorn";

        // ================= 表现层：预警闪烁 =================
        /// <summary>闪烁周期（tick）。24 tick = 0.4 秒一个明暗循环。</summary>
        public const int BlinkPeriod = 24;
    }

    /// <summary>守望者数值表。</summary>
    public static class WardenSkills
    {
        // ---- 大地之握（控制 + 伤害）----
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

        // ---- 钢之壁（增益）----
        /// <summary>护盾量。</summary>
        public const float WallShield = 400f;
        /// <summary>持续（tick，10 秒）。</summary>
        public const int WallDuration = 600;
        /// <summary>冷却（tick，20 秒）。</summary>
        public const int WallCd = 1200;
        /// <summary>护盾期间反伤比例。</summary>
        public const float WallReflectFactor = 0.25f;
        /// <summary>护盾期间减伤 Hediff 的 defName（IncomingDamageFactor 0.5）。</summary>
        public const string WallHediffDef = "Botania_WardenBulwark";

        // ---- 崩地（伤害 + 控制）----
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
        /// <summary>击倒（麻醉）持续（tick，2 秒）。</summary>
        public const int ShatterDownTicks = 120;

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
        /// 直线冲锋的命中格：从 origin 沿 dir 方向延伸 range 格，两侧各 halfWidth 宽。
        ///
        /// ============ 2026-12 修正：斜向不再出现台阶 ============
        /// 旧实现先把方向 NormalizeDir 到 8 方向，再逐格累加 cur += step。
        /// 后果：斜向冲锋时 step 是 (±1,0,±1)，格子呈对角线台阶，
        ///       GenDraw.DrawFieldEdges 逐格描边后，预警范围看起来「一格一格」。
        ///
        /// 新实现照抄盖亚 GaiaSkills.BeamCells（已验证斜向连续）的做法：
        ///   1. 不归一化方向，保留真实向量
        ///   2. 沿射线以 0.5 格步长采样，而不是整格跳
        ///   3. 每个采样点向两侧按法向量偏移，再 ToIntVec3 落格
        /// 这样斜向走廊的格子在视觉上是连续的，不再有台阶感。
        ///
        /// 保留旧实现的两条语义：
        ///   - 前方不可走（墙）时停在墙前
        ///   - 出界即停
        /// </summary>
        public static List<IntVec3> ChargeCells(Map map, IntVec3 origin, IntVec3 dir, float range, float halfWidth)
        {
            List<IntVec3> cells = new List<IntVec3>();
            if (map == null || !dir.IsValid)
            {
                return cells;
            }

            // 用浮点向量算真实方向，不归一化到 8 方向
            Vector3 from = origin.ToVector3().Yto0();
            Vector3 to = dir.ToVector3().Yto0();
            Vector3 v = to - from;
            if (v.magnitude <= 0.01f)
            {
                return cells;
            }
            v.Normalize();
            Vector3 perp = new Vector3(-v.z, 0f, v.x);

            HashSet<IntVec3> seen = new HashSet<IntVec3>();
            int halfW = Mathf.Max(0, Mathf.RoundToInt(halfWidth));

            // 沿射线 0.5 格采样，横向覆盖 -halfW..halfW
            for (float d = 1f; d <= range; d += 0.5f)
            {
                IntVec3 center = (from + v * d).ToIntVec3();
                if (!center.InBounds(map))
                {
                    break;
                }
                // 前方撞墙：停在墙前（保持旧语义）
                if (!center.Walkable(map))
                {
                    break;
                }
                for (int w = -halfW; w <= halfW; w++)
                {
                    Vector3 p = from + v * d + perp * w;
                    IntVec3 c = p.ToIntVec3();
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    if (seen.Add(c))
                    {
                        cells.Add(c);
                    }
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

        /// <summary>
        /// 给范围内所有敌对小人挂一个 Hediff（已存在则刷新时长）。
        ///
        /// 为什么统一走这个方法：三个 Boss 有五个技能都要挂 Hediff，
        /// 每个技能各写一遍「遍历格子 → 找 Pawn → 判敌对 → 加/刷新」会重复五份。
        /// </summary>
        public static void ApplyHediffInCells(Map map, Faction bossFaction, List<IntVec3> cells,
            HediffDef def, int durationTicks, string defNameForLog)
        {
            if (map == null || cells == null || def == null)
            {
                return;
            }
            HashSet<Pawn> seen = new HashSet<Pawn>();
            for (int i = 0; i < cells.Count; i++)
            {
                List<Thing> things = cells[i].GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    Pawn p = things[j] as Pawn;
                    if (p == null || p.Dead || p.Downed || !seen.Add(p))
                    {
                        continue;
                    }
                    if (p.Faction == null || bossFaction == null || !p.Faction.HostileTo(bossFaction))
                    {
                        continue;
                    }
                    if (p.health == null)
                    {
                        continue;
                    }
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
                    if (h == null)
                    {
                        h = HediffMaker.MakeHediff(def, p);
                        h.Severity = 1f;
                        p.health.AddHediff(h);
                    }
                    else
                    {
                        h.Severity = 1f;
                    }
                    // 两种时长控制：自定义 Rooted 组件 / Disappears 组件
                    HediffComp_Rooted rooted = h.TryGetComp<HediffComp_Rooted>();
                    if (rooted != null && durationTicks > 0)
                    {
                        rooted.SetDuration(durationTicks);
                        continue;
                    }
                    HediffComp_Disappears disappears = h.TryGetComp<HediffComp_Disappears>();
                    if (disappears != null && durationTicks > 0)
                    {
                        disappears.ticksToDisappear = durationTicks;
                    }
                }
            }
        }
    }
}
