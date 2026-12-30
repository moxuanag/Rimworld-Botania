using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 愈伤花（医疗功能花）：用魔力替范围内倒地/受伤的小人包扎、搬运回床，
    /// 并张开一个疗愈光环（加快伤口愈合与免疫获得）。
    ///
    /// 框架：props 继承 <see cref="CompProperties_ManaDevice"/>，comp 继承 <see cref="CompManaDevice"/>。
    /// 找魔力源 / 定时结算 / 存档 / inspect 的状态提示全部交给 <see cref="ManaDeviceCore"/>。
    /// 唯一的节流是基类的 workIntervalTicks（60 tick）；包扎的 600 tick 是「工作量累积」，
    /// 不是第二层扫描节流（每个病人独立累加，满 600 才 Tended 一次）。
    ///
    /// 探针验证（_ProbeN.cs，编译后已删）：
    ///   · ImmunityGainSpeedFactor 是 Building 类 Stat，唯一读取处是 ImmunityGainSpeed 的
    ///     StatPart_BedStat（读的是床的 stat）；给 Pawn 的 Hediff 挂它没有效果。
    ///   · Pawn 真正生效的是 ImmunityGainSpeed（PawnHealth 类，ImmunityRecord.cs:37 直接读取），
    ///     InjuryHealingFactor 同为 PawnHealth 类（Pawn_HealthTracker.cs:1178 直接读取）。
    ///   故 HediffDef 用 ImmunityGainSpeed +0.1、InjuryHealingFactor +0.1（任务书数值表写的是
    ///   ImmunityGainSpeedFactor，已按探针结果改用真正生效的 Stat；见报告「不确定的问题」）。
    /// </summary>
    public class CompProperties_HealingBloom : CompProperties_ManaDevice
    {
        /// <summary>疗愈光环 / 包扎 / 搬运的作用半径（格）。</summary>
        public float radius = 5f;

        /// <summary>疗愈光环的 HediffDef。</summary>
        public string healingAuraDef = "Botania_HealingAura";

        /// <summary>单个伤口的工作量（tick）= JobDriver_TendPatient.BaseTendDuration。</summary>
        public int tendWorkTicks = 600;

        /// <summary>医生账面包扎水平，固定 1.20（10 级医疗：0.20 + 0.10×10，见 Stats_Pawns_WorkMedical.xml）。</summary>
        public float tendQuality = 1.20f;

        /// <summary>旧的单档上限字段，保留以兼容现有 Def XML；实际计算改用下面按 Tier 的三档 maxQuality。</summary>
        public float tendMaxQuality = 0.70f;

        // 三档包扎药物参数，数值全部照抄原版 Def，不在此硬编码进算法：
        // 0 级 = 无药（TendUtility.NoMedicinePotency / NoMedicineQualityMax = 0.3 / 0.7）
        // 1 级 = MedicineHerbal     (Items_Resource_Manufactured.xml: MedicalPotency 0.60, MedicalQualityMax 0.70)
        // 2 级 = MedicineIndustrial (Items_Resource_Manufactured.xml: MedicalPotency 1.00, MedicalQualityMax 1.00)
        /// <summary>0 级（无药）potency。</summary>
        public float potencyTier0 = 0.3f;
        /// <summary>0 级（无药）质量上限。</summary>
        public float maxQualityTier0 = 0.70f;
        /// <summary>1 级（草药）potency。</summary>
        public float potencyTier1 = 0.60f;
        /// <summary>1 级（草药）质量上限。</summary>
        public float maxQualityTier1 = 0.70f;
        /// <summary>2 级（工业药）potency。</summary>
        public float potencyTier2 = 1.00f;
        /// <summary>2 级（工业药）质量上限。</summary>
        public float maxQualityTier2 = 1.00f;

        /// <summary>每次包扎消耗魔力。走 ManaDeviceCore.TryPay（凑够才扣）。</summary>
        public float manaPerTend = 200f;

        /// <summary>治愈一处永久伤疤消耗魔力（2 级起）。走 ManaDeviceCore.TryPay（凑够才扣）。</summary>
        public float manaPerScar = 500f;

        /// <summary>修复一处断肢消耗魔力（3 级）。走 ManaDeviceCore.TryPay（凑够才扣）。</summary>
        public float manaPerMissingPart = 2000f;

        // 存档键（本引擎把组件字段平铺在 Thing 下，必须带独特前缀）
        public string HaulColonistsKey => saveKeyPrefix + "HaulColonists";
        public string HaulAlliesKey => saveKeyPrefix + "HaulAllies";
        public string HaulEnemiesKey => saveKeyPrefix + "HaulEnemies";
        public string AuraTargetsKey => saveKeyPrefix + "AuraTargets";
        public string WorkTicksPawnsKey => saveKeyPrefix + "WorkTicksPawns";
        public string WorkTicksValuesKey => saveKeyPrefix + "WorkTicksValues";

        public CompProperties_HealingBloom()
        {
            compClass = typeof(CompHealingBloom);
            saveKeyPrefix = "botaniaHealingBloom";
            // 60 tick 扫描一次；成功/失败同间隔，保持固定节奏。
            workIntervalTicks = 60;
            retryIntervalTicks = 60;
            manaPerWork = 200f;
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (radius <= 0f)
            {
                yield return "radius must be greater than 0.";
            }
            if (tendWorkTicks <= 0)
            {
                yield return "tendWorkTicks must be greater than 0.";
            }
            if (healingAuraDef.NullOrEmpty())
            {
                yield return "healingAuraDef must not be empty.";
            }
        }
    }

    public class CompHealingBloom : CompManaDevice, IDynamicRingRadius
    {
        // 派系优先级：殖民者 > 友军 > 敌军
        private const int TierColonist = 0;
        private const int TierAlly = 1;
        private const int TierEnemy = 2;

        private bool haulColonists = true;
        private bool haulAllies = true;
        private bool haulEnemies = true;

        /// <summary>当前获得疗愈光环的小人（存档，用于断魔时精确移除）。</summary>
        private readonly List<Pawn> auraTargets = new List<Pawn>();

        /// <summary>每个病人独立累积的包扎工作量（tick）。</summary>
        private readonly Dictionary<Pawn, int> workTicks = new Dictionary<Pawn, int>();

        /// <summary>包扎过程中每人身上最多 3 个绿色光点。</summary>
        private readonly Dictionary<Pawn, List<Mote>> woundMotes = new Dictionary<Pawn, List<Mote>>();

        private class HaulAnim
        {
            public Pawn pawn;
            public Mote mote;
            public Vector3 from;
            public Vector3 to;
            public int startTick;
            public int duration = 30;
            public IntVec3 startCell;
            public IntVec3 destCell;
            public Building_Bed bed;
            public PawnFlyer flyer;
        }

        /// <summary>正在播「花托飞向伤员」动画、随后触发 PawnFlyer 的条目。</summary>
        private readonly List<HaulAnim> haulAnims = new List<HaulAnim>();

        private ResearchProjectDef advResearch;
        private ResearchProjectDef ultResearch;
        private bool advResolved;
        private bool ultResolved;

        public CompProperties_HealingBloom Props => (CompProperties_HealingBloom)props;

        /// <summary>给 CompRadiusRing 用：半径固定 5 格。</summary>
        public float CurrentRingRadius => Props.radius;

        private ResearchProjectDef AdvResearch
        {
            get
            {
                if (!advResolved)
                {
                    advResearch = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Botania_FuncAdvanced");
                    advResolved = true;
                }
                return advResearch;
            }
        }

        private ResearchProjectDef UltResearch
        {
            get
            {
                if (!ultResolved)
                {
                    ultResearch = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Botania_FuncUltimate");
                    ultResolved = true;
                }
                return ultResearch;
            }
        }

        /// <summary>研究档位：0 基础 / 1 进阶 / 2 终极。</summary>
        private int Tier
        {
            get
            {
                ResearchProjectDef ult = UltResearch;
                if (ult != null && ult.IsFinished)
                {
                    return 2;
                }
                ResearchProjectDef adv = AdvResearch;
                if (adv != null && adv.IsFinished)
                {
                    return 1;
                }
                return 0;
            }
        }

        /// <summary>当前研究档位对应的药效 potency（无药 / 草药 / 工业药，值来自 Props，非硬编码）。</summary>
        private float TendPotency => Tier == 2 ? Props.potencyTier2 : (Tier == 1 ? Props.potencyTier1 : Props.potencyTier0);

        /// <summary>当前研究档位对应的质量上限 maxQuality（值来自 Props，非硬编码）。</summary>
        private float TendMaxQuality => Tier == 2 ? Props.maxQualityTier2 : (Tier == 1 ? Props.maxQualityTier1 : Props.maxQualityTier0);

        /// <summary>实际包扎质量 = Clamp(医生水平 × 药效, 0, 上限)。医生水平固定 Props.tendQuality = 1.20。</summary>
        private float TendQuality => Mathf.Clamp(Props.tendQuality * TendPotency, 0f, TendMaxQuality);

        /// <summary>同时照顾人数（1 / 3 / 5）。</summary>
        private int MaxPawns => Tier == 2 ? 5 : (Tier == 1 ? 3 : 1);

        /// <summary>每人每轮包扎伤口数（1 / 2 / 3）。</summary>
        private int WoundsPerPawn => Tier == 2 ? 3 : (Tier == 1 ? 2 : 1);

        // ---------- 框架钩子：整套周期自己控制付款（并发多人各付各的 200），只复用基类的调度/取魔/存档 ----------

        /// <summary>
        /// 覆写整套周期：基类是「一次结算扣一次固定额」，这里是「每个病人满 600 tick 各扣一次 200」，
        /// 因此自己控制付款，只复用 ManaDeviceCore 的调度、找源与存档。
        /// </summary>
        protected override bool SettleOnce()
        {
            bool anyPaid = false;

            // 0) 刷新「是否有魔力」的显示状态。
            //
            // 【为什么必须在这里单独刷一次】
            // HasMana 的唯一更新点是 Core.TryPay / TryPayUpTo，而它们只在**真的要付钱**
            // 时才被调用。愈伤花的问题是：范围内没人受伤时，下面的 DoTend 一次都不会跑，
            // TryPay 也就一次都不会调用 → HasMana 永远停在上一次的值（可能是 false）。
            // 而它又是存档字段（botaniaHealingBloomHasMana），读档后同样不会自己变。
            // 结果就是：花明明在网络里、池子里也有魔力，面板却一直写「没有魔力」。
            //
            // 判定口径见 ManaDeviceCore.RefreshManaState：
            // 网络可达 且 池中余额 > 0 才算「有魔力」。
            Core.RefreshManaState();

            // 1) 包扎：收集目标 → 每人独立累积工作量 → 满 600 扣 200 并 Tended
            List<Pawn> patients = CollectPatients();
            for (int i = 0; i < patients.Count; i++)
            {
                Pawn p = patients[i];
                int ticks;
                if (!workTicks.TryGetValue(p, out ticks))
                {
                    ticks = 0;
                }
                ticks += DeviceProps.workIntervalTicks;
                if (ticks >= Props.tendWorkTicks)
                {
                    if (DoTend(p))
                    {
                        ticks = 0;
                        anyPaid = true;
                    }
                    else
                    {
                        // 魔力不足：工作量封顶，来魔后下一 tick 立刻包扎（不无限累积）
                        ticks = Props.tendWorkTicks;
                    }
                }
                workTicks[p] = ticks;

                // 包扎过程中持续发绿色光点（每人最多 3 个）
                EmitWoundMotes(p);
            }
            CleanupWorkTicks(patients);

            // 2) 疗愈光环：有魔力网络时覆盖范围内所有小人
            UpdateAura();

            // 3) 搬运：按派系和失血排序，优先送床，无床时只接回范围外的伤员。
            TryHaul();

            Core.ScheduleNext(anyPaid);
            return anyPaid;
        }

        // 基类要求实现的两个抽象钩子：整套周期已被 SettleOnce 覆写，这里只做保守默认。
        protected override bool WantsWork()
        {
            return false;
        }

        protected override void DoWork(int ticks)
        {
        }

        public override void CompTick()
        {
            base.CompTick(); // 基类负责 60 tick 节流 → SettleOnce

            // 「断魔立即移除」：每 tick 检查，魔力网络消失就清光环（只在有目标时查询，开销可忽略）
            if (auraTargets.Count > 0 && Core.FindSource(1f) == null)
            {
                ClearAura();
            }

            UpdateHaulAnims();
        }

        // ---------- 包扎 ----------

        /// <summary>范围内需要包扎的小人，按派系 + 失血降序，取前 MaxPawns 个。</summary>
        private List<Pawn> CollectPatients()
        {
            List<Pawn> result = new List<Pawn>();
            Map map = parent.Map;
            if (map == null)
            {
                return result;
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, map, Props.radius, true))
            {
                Pawn pawn = thing as Pawn;
                if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map != map)
                {
                    continue;
                }
                bool included = AllowedByFaction(pawn) && NeedAnyHelp(pawn);
                BotaniaDebug.Log($"[Botania] 愈伤花收集: {pawn.LabelShort} Downed={pawn.Downed} Tend={pawn.health.HasHediffsNeedingTend()} Scar={HasScar(pawn)} Missing={HasMissingPart(pawn)} Tier={Tier} → {(included ? "纳入" : "跳过")}");
                if (!included)
                {
                    continue;
                }
                result.Add(pawn);
            }
            SortByPriority(result);
            if (result.Count > MaxPawns)
            {
                result.RemoveRange(MaxPawns, result.Count - MaxPawns);
            }
            return result;
        }

        /// <summary>这个人有没有需要花处理的问题：可包扎伤口 / 伤疤（2 级起）/ 断肢（3 级起）。</summary>
        private bool NeedAnyHelp(Pawn pawn)
        {
            if (pawn.health.HasHediffsNeedingTend())
            {
                return true;
            }
            if (Tier >= 1 && HasScar(pawn))
            {
                return true;
            }
            if (Tier == 2 && HasMissingPart(pawn))
            {
                return true;
            }
            return false;
        }

        private static bool HasScar(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].IsPermanent())
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasMissingPart(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MissingPart)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 每轮（每人满 tendWorkTicks 后）按「先重后轻」执行三项，每项每轮只处理 1 个且各自独立付费：
        /// ① 断肢（仅 Tier==2，manaPerMissingPart → RestorePart）
        /// ② 永久伤疤（仅 Tier>=1，manaPerScar → HealthUtility.Cure）
        /// ③ 常规包扎（manaPerTend → 前 WoundsPerPawn 个伤口 Tended）。
        /// 付不起某项就跳过该项继续下一项，不整体放弃。返回本轮是否有任意一项付成，
        /// 基类 SettleOnce 依赖它决定工作量是否清零（付成才清 0，否则封顶等下魔）。
        /// </summary>
        private bool DoTend(Pawn patient)
        {
            bool anyPaid = false;
            // 提升到方法开头声明，供结尾诊断日志引用；原有逻辑不变
            Hediff_MissingPart missing = null;
            Hediff scar = null;
            List<Hediff> tendable = new List<Hediff>();

            // ① 修断肢（仅 3 级）：按 BodyDef.AllParts 定义顺序取第一个断肢
            if (Tier == 2)
            {
                int bestIdx = int.MaxValue;
                List<Hediff> hediffs = patient.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff h = hediffs[i];
                    if (h is Hediff_MissingPart mp && mp.Part != null)
                    {
                        int idx = patient.RaceProps.body.AllParts.IndexOf(mp.Part);
                        if (idx >= 0 && idx < bestIdx)
                        {
                            bestIdx = idx;
                            missing = mp;
                        }
                    }
                }
                if (missing != null && Core.TryPay(Props.manaPerMissingPart))
                {
                    patient.health.RestorePart(missing.Part);
                    MakeScarMote(patient.Map, patient.Position.ToVector3Shifted() + Vector3.up * 0.5f);
                    anyPaid = true;
                }
            }

            // ② 治永久伤疤（仅 2 级起）：取第一个 IsPermanent 的 Hediff
            if (Tier >= 1)
            {
                List<Hediff> hediffs = patient.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i].IsPermanent())
                    {
                        scar = hediffs[i];
                        break;
                    }
                }
                if (scar != null && Core.TryPay(Props.manaPerScar))
                {
                    HealthUtility.Cure(scar);
                    MakeScarMote(patient.Map, patient.Position.ToVector3Shifted() + Vector3.up * 0.5f);
                    anyPaid = true;
                }
            }

            // ③ 常规包扎：TendableNow + SortByTendPriority，取前 WoundsPerPawn 个
            List<Hediff> allHediffs = patient.health.hediffSet.hediffs;
            for (int i = 0; i < allHediffs.Count; i++)
            {
                if (allHediffs[i].TendableNow())
                {
                    tendable.Add(allHediffs[i]);
                }
            }
            if (tendable.Count > 0)
            {
                TendUtility.SortByTendPriority(tendable);
                if (Core.TryPay(Props.manaPerTend))
                {
                    float quality = TendQuality;
                    float maxQuality = TendMaxQuality;
                    int n = Mathf.Min(WoundsPerPawn, tendable.Count);
                    for (int i = 0; i < n; i++)
                    {
                        tendable[i].Tended(quality, maxQuality, i);
                    }
                    anyPaid = true;
                }
            }

            BotaniaDebug.Log($"[Botania] 愈伤花结算: {patient.LabelShort} Tier={Tier} 断肢={(missing != null ? 1 : 0)} 伤疤={(scar != null ? 1 : 0)} 伤口={tendable.Count} 付成={anyPaid}");
            return anyPaid;
        }

        private void CleanupWorkTicks(List<Pawn> patients)
        {
            List<Pawn> stale = null;
            foreach (KeyValuePair<Pawn, int> pair in workTicks)
            {
                if (!patients.Contains(pair.Key))
                {
                    if (stale == null)
                    {
                        stale = new List<Pawn>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    workTicks.Remove(stale[i]);
                    ClearWoundMotes(stale[i]);
                }
            }
        }

        // ---------- 疗愈光环 ----------

        private void UpdateAura()
        {
            Map map = parent.Map;
            if (map == null)
            {
                return;
            }
            HediffDef auraDef = DefDatabase<HediffDef>.GetNamedSilentFail(Props.healingAuraDef);
            if (auraDef == null)
            {
                return;
            }
            if (Core.FindSource(1f) == null)
            {
                return; // 断魔：CompTick 会立即清；这里不加新的
            }
            BotaniaDebug.Log($"[Botania] 光环检查: auraDef={(auraDef != null ? "OK" : "NULL")} 有魔力源={(Core.FindSource(1f) != null)}");

            List<Pawn> inRange = new List<Pawn>();
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, map, Props.radius, true))
            {
                Pawn pawn = thing as Pawn;
                if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map != map)
                {
                    continue;
                }
                inRange.Add(pawn);
            }
            BotaniaDebug.Log($"[Botania] 光环范围: {inRange.Count} 人 → {string.Join(", ", inRange.ConvertAll(p => p.LabelShort).ToArray())}");

            for (int i = 0; i < inRange.Count; i++)
            {
                Pawn pawn = inRange[i];
                if (!auraTargets.Contains(pawn))
                {
                    Hediff added = pawn.health.GetOrAddHediff(auraDef);
                    BotaniaDebug.Log($"[Botania] 光环添加: {pawn.LabelShort} GetOrAddHediff={(added != null ? "成功" : "失败")} 已有Hediff={pawn.health.hediffSet.GetFirstHediffOfDef(auraDef) != null}");
                    if (added != null)
                    {
                        auraTargets.Add(pawn);
                    }
                }
            }
            for (int i = auraTargets.Count - 1; i >= 0; i--)
            {
                Pawn pawn = auraTargets[i];
                bool dead = pawn == null || pawn.Dead;
                bool outOfRange = !dead && !inRange.Contains(pawn);
                if (dead || outOfRange)
                {
                    BotaniaDebug.Log($"[Botania] 光环移除: {(pawn != null ? pawn.LabelShort : "null")} 原因={(dead ? "死亡/空" : "离开范围")}");
                    if (pawn != null)
                    {
                        RemoveAuraFrom(pawn, auraDef);
                    }
                    auraTargets.RemoveAt(i);
                }
            }
            BotaniaDebug.Log($"[Botania] 光环结果: 持有={auraTargets.Count} 人 → {string.Join(", ", auraTargets.ConvertAll(p => p != null ? p.LabelShort : "null").ToArray())}");
        }

        private void ClearAura()
        {
            HediffDef auraDef = DefDatabase<HediffDef>.GetNamedSilentFail(Props.healingAuraDef);
            for (int i = 0; i < auraTargets.Count; i++)
            {
                Pawn pawn = auraTargets[i];
                if (pawn != null && auraDef != null)
                {
                    RemoveAuraFrom(pawn, auraDef);
                }
            }
            auraTargets.Clear();
        }

        private static void RemoveAuraFrom(Pawn pawn, HediffDef def)
        {
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (h != null)
            {
                pawn.health.RemoveHediff(h);
            }
        }

        // ---------- 搬运 ----------

        /// <summary>居住区内倒地、派系开关允许的小人；按派系 + 失血降序，每轮最多搬 MaxPawns（上限 3）。</summary>
        private void TryHaul()
        {
            Map map = parent.Map;
            if (map == null)
            {
                return;
            }
            List<Pawn> downed = new List<Pawn>();
            foreach (Pawn pawn in map.mapPawns.SpawnedDownedPawns)
            {
                if (CanHaul(pawn) && !HaulPending(pawn, IntVec3.Invalid))
                {
                    downed.Add(pawn);
                }
            }
            if (downed.Count == 0)
            {
                return;
            }
            SortByPriority(downed);
            int remaining = Mathf.Min(MaxPawns, 3);
            for (int i = 0; i < downed.Count && remaining > 0; i++)
            {
                // 没床且已进圈的伤员不占搬运名额。
                if (TryStartHaul(downed[i]))
                {
                    remaining--;
                }
            }
        }

        // 出发和花托抵达时都要复核。尊重玩家开关、已经入床和被医生或救援者预订的伤员。
        private bool CanHaul(Pawn pawn)
        {
            Map map = parent.Map;
            return map != null && pawn != null && pawn.Spawned && pawn.Map == map
                && !pawn.Dead && pawn.Downed && !pawn.InBed()
                && map.areaManager.Home[pawn.Position] && AllowedByFaction(pawn)
                && !map.reservationManager.IsReserved(pawn)
                && (!LifeStageUtility.AlwaysDowned(pawn) || NeedsMedicalHelp(pawn));
        }

        /// <summary>
        /// 「天生倒地」的小人（婴儿 / 幼崽）是否真的需要医疗。
        ///
        /// 为什么只对 AlwaysDowned 的人调这个：普通小人 !Downed 就说明它确实倒下了，
        /// 按用户需求（「只要是倒地的都搬」）一律搬；而婴儿恒为 Downed，这个信号没有意义，
        /// 必须换成「有没有伤 / 有没有病」来判断。
        ///
        /// 判据对齐原版 WorkGiver_RescueDowned.HasJobOnThing 对婴儿的处理：
        ///   CanSuckle 的婴儿 —— 要求 HealthAIUtility.ShouldSeekMedicalRest(pawn2)
        ///   非 CanSuckle 的  —— 走普通 FindBed 流程（这里不需要，我们只判断要不要搬）
        /// ShouldSeekMedicalRest 覆盖：急需包扎 / 有需要处理的伤 / 已在愈合的伤 / 有可免疫未免疫的病。
        /// </summary>
        private static bool NeedsMedicalHelp(Pawn pawn)
        {
            if (pawn?.health == null)
            {
                return false;
            }
            // 有伤口待包扎、有疤、有断肢——这三种花能治，值得搬
            if (pawn.health.HasHediffsNeedingTend() || HasScar(pawn) || HasMissingPart(pawn))
            {
                return true;
            }
            // 兜底走原版判据：在愈合的伤、可免疫未免疫的病、临产等
            return HealthAIUtility.ShouldSeekMedicalRest(pawn);
        }

        // 治疗范围只看位置。HasMana 是上一笔付款的结果，缺魔、治疗扣空或读档都不该触发搬运。
        private bool InAnyHealingRange(IntVec3 cell)
        {
            if (cell.InHorDistOf(parent.Position, Props.radius))
            {
                return true;
            }
            foreach (Thing flower in parent.Map.listerThings.ThingsOfDef(parent.def))
            {
                CompHealingBloom other = flower.TryGetComp<CompHealingBloom>();
                if (other != null && cell.InHorDistOf(flower.Position, other.Props.radius))
                {
                    return true;
                }
            }
            return false;
        }

        // 花托动画和飞行期间不会产生原版搬运工作，其他花也要避开同一名伤员或同一落点。
        private bool HaulPending(Pawn pawn, IntVec3 cell)
        {
            foreach (Thing flower in parent.Map.listerThings.ThingsOfDef(parent.def))
            {
                CompHealingBloom other = flower.TryGetComp<CompHealingBloom>();
                if (other == null) continue;
                foreach (HaulAnim pending in other.haulAnims)
                {
                    if (pending.pawn == pawn || pending.destCell == cell) return true;
                }
            }
            return false;
        }

        private static IntVec3 FreeBedSlot(Pawn pawn, Building_Bed bed)
        {
            if (bed == null || !bed.Spawned || bed.Map != pawn.Map || !bed.AnyUnoccupiedSleepingSlot)
                return IntVec3.Invalid;
            IntVec3 slot = RestUtility.GetBedSleepingSlotPosFor(pawn, bed);
            return bed.GetCurOccupantAt(slot) == null ? slot : IntVec3.Invalid;
        }

        private IntVec3 HaulDestination(Pawn pawn, ref Building_Bed bed)
        {
            IntVec3 slot = FreeBedSlot(pawn, bed);
            if (slot.IsValid && !HaulPending(null, slot)) return slot;

            bed = null;
            if (InAnyHealingRange(pawn.Position)) return IntVec3.Invalid;
            Map map = parent.Map;
            IntVec3 ground = CellFinder.StandableCellNear(parent.Position, map, Props.radius,
                c => JumpUtility.ValidJumpTarget(pawn, map, c) && c.GetFirstPawn(map) == null && !HaulPending(null, c));
            return ground.IsValid && ground.InBounds(map) && ground != pawn.Position
                && ground.InHorDistOf(parent.Position, Props.radius) ? ground : IntVec3.Invalid;
        }

        private bool TryStartHaul(Pawn pawn)
        {
            Map map = parent.Map;
            // 原版 FindBedFor 会按病人身份、床主、预约和可达性筛床。双人床要对准实际睡位。
            Building_Bed bed = map.listerThings.ThingsInGroup(ThingRequestGroup.Bed).Count == 0
                ? null : RestUtility.FindBedFor(pawn, pawn, false, false, pawn.GuestStatus);
            IntVec3 dest = HaulDestination(pawn, ref bed);
            if (!dest.IsValid || !JumpUtility.ValidJumpTarget(pawn, map, dest)) return false;
            if (dest == pawn.Position)
            {
                if (bed == null) return false;
                // 例如在飞行中存读档后，伤员已落到可用睡位。直接入床，不能原地起飞。
                RestUtility.TuckIntoBed(bed, pawn, pawn, false);
                return true;
            }

            BotaniaDebug.Log($"[Botania] 愈伤花搬运: {pawn.LabelShort} {pawn.Position} → {dest} 入床={bed != null}");
            Vector3 from = parent.Position.ToVector3Shifted() + Vector3.up * 0.5f;
            Vector3 to = pawn.Position.ToVector3Shifted() + Vector3.up * 0.5f;
            haulAnims.Add(new HaulAnim
            {
                pawn = pawn,
                mote = MakeGreenMote(map, from),
                from = from,
                to = to,
                startTick = Find.TickManager.TicksGame,
                startCell = pawn.Position,
                bed = bed,
                destCell = dest
            });
            return true;
        }

        /// <summary>动画①（花托飞向伤员）逐 tick 插值；走完触发动画② PawnFlyer 飞回落点。</summary>
        private void UpdateHaulAnims()
        {
            if (haulAnims.Count == 0)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            for (int i = haulAnims.Count - 1; i >= 0; i--)
            {
                HaulAnim a = haulAnims[i];
                if (a.flyer != null)
                {
                    if (a.flyer.Spawned) continue;
                    haulAnims.RemoveAt(i);
                    // PawnFlyer 只把人放回地图，原版入床动作还要单独执行。
                    if (a.bed != null && a.pawn.Spawned && a.pawn.Map == parent.Map && !a.pawn.Dead
                        && a.pawn.Downed && !a.pawn.InBed() && a.pawn.Position == a.destCell
                        && !parent.Map.reservationManager.IsReserved(a.pawn) && BedStillAvailable(a))
                    {
                        RestUtility.TuckIntoBed(a.bed, a.pawn, a.pawn, false);
                    }
                    continue;
                }
                float t = (now - a.startTick) / (float)a.duration;
                if (a.mote != null && !a.mote.Destroyed && t < 1f)
                {
                    a.mote.exactPosition = Vector3.Lerp(a.from, a.to, t);
                    continue;
                }
                if (a.mote != null && !a.mote.Destroyed) a.mote.Destroy();
                if (!TryLaunch(a)) haulAnims.RemoveAt(i);
            }
        }

        private static bool BedStillAvailable(HaulAnim a)
        {
            return a.bed.Spawned && a.bed.Map == a.pawn.Map
                && RestUtility.IsValidBedFor(a.bed, a.pawn, a.pawn, false, guestStatus: a.pawn.GuestStatus)
                && FreeBedSlot(a.pawn, a.bed) == a.destCell;
        }

        private bool TryLaunch(HaulAnim a)
        {
            Map map = parent.Map;
            if (!CanHaul(a.pawn) || a.pawn.Position != a.startCell || !JumpUtility.ValidJumpTarget(a.pawn, map, a.destCell))
                return false;
            if (a.bed != null)
            {
                if (!BedStillAvailable(a)) return false;
            }
            else if (InAnyHealingRange(a.pawn.Position) || !a.destCell.Standable(map) || a.destCell.GetFirstPawn(map) != null)
            {
                return false;
            }
            a.flyer = PawnFlyer.MakeFlyer(ThingDefOf.PawnFlyer, a.pawn, a.destCell, null, null);
            if (a.flyer == null) return false;
            GenSpawn.Spawn(a.flyer, a.destCell, map);
            return true;
        }

        // ---------- 派系 / 排序 ----------

        private bool AllowedByFaction(Pawn pawn)
        {
            int tier = FactionTier(pawn);
            if (tier == TierColonist)
            {
                return haulColonists;
            }
            if (tier == TierAlly)
            {
                return haulAllies;
            }
            return haulEnemies;
        }

        private static int FactionTier(Pawn pawn)
        {
            if (pawn.Faction == Faction.OfPlayer)
            {
                return TierColonist;
            }
            if (pawn.Faction == null)
            {
                return TierAlly;
            }
            FactionRelationKind rel = pawn.Faction.RelationKindWith(Faction.OfPlayer);
            return rel == FactionRelationKind.Hostile ? TierEnemy : TierAlly;
        }

        private static void SortByPriority(List<Pawn> list)
        {
            list.Sort(delegate (Pawn a, Pawn b)
            {
                int ta = FactionTier(a);
                int tb = FactionTier(b);
                if (ta != tb)
                {
                    return ta.CompareTo(tb);
                }
                return b.health.hediffSet.BleedRateTotal.CompareTo(a.health.hediffSet.BleedRateTotal);
            });
        }

        // ---------- 粒子 ----------

        private static FieldInfo moteColorField;
        private static bool moteColorResolved;
        private static readonly Color HealGreen = new Color(0.35f, 1f, 0.5f);

        private void EmitWoundMotes(Pawn pawn)
        {
            List<Mote> list;
            if (!woundMotes.TryGetValue(pawn, out list))
            {
                list = new List<Mote>();
                woundMotes[pawn] = list;
            }
            list.RemoveAll(m => m == null || m.Destroyed);
            while (list.Count < 3)
            {
                Vector3 pos = pawn.Position.ToVector3Shifted()
                    + new Vector3(Rand.Range(-0.4f, 0.4f), 0f, Rand.Range(-0.4f, 0.4f));
                Mote mote = MakeGreenMote(pawn.Map, pos);
                if (mote == null)
                {
                    break;
                }
                list.Add(mote);
            }
        }

        private void ClearWoundMotes(Pawn pawn)
        {
            List<Mote> list;
            if (!woundMotes.TryGetValue(pawn, out list))
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && !list[i].Destroyed)
                {
                    list[i].Destroy();
                }
            }
            woundMotes.Remove(pawn);
        }

        private static Mote MakeGreenMote(Map map, Vector3 pos)
        {
            if (map == null)
            {
                return null;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("Botania_Mote_MatterMote");
            if (def == null)
            {
                def = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_SparkThrownFastBlue");
            }
            if (def == null)
            {
                return null;
            }
            Thing thing = ThingMaker.MakeThing(def);
            Mote mote = thing as Mote;
            if (mote == null)
            {
                return null;
            }
            mote.exactPosition = pos;
            mote.Scale = 0.9f;
            mote.yOffset = 0.35f;
            if (!moteColorResolved)
            {
                moteColorResolved = true;
                Type t = typeof(Mote);
                moteColorField = t.GetField("instanceColor", BindingFlags.Public | BindingFlags.Instance)
                    ?? t.GetField("color", BindingFlags.Public | BindingFlags.Instance);
            }
            if (moteColorField != null)
            {
                moteColorField.SetValue(mote, HealGreen);
            }
            IntVec3 cell = new IntVec3(Mathf.RoundToInt(pos.x), 0, Mathf.RoundToInt(pos.z));
            GenSpawn.Spawn(mote, cell, map, WipeMode.Vanish);
            return mote;
        }

        private static readonly Color HealRed = new Color(220f / 255f, 60f / 255f, 50f / 255f);

        /// <summary>治伤疤 / 修断肢成功时的红色光点：优先用专用 MoteDef，找不到回退到魔力微光。</summary>
        private static Mote MakeScarMote(Map map, Vector3 pos)
        {
            if (map == null)
            {
                return null;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("Botania_Mote_HealingScarMote");
            if (def == null)
            {
                def = DefDatabase<ThingDef>.GetNamedSilentFail("Botania_Mote_MatterMote");
            }
            if (def == null)
            {
                return null;
            }
            Thing thing = ThingMaker.MakeThing(def);
            Mote mote = thing as Mote;
            if (mote == null)
            {
                return null;
            }
            mote.exactPosition = pos;
            mote.Scale = 0.9f;
            mote.yOffset = 0.35f;
            if (!moteColorResolved)
            {
                moteColorResolved = true;
                Type t = typeof(Mote);
                moteColorField = t.GetField("instanceColor", BindingFlags.Public | BindingFlags.Instance)
                    ?? t.GetField("color", BindingFlags.Public | BindingFlags.Instance);
            }
            if (moteColorField != null)
            {
                moteColorField.SetValue(mote, HealRed);
            }
            IntVec3 cell = new IntVec3(Mathf.RoundToInt(pos.x), 0, Mathf.RoundToInt(pos.z));
            GenSpawn.Spawn(mote, cell, map, WipeMode.Vanish);
            return mote;
        }

        // ---------- Gizmo / inspect ----------

        /// <summary>
        /// 三个搬运开关的图标。用原版现成的阵营图标：
        ///   ForColonists  → 殖民者（原版用于「给殖民者」类命令）
        ///   ForSlaves     → 友军（非殖民者的友好人类，原版「给奴隶」图标是通用的人形轮廓）
        ///   ForPrisoners  → 敌人（原版「给囚犯」图标，同样是通用人形轮廓）
        /// 这三个都是原版 UI/Commands 下的贴图，不需要我们自己做图。
        /// 用 ContentFinder 带 false 参数 + BaseContent.BadTex 兜底：
        /// 万一某个 DLC 没装导致贴图缺失，按钮会显示红叉而不是抛异常让整个 gizmo 排断掉。
        /// </summary>
        private static Texture2D IconFor(string texPath)
        {
            return ContentFinder<Texture2D>.Get(texPath, false) ?? BaseContent.BadTex;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            yield return new Command_Toggle
            {
                defaultLabel = "Botania.HealingBloom.HaulColonists".Translate(),
                defaultDesc = "Botania.HealingBloom.HaulColonistsDesc".Translate(),
                icon = IconFor("UI/Commands/ForColonists"),
                isActive = () => haulColonists,
                toggleAction = () => haulColonists = !haulColonists
            };
            yield return new Command_Toggle
            {
                defaultLabel = "Botania.HealingBloom.HaulAllies".Translate(),
                defaultDesc = "Botania.HealingBloom.HaulAlliesDesc".Translate(),
                icon = IconFor("UI/Commands/ForSlaves"),
                isActive = () => haulAllies,
                toggleAction = () => haulAllies = !haulAllies
            };
            yield return new Command_Toggle
            {
                defaultLabel = "Botania.HealingBloom.HaulEnemies".Translate(),
                defaultDesc = "Botania.HealingBloom.HaulEnemiesDesc".Translate(),
                icon = IconFor("UI/Commands/ForPrisoners"),
                isActive = () => haulEnemies,
                toggleAction = () => haulEnemies = !haulEnemies
            };
        }

        public override string CompInspectStringExtra()
        {
            string baseStr = base.CompInspectStringExtra();
            string mine = "Botania.HealingBloom.Inspect".Translate(
                Tier + 1,
                workTicks.Count,
                auraTargets.Count);
            // 当前等级的包扎质量（0.36 / 0.70 / 1.00）。用原版 TendQuality 键，避免改 Keyed（本任务写域外）。
            string qualityLine = "TendQuality".Translate() + ": " + TendQuality.ToString("F2");
            mine = mine + "\n" + qualityLine;

            // 实际可用的魔力数值。
            //
            // 为什么要单独显示这一行：基类那行只有「正在工作 / 没有魔力」两个状态，
            // 玩家没法区分「真的没网」「有网但池子空了」「够不够付这一次」。
            // 显示池子余额能一眼看出问题出在哪。
            // 用 FindSource(0f) 而不是 FindSource(needAtLeast)：后者会按「够不够付某一笔」
            // 返回 null，把「有魔力但不够付这一次」误显示成「没魔力」。
            IManaSource source = Core.FindSource(0f);
            if (source == null)
            {
                mine = mine + "\n" + "Botania.HealingBloom.NoNetwork".Translate();
            }
            else
            {
                mine = mine + "\n" + "Botania.ManaStored".Translate(
                    source.ManaAmount.ToString("F0"),
                    source.FreeSpace.ToString("F0"));
            }

            return baseStr.NullOrEmpty() ? mine : baseStr + "\n" + mine;
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            ClearAura();
            for (int i = 0; i < haulAnims.Count; i++)
            {
                if (haulAnims[i].mote != null && !haulAnims[i].mote.Destroyed)
                {
                    haulAnims[i].mote.Destroy();
                }
            }
            haulAnims.Clear();
            List<Pawn> keys = new List<Pawn>(woundMotes.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                ClearWoundMotes(keys[i]);
            }
            workTicks.Clear();
            base.PostDeSpawn(map, mode);
        }

        // ---------- 存档（所有自建键带 botaniaHealingBloom 前缀；基类键由 saveKeyPrefix 生成） ----------

        public override void PostExposeData()
        {
            base.PostExposeData();

            Scribe_Values.Look(ref haulColonists, Props.HaulColonistsKey, true);
            Scribe_Values.Look(ref haulAllies, Props.HaulAlliesKey, true);
            Scribe_Values.Look(ref haulEnemies, Props.HaulEnemiesKey, true);

            List<Pawn> auraSaved = auraTargets;
            Scribe_Collections.Look(ref auraSaved, Props.AuraTargetsKey, LookMode.Reference);

            List<Pawn> wtPawns = new List<Pawn>(workTicks.Keys);
            List<int> wtValues = new List<int>(workTicks.Values);
            Scribe_Collections.Look(ref wtPawns, Props.WorkTicksPawnsKey, LookMode.Reference);
            Scribe_Collections.Look(ref wtValues, Props.WorkTicksValuesKey, LookMode.Value);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                auraTargets.Clear();
                if (auraSaved != null)
                {
                    for (int i = 0; i < auraSaved.Count; i++)
                    {
                        if (auraSaved[i] != null)
                        {
                            auraTargets.Add(auraSaved[i]);
                        }
                    }
                }
                workTicks.Clear();
                if (wtPawns != null && wtValues != null)
                {
                    int n = Mathf.Min(wtPawns.Count, wtValues.Count);
                    for (int i = 0; i < n; i++)
                    {
                        if (wtPawns[i] != null)
                        {
                            workTicks[wtPawns[i]] = wtValues[i];
                        }
                    }
                }
            }
        }
    }
}
