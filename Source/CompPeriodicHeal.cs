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
        /// 每次结算愈合多少点伤口 Severity。
        ///
        /// 参照原版愈合速度：一个轻伤（Severity 约 1–8）在正常愈合下需要几天。
        /// 这里给 1.0，即每 2 秒削 1 点 —— 一个 Severity 8 的伤口约 16 秒愈合，
        /// 既明显快于自然愈合，又不会「瞬间消失」。
        ///
        /// 注意：Severity 归零时 Hediff 会被引擎自动移除，所以不需要手动 RemoveHediff。
        /// </summary>
        public float healAmountPerTick = 1.0f;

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
            if (healAmountPerTick <= 0f)
            {
                yield return "healAmountPerTick must be greater than 0.";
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
    /// <para><b>优先级（每次结算只做最高的一件，做完立刻 return）</b></para>
    /// <list type="number">
    /// <item>有<b>未愈合的伤口</b> → 让它的 Severity 减少 <see cref="CompProperties_PeriodicHeal.healAmountPerTick"/>
    ///       （同时把还没包扎的包扎上）。Severity 归零时引擎自动移除该 Hediff；</item>
    /// <item>没有未愈合伤口、但身上有<b>永久伤痕</b>（<c>IsPermanent()</c> 为真且 Severity 仍 &gt; 0）
    ///       → 同样削减其 Severity（疤痕也会消退，这也是「修疤」）；</item>
    /// <item>以上都没有，但有<b>缺失部位</b> → 再生一个部位。</item>
    /// </list>
    ///
    /// <para><b>为什么不再用 <c>HealthUtility.Cure</c></b></para>
    /// 上一版把「慢性病 / 已变疤痕的伤」整条 Cure 掉，玩家的观感是「戴上护符所有伤口和病瞬间消失」。
    /// 现在改成**逐点削减 Severity**：伤口、疤痕、慢性病都按同一套速率慢慢退，看得见过程。
    /// 唯一保留的「一次性动作」是第 3 项的 <c>RestorePart</c>，因为肢体没有 Severity 可以削。
    ///
    /// <para><b>节流只有一处</b></para>
    /// <c>Find.TickManager.TicksGame &lt; nextTick</c>（见 <see cref="CompTick"/>）。
    /// 不要叠 <c>IsHashIntervalTick</c>（AGENTS.md §6 第 3 条）。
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

            // 每次结算只做最高优先级的那一件，做完立刻 return。
            if (TryHealOneInjury(wearer))
            {
                return;
            }
            if (TryHealOneScar(wearer))
            {
                return;
            }
            TryRestoreOneMissingPart(wearer);
        }

        /// <summary>
        /// 优先级 1：挑**最重的一条未愈合伤口**，削它 <c>healAmountPerTick</c> 点 Severity；
        /// 顺便把还没包扎的包上（主人要求「既愈合又保留包扎」）。
        ///
        /// 为什么挑最重的：轻伤会随愈合自然先好，重的东西拖着才危险；
        /// 而且挑最重的会让面板上的伤口条肉眼可见地一格一格降。
        /// </summary>
        private bool TryHealOneInjury(Pawn wearer)
        {
            List<Hediff> hediffs = wearer.health.hediffSet.hediffs;
            Hediff_Injury worst = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_Injury injury))
                {
                    continue;
                }
                // 已经永久化（疤痕）的交给优先级 2，这里只处理仍然「可愈合」的伤口。
                if (injury.IsPermanent())
                {
                    continue;
                }
                if (injury.Severity <= 0f)
                {
                    continue;
                }
                if (worst == null || injury.Severity > worst.Severity)
                {
                    worst = injury;
                }
            }

            if (worst == null)
            {
                return false;
            }

            // 先包扎（只在确实可包扎时做，避免白白消耗包扎时长）。
            if (!worst.IsTended() && worst.TendableNow())
            {
                // 原版「无药」口径：药效 0.3、质量上限 0.7（TendUtility.cs:10-12）。
                float quality = TendUtility.CalculateBaseTendQuality(
                    null, wearer, TendUtility.NoMedicinePotency, TendUtility.NoMedicineQualityMax);
                worst.Tended(quality, TendUtility.NoMedicineQualityMax, 0);
            }

            // 愈合：Severity 归零时引擎会自己把 Hediff 移除（Hediff_AddInjury 的 PostTick 逻辑）。
            worst.Severity -= Props.healAmountPerTick;
            if (worst.Severity <= 0f)
            {
                wearer.health.RemoveHediff(worst);
            }
            else
            {
                wearer.health.Notify_HediffChanged(worst);
            }
            return true;
        }

        /// <summary>
        /// 优先级 2：没有可愈合伤口时，削一条**永久伤痕 / 慢性病**的 Severity。
        ///
        /// 判据保留原版 <c>HediffComp_HealPermanentWounds</c> 的筛选
        /// （<c>IsPermanent() || def.chronic</c>），但动作从「整条 Cure」改成「削一点」，
        /// 于是疤痕会慢慢淡掉而不是瞬间消失。
        /// 跳过「算作人造部件/植入物」的 Hediff（义体不是病）。
        /// </summary>
        private bool TryHealOneScar(Pawn wearer)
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
                if (hediff.Severity <= 0f)
                {
                    continue;
                }

                hediff.Severity -= Props.healAmountPerTick;
                if (hediff.Severity <= 0f)
                {
                    // 改 hediffs 列表，调用后立刻返回，不再继续遍历。
                    wearer.health.RemoveHediff(hediff);
                }
                else
                {
                    wearer.health.Notify_HediffChanged(hediff);
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// 优先级 3：再生一个缺失部位。只处理「缺肢链的顶端」（父部位没缺），
        /// 因为 <c>RestorePart</c> 本身会递归清掉该部位下所有子部位的 Hediff
        /// （_dev/_decomp/ilspy/Pawn_HealthTracker.cs:462-478）。
        /// </summary>
        private bool TryRestoreOneMissingPart(Pawn wearer)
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
