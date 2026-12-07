using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 「佩戴期间周期性治伤」类装备的配置（盖亚护符用）。
    ///
    /// 与 <see cref="CompProperties_EquipHediffBase"/> 同一套约定：
    /// - XML 字段名必须与这里的字段名逐字一致；
    /// - 存档键必须带 <see cref="saveKeyPrefix"/>（本引擎把组件字段平铺在 Thing 节点下，
    ///   同一件东西上多个组件若用同名键会互相覆盖，AGENTS.md §7）；
    /// - **物品 Def 必须写 <c>&lt;tickerType&gt;Normal&lt;/tickerType&gt;</c>**，
    ///   否则 <c>CompTick</c> 根本不跑（Verse.Thing.cs:714-721）。
    /// </summary>
    public class CompProperties_PeriodicHeal : CompProperties
    {
        /// <summary>治疗间隔（tick）。120 tick = 2 秒。</summary>
        public int healIntervalTicks = 120;

        /// <summary>
        /// 包扎质量系数（0 = 无药 0.3 基准）。
        /// 疗愈花用 potencyTier0/1/2 = 0.6/1.0/1.4，这里默认 1.0（等于「有药」档）。
        /// </summary>
        public float tendPotency = 1.0f;

        /// <summary>包扎质量上限（0.7 = 无药上限）。</summary>
        public float tendMaxQuality = 0.7f;

        /// <summary>
        /// 存档键前缀。本引擎的存档把组件字段平铺在 Thing 节点下（没有按类分组），
        /// 所以键必须够独特，避免同一件东西上多个组件撞键。
        /// </summary>
        public string saveKeyPrefix = "botaniaPeriodicHeal";

        public CompProperties_PeriodicHeal()
        {
            compClass = typeof(CompPeriodicHeal);
        }

        /// <summary>「下次治疗时刻」的存档键。</summary>
        public string NextTickSaveKey => saveKeyPrefix + "NextTick";

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (healIntervalTicks <= 0)
            {
                yield return "healIntervalTicks must be greater than 0.";
            }
            if (tendPotency <= 0f)
            {
                yield return "tendPotency must be greater than 0.";
            }
            if (tendMaxQuality <= 0f)
            {
                yield return "tendMaxQuality must be greater than 0.";
            }
            if (saveKeyPrefix.NullOrEmpty())
            {
                yield return "saveKeyPrefix must not be empty (save fields are flat per Thing).";
            }
        }
    }

    /// <summary>
    /// 盖亚护符的「周期治疗」：每 <c>healIntervalTicks</c> 对佩戴者结算一次。
    ///
    /// <para><b>治疗方式完全对齐仓库既有的疗愈花 <see cref="CompHealingBloom"/></b>：
    /// 包扎用 <c>TendableNow()</c> + <c>SortByTendPriority()</c> + <c>Tended(quality, maxQuality)</c>，
    /// 治疤用 <c>HealthUtility.Cure()</c>（整条移除，不是削 Severity），
    /// 修肢用 <c>RestorePart()</c>。
    /// 之前那版自己发明了「削 Severity」，观感是「伤口一直在但一直不好」，已废弃。</para>
    ///
    /// <para><b>优先级</b>（每次结算按顺序，能治就停）：</para>
    /// <list type="number">
    /// <item>修断肢（<see cref="Hediff_MissingPart"/> → <c>RestorePart</c>）；</item>
    /// <item>治永久伤疤 / 慢性病（<c>IsPermanent() || def.chronic</c> → <c>HealthUtility.Cure</c>）；</item>
    /// <item>常规包扎（<c>TendableNow</c> 按 <c>SortByTendPriority</c> 排序，治前 N 个）。</item>
    /// </list>
    ///
    /// <para><b>视觉反馈</b>：每次真的治了东西，从小人脚底发一团绿色粒子往半身高度飘，
    /// 过程中逐渐变透明。见 <see cref="ThrowHealMotes"/>。</para>
    ///
    /// <para><b>节流只有一处</b>：<c>Find.TickManager.TicksGame &lt; nextTick</c>。
    /// 不要叠 <c>IsHashIntervalTick</c>（AGENTS.md §6 第 3 条）。</para>
    /// </summary>
    public class CompPeriodicHeal : ThingComp
    {
        /// <summary>下一次允许结算的游戏时刻。存档键见 <see cref="CompProperties_PeriodicHeal.NextTickSaveKey"/>。</summary>
        private int nextTick;

        /// <summary>每次结算最多包扎几个伤口（对齐疗愈花的 WoundsPerPawn 默认值）。</summary>
        private const int WoundsPerCycle = 2;

        public CompProperties_PeriodicHeal Props => (CompProperties_PeriodicHeal)props;

        /// <summary>当前佩戴者：护甲走 Pawn_ApparelTracker、武器走 Pawn_EquipmentTracker；没在身上返回 null。</summary>
        public Pawn Wearer => EquipUtil.GetHolder(parent);

        /// <summary>本次结算的包扎质量。算法照 <see cref="CompHealingBloom"/> 的 TendQuality。</summary>
        private float TendQuality =>
            Mathf.Clamp(0.75f * Props.tendPotency, 0f, Props.tendMaxQuality);

        public override void CompTick()
        {
            base.CompTick();

            // 节流只在这里，唯一一处。
            int now = Find.TickManager.TicksGame;
            if (now < nextTick)
            {
                return;
            }
            // ConfigErrors 已保证 > 0；这里兜底，避免配错时每 tick 都跑一遍全量 Hediff 扫描。
            int interval = Props.healIntervalTicks > 0 ? Props.healIntervalTicks : 120;
            nextTick = now + interval;

            Pawn wearer = Wearer;
            if (wearer == null)
            {
                return;
            }
            if (wearer.Dead || wearer.health?.hediffSet == null)
            {
                return;
            }

            // 顺序与疗愈花 DoTend 一致：断肢 → 伤疤 → 包扎。
            bool didSomething = DoHeal(wearer);
            if (didSomething)
            {
                ThrowHealMotes(wearer);
            }
        }

        /// <summary>
        /// 一次结算。返回 true 表示这次真的治了东西（用于决定要不要放粒子）。
        /// 逻辑照抄 <see cref="CompHealingBloom.DoTend"/> 的三段式。
        /// </summary>
        private bool DoHeal(Pawn wearer)
        {
            List<Hediff> hediffs = wearer.health.hediffSet.hediffs;
            bool healed = false;

            // ① 修断肢：取第一个「父部位不缺」的缺失部位。
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_MissingPart missing) || missing.Part == null)
                {
                    continue;
                }
                BodyPartRecord parentPart = missing.Part.parent;
                if (parentPart != null && wearer.health.hediffSet.PartIsMissing(parentPart))
                {
                    continue; // 父部位也缺，等父的先长回来
                }
                wearer.health.RestorePart(missing.Part);
                healed = true;
                break;
            }
            if (healed)
            {
                return true;
            }

            // ② 治永久伤疤 / 慢性病：整条 Cure（与疗愈花、原版 Luciferium 同一做法）。
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null || h.pawn != wearer)
                {
                    continue;
                }
                if (h is Hediff_MissingPart)
                {
                    continue;
                }
                if (!(h.IsPermanent() || h.def.chronic))
                {
                    continue;
                }
                if (h.def.countsAsAddedPartOrImplant)
                {
                    continue;
                }
                HealthUtility.Cure(h);
                return true; // Cure 会改列表，立刻返回
            }

            // ③ 常规包扎：按原版优先序取前 WoundsPerCycle 个可包扎的。
            List<Hediff> tendable = new List<Hediff>();
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] != null && hediffs[i].TendableNow())
                {
                    tendable.Add(hediffs[i]);
                }
            }
            if (tendable.Count == 0)
            {
                return false;
            }
            TendUtility.SortByTendPriority(tendable);
            int count = Mathf.Min(WoundsPerCycle, tendable.Count);
            float quality = TendQuality;
            for (int i = 0; i < count; i++)
            {
                tendable[i].Tended(quality, Props.tendMaxQuality, i);
                healed = true;
            }
            return healed;
        }

        // ---------------------------------------------------------------- 视觉反馈

        /// <summary>治疗绿：与疗愈花的 HealGreen 同一个值（CompHealingBloom.cs:830）。</summary>
        private static readonly Color HealGreen = new Color(0.35f, 1f, 0.5f);

        private static System.Reflection.FieldInfo moteColorField;
        private static bool moteColorResolved;

        /// <summary>
        /// 绿色粒子：从小人**脚底**升起，往**半身高度**飘，过程中逐渐透明。
        ///
        /// <para><b>为什么必须自建 Mote 子类</b></para>
        /// <c>MoteThrown.velocity</c> 是 <b>protected</b>（探针实测 CS0122），外部赋值不了；
        /// 而 <c>Mote</c> 基类根本没有 velocity。所以写 <see cref="HealRiseMote"/> 继承
        /// <c>MoteThrown</c>，在内部把 velocity 设好 —— 这是唯一能做出「上升」的合法路径。
        ///
        /// <para><b>渐隐</b></para>
        /// 靠 MoteDef 自身的 <c>fadeInTime / solidTime / fadeOutTime</c>
        /// （<c>Botania_Mote_MatterMote</c> = 0.3 / 5.0 / 0.3），Mote 生命周期结束时自动淡出。
        /// </summary>
        private static void ThrowHealMotes(Pawn wearer)
        {
            if (wearer == null || !wearer.Spawned)
            {
                return;
            }
            Map map = wearer.Map;
            if (map == null)
            {
                return;
            }

            ThingDef moteDef = DefDatabase<ThingDef>.GetNamedSilentFail("Botania_Mote_MatterMote");
            if (moteDef == null)
            {
                moteDef = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_SparkThrownFastBlue");
            }
            if (moteDef == null)
            {
                return;
            }

            // 脚底位置：DrawPos 已经是「脚下」的高度基准。
            Vector3 feet = wearer.DrawPos;

            const int Count = 8;
            for (int i = 0; i < Count; i++)
            {
                Vector3 pos = feet
                    + new Vector3(Rand.Range(-0.30f, 0.30f), 0f, Rand.Range(-0.30f, 0.30f));

                HealRiseMote mote = new HealRiseMote();
                mote.Setup(moteDef);
                mote.exactPosition = pos;
                mote.Scale = Rand.Range(0.75f, 1.15f);
                mote.rotationRate = Rand.Range(-25f, 25f);
                mote.yOffset = Rand.Range(0f, 0.10f);

                // 上升速度：Mote 存活约 5 秒（300 tick），半身约 0.5 格，
                // 取 0.5/120 ≈ 0.004 每 tick，淡出前刚好升到半身。
                mote.SetRiseVelocity(new Vector3(
                    Rand.Range(-0.004f, 0.004f),
                    0.004f,
                    Rand.Range(-0.004f, 0.004f)));

                if (!moteColorResolved)
                {
                    moteColorResolved = true;
                    System.Type t = typeof(Mote);
                    moteColorField = t.GetField("instanceColor",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                        ?? t.GetField("color",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                }
                if (moteColorField != null)
                {
                    moteColorField.SetValue(mote, HealGreen);
                }

                IntVec3 cell = new IntVec3(
                    Mathf.RoundToInt(pos.x), 0, Mathf.RoundToInt(pos.z));
                GenSpawn.Spawn(mote, cell, map, WipeMode.Vanish);
            }
        }

        /// <summary>
        /// 会上升的 Mote。
        ///
        /// 存在的唯一理由：<c>MoteThrown.velocity</c> 是 protected，
        /// 外部拿不到；继承之后内部就能赋值。除此之外不做任何事，
        /// 生命周期与淡出完全交给 <c>MoteThrown</c> 基类 + MoteDef 的 fade 参数。
        /// </summary>
        private class HealRiseMote : MoteThrown
        {
            /// <summary>把 Def 与图形挂上。直接 new 出来的 Mote 没有 def，必须手动设。</summary>
            public void Setup(ThingDef def)
            {
                this.def = def;
                this.def.graphicData = def.graphicData;
            }

            public void SetRiseVelocity(Vector3 v)
            {
                velocity = v;
            }
        }

        // ---------------------------------------------------------------- 存档

        public override void PostExposeData()
        {
            base.PostExposeData();
            int next = nextTick;
            Scribe_Values.Look(ref next, Props.NextTickSaveKey, 0);
            nextTick = next;
        }
    }
}
