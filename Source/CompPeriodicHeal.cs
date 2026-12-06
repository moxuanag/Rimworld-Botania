using System.Collections.Generic;
using RimWorld;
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
    ///   否则 <c>CompTick</c> 根本不跑（Thing.DoTick 只在 <c>TickerType.Normal</c> 分支调 <c>Tick()</c>，
    ///   Verse.Thing.cs:714-721）。
    /// </summary>
    public class CompProperties_PeriodicHeal : CompProperties
    {
        /// <summary>治疗间隔（tick）。120 tick = 2 秒。</summary>
        public int healIntervalTicks = 120;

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
            if (saveKeyPrefix.NullOrEmpty())
            {
                yield return "saveKeyPrefix must not be empty (save fields are flat per Thing).";
            }
        }
    }

    /// <summary>
    /// 盖亚护符的「周期治疗」：每 <c>healIntervalTicks</c> 对佩戴者结算**一件事**，按优先级短路。
    ///
    /// <para><b>优先级（每 tick 只做最高的一件，做完立刻 return）</b></para>
    /// <list type="number">
    /// <item>有可包扎的 <see cref="Hediff_Injury"/> → 把它包扎上；</item>
    /// <item>无伤、有永久伤/慢性病（疤痕）→ 治好它；</item>
    /// <item>无伤无疤、有 <see cref="Hediff_MissingPart"/> → 再生该部位。</item>
    /// </list>
    ///
    /// <para><b>三项动作全部照原版做法，不自己发明：</b></para>
    /// <list type="bullet">
    /// <item>包扎 = <c>Hediff.Tended(quality, maxQuality, batchPosition)</c>。
    ///   原版 <c>TendUtility.DoTend</c> 对每个待包扎 Hediff 就是调它
    ///   （_dev/_decomp/ilspy/_TendUtility.cs:40-43）；落地到
    ///   <c>HediffComp_TendDuration.CompTended</c> 写 <c>tendQuality</c> 与 <c>tendTicksLeft</c>，
    ///   而 <c>IsTended</c> 只判 <c>tendTicksLeft &gt; 0</c>
    ///   （_dev/_decomp/ilspy/HediffComp_TendDuration.cs:44-53、182-200）。
    ///   质量用原版「无药」口径：<c>NoMedicinePotency = 0.3f</c>、<c>NoMedicineQualityMax = 0.7f</c>
    ///   （_TendUtility.cs:10-12），医生传 null（原版 <c>CalculateBaseTendQuality</c> 对 null doctor
    ///   兜底 0.75，再乘药效、再被 <c>MedicalQualityMax</c> 夹住，_TendUtility.cs:97-111）。</item>
    /// <item>治疤痕 = <c>HealthUtility.Cure(hediff)</c>，**不是**扣 Severity。原版
    ///   <c>HediffComp_HealPermanentWounds.TryHealRandomPermanentWound</c> 筛
    ///   <c>hd.IsPermanent() || hd.def.chronic</c> 后就是调 <c>HealthUtility.Cure</c>
    ///   （_dev/_decomp/ilspy/HediffComp_HealPermanentWounds.cs:33-43）；
    ///   <c>HealthUtility.Cure</c> 内部是 <c>pawn.health.RemoveHediff(hediff)</c>
    ///   （_dev/_decomp/ilspy/HealthUtility.cs:823-847）。</item>
    /// <item>再生肢体 = <c>pawn.health.RestorePart(part)</c>。**原版没有「RegeneratedPart」这种 HediffDef**：
    ///   <c>HediffDefOf</c> 里只有 <c>MissingBodyPart</c>
    ///   （_dev/_decomp/ilspy/HediffDefOf.cs:16），Luciferium 的描述也明确写
    ///   「it cannot regenerate lost limbs」（Data/Core/Defs/Drugs/Luciferium.xml:9 附近）。
    ///   真正恢复部位的是 <c>Pawn_HealthTracker.RestorePart</c>
    ///   （_dev/_decomp/ilspy/Pawn_HealthTracker.cs:447-478）：它对目标部位及其所有子部位
    ///   直接移除 Hediff（<c>!hediff.def.keepOnBodyPartRestoration</c> 的才移，所以 MissingPart 自己会被移掉），
    ///   然后 <c>DirtyCache()</c> + <c>CheckForStateChange</c>。原版调用点：
    ///   <c>HealthUtility.Cure(BodyPartRecord, Pawn)</c>（HealthUtility.cs:849-853）、
    ///   <c>HealthUtility.HealNonPermanentInjuriesAndRestoreLegs</c>（HealthUtility.cs:160-163）、
    ///   生物塑形仓再生周期（_CompBiosculpterPod_HealingCycle.cs:104-107 用 <c>HealthUtility.Cure</c>）。</item>
    /// </list>
    ///
    /// <para><b>节流只有一处</b>：<c>Find.TickManager.TicksGame &lt; nextTick</c>。
    /// 不叠 <c>IsHashIntervalTick</c>（AGENTS.md §6 第 3 条：两层节流相位不同会永不触发）。</para>
    ///
    /// <para><b>不在 <c>PostSpawnSetup</c> 里结算</b>（AGENTS.md §6 第 2 条）：这里干脆不重写它。</para>
    /// </summary>
    public class CompPeriodicHeal : ThingComp
    {
        /// <summary>下一次允许结算的游戏时刻。存档键见 <see cref="CompProperties_PeriodicHeal.NextTickSaveKey"/>。</summary>
        private int nextTick;

        public CompProperties_PeriodicHeal Props => (CompProperties_PeriodicHeal)props;

        /// <summary>当前佩戴者：护甲走 Pawn_ApparelTracker、武器走 Pawn_EquipmentTracker；没在身上返回 null。</summary>
        public Pawn Wearer => EquipUtil.GetHolder(parent);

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

            // 每 tick 只做最高优先级的那一件，做完立刻 return。
            if (TryTendOneInjury(wearer))
            {
                return;
            }
            if (TryCureOnePermanentHediff(wearer))
            {
                return;
            }
            TryRestoreOneMissingPart(wearer);
        }

        /// <summary>
        /// 优先级 1：把一条未包扎、且现在确实可包扎的伤口包上。
        /// 「可包扎」直接用原版谓词 <c>Hediff.TendableNow()</c>（Hediff.cs:322-337），
        /// 另外排除已包扎（避免把 tick 浪费在刷新包扎时长上）。
        /// </summary>
        private static bool TryTendOneInjury(Pawn wearer)
        {
            List<Hediff> hediffs = wearer.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_Injury injury))
                {
                    continue;
                }
                if (injury.IsPermanent() || injury.IsTended())
                {
                    continue;
                }
                if (!injury.TendableNow())
                {
                    continue;
                }
                TendInjury(injury, wearer);
                return true;
            }
            return false;
        }

        private static void TendInjury(Hediff_Injury injury, Pawn wearer)
        {
            // 原版「无药」口径：药效 0.3、质量上限 0.7（TendUtility.cs:10-12）。
            float quality = TendUtility.CalculateBaseTendQuality(
                null, wearer, TendUtility.NoMedicinePotency, TendUtility.NoMedicineQualityMax);
            injury.Tended(quality, TendUtility.NoMedicineQualityMax, 0);
        }

        /// <summary>
        /// 优先级 2：治好一处疤痕 / 慢性病。筛选条件与动作都照抄原版
        /// <c>HediffComp_HealPermanentWounds.TryHealRandomPermanentWound</c>
        /// （_dev/_decomp/ilspy/HediffComp_HealPermanentWounds.cs:33-43）：
        /// <c>IsPermanent() || def.chronic</c> → <c>HealthUtility.Cure</c>。
        /// 额外跳过「算作人造部件/植入物」的 Hediff 与缺肢（缺肢归优先级 3）。
        /// </summary>
        private static bool TryCureOnePermanentHediff(Pawn wearer)
        {
            List<Hediff> hediffs = wearer.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff == null || hediff.pawn != wearer)
                {
                    continue;
                }
                if (hediff is Hediff_MissingPart)
                {
                    continue;
                }
                if (!(hediff.IsPermanent() || hediff.def.chronic))
                {
                    continue;
                }
                if (hediff.def.countsAsAddedPartOrImplant)
                {
                    continue;
                }
                // Cure = RemoveHediff，会改 hediffs 列表；调用后立刻返回，不再继续遍历。
                HealthUtility.Cure(hediff);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 优先级 3：再生一个缺失部位。只处理「缺肢链的顶端」（父部位没缺），
        /// 因为 <c>RestorePart</c> 本身会递归清掉该部位下所有子部位的 Hediff
        /// （_dev/_decomp/ilspy/Pawn_HealthTracker.cs:462-478）。
        /// </summary>
        private static bool TryRestoreOneMissingPart(Pawn wearer)
        {
            List<Hediff> hediffs = wearer.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_MissingPart missing))
                {
                    continue;
                }
                if (missing.Part == null)
                {
                    continue;
                }
                BodyPartRecord parent = missing.Part.parent;
                if (parent != null && wearer.health.hediffSet.PartIsMissing(parent))
                {
                    // 父部位也缺，交给顶端那一条去递归恢复。
                    continue;
                }
                wearer.health.RestorePart(missing.Part);
                return true;
            }
            return false;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            int next = nextTick;
            Scribe_Values.Look(ref next, Props.NextTickSaveKey, 0);
            nextTick = next;
        }
    }
}
