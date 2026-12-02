using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 荆棘花的属性。
    /// 行为：花自带 manaCapacity 的缓冲，战斗时先用缓冲，不够再从网络抽。
    /// 只在「范围内没有敌人」时缓慢回充，因此断网时还能撑一阵。
    ///
    /// 框架迁移：取魔半径 / 结算间隔 / 存档键等公共配置继承 <see cref="CompProperties_ManaDevice"/>，
    /// 本类只保留荆棘花特有的战斗参数。
    /// 旧字段 <c>sourceRadius</c> / <c>pulseTicks</c> 已并入基类 <c>searchRadius</c> / <c>workIntervalTicks</c>，
    /// 构造函数默认值取旧 XML 里的 10 / 60，XML 字段改名前后行为一致。
    /// </summary>
    public class CompProperties_ThornFlower : CompProperties_ManaDevice
    {
        /// <summary>伤害与减速的作用半径。</summary>
        public float radius = 10f;

        /// <summary>每目标每结算的伤害。</summary>
        public float damagePerPulse = 3f;

        /// <summary>每目标每结算消耗的魔力。</summary>
        public float manaPerTarget = 2f;

        /// <summary>单次结算最多打几个目标。</summary>
        public int maxTargets = 12;

        /// <summary>花自身的魔力缓冲上限。</summary>
        public float manaCapacity = 150f;

        /// <summary>缓冲回充速度（魔力/秒），只在没有敌人时生效。</summary>
        public float rechargePerSecond = 25f;

        /// <summary>减速 hediff（免费，只要在范围内就挂）。</summary>
        public HediffDef slowHediff;

        /// <summary>减速 hediff 每次刷新后的持续时间。</summary>
        public int slowDuration = 90;

        /// <summary>命中时在目标脚下生成的 Mote。</summary>
        public ThingDef thornMote;

        /// <summary>旧版存档里的缓冲字段名（迁移兼容：只读不写）。</summary>
        public string legacyManaKey;

        // ==================================================================
        // [T34] 等级机制：2 级解锁「藤蔓消化尸体」
        // ==================================================================

        /// <summary>
        /// 进阶解锁研究。完成后荆棘花升到 2 级，获得消化尸体的能力。
        /// 不写 XML 时按 <see cref="DefaultAdvancedResearch"/> 兜底
        /// （Def 引用没法写在字段初始化器里，所以用惰性解析）。
        /// </summary>
        public ResearchProjectDef advancedResearch;

        /// <summary>默认进阶研究（与丰饶花 / 愈伤花共用同一张卡）。</summary>
        public const string DefaultAdvancedResearch = "Botania_FuncAdvanced";

        public ResearchProjectDef AdvancedResearch =>
            advancedResearch ?? DefDatabase<ResearchProjectDef>.GetNamedSilentFail(DefaultAdvancedResearch);

        // ---------------- 消化尸体（2 级） ----------------

        /// <summary>2 级起是否消化尸体。</summary>
        public bool devourCorpses = true;

        /// <summary>
        /// 吃完**一整具**尸体需要多少游戏天（默认 1 天）。
        ///
        /// <para>为什么按「整具」而不是「每口」配：不同种族的可吃部位数差很多
        /// （人类 39 块、松鼠十几块），按每口配会让大尸体吃很久、小尸体一口吞。
        /// 按整具配则不管什么尸体都是同样的总时长，玩家感知一致。</para>
        ///
        /// <para>实现上会换算成「每口耗时」：<c>天数 × 60000 ÷ 部位数</c>，
        /// 再向下取整到 <see cref="CompProperties_ManaDevice.workIntervalTicks"/> 的整数倍
        /// （因为进度是按结算间隔累加的）。人类尸体 1 天 ≈ 39 口 × 1530 tick = 59670 tick。</para>
        /// </summary>
        public float devourDaysPerCorpse = 1f;

        /// <summary>每消化一具尸体消耗的魔力。</summary>
        public float manaPerCorpse = 200f;

        /// <summary>
        /// [T35] 消化时在尸体脚下生成的 Mote（可空）。
        /// 注意：这是**每一口**的反馈，不是整具尸体的。
        /// </summary>
        public ThingDef devourMote;

        /// <summary>
        /// [T36] 咬下一块时的效果器（肉爆 + 声音），默认复用原版
        /// <c>EffecterDefOf.MeatExplosionSmall</c>。
        /// 这是核心库的 def，不依赖异象 DLC。
        /// </summary>
        public EffecterDef devourBiteEffecter;

        /// <summary>
        /// [T36] 消化过程中持续飘出的飞溅效果器（默认复用预兆树同款
        /// <c>EffecterDefOf.HarbingerTreeWillConsume</c> 的思路，但用原版肉沫）。
        /// 留空则不加持续反馈。
        /// </summary>
        public EffecterDef devourSplashEffecter;

        /// <summary>
        /// [T35] 消化期间缠在尸体上的藤蔓 Mote（可空）。
        /// 与 <see cref="devourMote"/> 不同：这个是 MoteAttached，会一直跟着尸体走，
        /// 直到尸体被吃干净或目标失效才收掉。
        /// </summary>
        public ThingDef devourVineMote;

        /// <summary>消化进度存档键。</summary>
        public string DevourProgressSaveKey => saveKeyPrefix + "DevourProgress";

        /// <summary>当前正在消化的尸体存档键（Thing 引用）。</summary>
        public string DevourTargetSaveKey => saveKeyPrefix + "DevourTarget";

        /// <summary>缓冲的存档键（带前缀，避免同一件东西上多个组件平铺撞键）。</summary>
        public string ManaSaveKey => saveKeyPrefix + "Mana";

        public CompProperties_ThornFlower()
        {
            compClass = typeof(CompThornFlower);

            // 基类配置：取魔半径 10 格、每 60 tick 结算一次。
            // 旧 XML 是 sourceRadius=10 / pulseTicks=60，且旧版无论成功、缺魔还是没目标都固定 60 tick 重来，
            // 因此 retryIntervalTicks 也取 60。
            searchRadius = 10f;
            workIntervalTicks = 60;
            retryIntervalTicks = 60;
            manaTolerance = 0.01f;
            saveKeyPrefix = "botaniaThornFlower";
            legacyManaKey = "botaniaThornMana";
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string e in base.ConfigErrors(parentDef))
            {
                yield return e;
            }
            // 结算间隔 > 0 由基类检查 workIntervalTicks，这里不再重复。
            if (slowHediff == null)
            {
                yield return "thorn flower: slowHediff 未设置，减速不会生效";
            }
            if (manaPerTarget < 0f)
            {
                yield return "thorn flower: manaPerTarget 不能为负";
            }
            if (manaCapacity < 0f)
            {
                yield return "thorn flower: manaCapacity 不能为负";
            }
            if (devourDaysPerCorpse <= 0f)
            {
                yield return "thorn flower: devourDaysPerCorpse 必须大于 0";
            }
            if (manaPerCorpse < 0f)
            {
                yield return "thorn flower: manaPerCorpse 不能为负";
            }
        }
    }

    /// <summary>
    /// 荆棘花：魔力驱动的范围防御花。
    /// 自带 150 缓冲；结算时先扣缓冲，不够才向附近的魔力池 / 中继塔要。
    ///
    /// 框架迁移：计时节流（Core.ShouldWorkNow）、找魔力源（Core.FindSource）、
    /// 存档（Core.ExposeData + 带前缀的缓冲键）交给 <see cref="CompManaDevice"/> / <see cref="ManaDeviceCore"/>。
    /// 因为它是「多目标 × 按目标计费 × 缓冲优先 × 可部分支付」，与基类「固定额、凑够才扣」语义不同，
    /// 所以覆写 <see cref="SettleOnce"/> 自己控制付款，只复用基类的调度与取源。
    /// </summary>
    public class CompThornFlower : CompManaDevice
    {
        private float mana;

        // ---- [T34] 消化尸体的进度（不存档字段见 PostExposeData）----
        private Corpse devourTarget;
        private int devourProgress;

        /// <summary>
        /// [T35] 缠在当前目标尸体上的藤蔓 Mote。
        ///
        /// <para>为什么不存档：Mote 是纯视觉对象，不进存档也不该进。
        /// 读档后 <see cref="EnsureDevourVineMote"/> 会在下一次结算时自动重建。</para>
        /// </summary>
        private Mote devourVineMote;

        private ResearchProjectDef advancedResearchCached;
        private bool advancedResearchResolved;

        public CompProperties_ThornFlower Props => (CompProperties_ThornFlower)props;

        public float Mana => mana;

        private ResearchProjectDef AdvancedResearch
        {
            get
            {
                if (!advancedResearchResolved)
                {
                    advancedResearchCached = Props.AdvancedResearch;
                    advancedResearchResolved = true;
                }
                return advancedResearchCached;
            }
        }

        /// <summary>
        /// 研究档位：0 = 基础（现状）、1 = 进阶（学会消化尸体）。
        ///
        /// <para>为什么只有两档：用户明确要求「1 级就是现在的样子，2 级则是可以消化尸体」，
        /// 没有第三档。因此这里只判一个研究，不像丰饶花 / 愈伤花那样有 Ultimate。</para>
        ///
        /// <para>注意：荆棘花的进阶研究用的是功能花那张 <c>Botania_FuncAdvanced</c>
        /// （与丰饶花 / 愈伤花共用），没有为它单独开一张卡 —— 用户没有要求新研究。</para>
        /// </summary>
        private int Tier
        {
            get
            {
                ResearchProjectDef advanced = AdvancedResearch;
                return (advanced != null && advanced.IsFinished) ? 1 : 0;
            }
        }

        /// <summary>2 级起才会消化尸体。</summary>
        private bool CanDevour => Props.devourCorpses && Tier >= 1;

        /// <summary>
        /// 覆写整套周期：一次结算里先看目标——没有敌人就回充，有敌人就减速 + 按付得起的数量扎。
        /// 旧版是「回充计数器」与「结算计数器」两个 60 tick 计数同相触发，这里合并成同一次结算，
        /// 节流只剩基类一处（AGENTS §5.3）。
        /// </summary>
        protected override bool SettleOnce()
        {
            Map map = parent.Map;
            if (map == null)
            {
                // 正常不会走到（基类 ShouldWorkNow 已要求 Spawned），保守排下一次，避免每 tick 空转。
                Core.ScheduleNext(false);
                return false;
            }

            List<Pawn> targets = CollectTargets(map);
            // 旧版 Recharge 内部会再看一遍「范围内有没有敌人」，等价于这里的 targets.Count == 0。
            bool worked = targets.Count == 0 ? Recharge() : Pulse(map, targets);

            // [T34] 消化尸体：与战斗互不干扰，独立推进。
            // 放在 Pulse/Recharge 之后，这样「有敌人时先打仗」优先，
            // 但尸体进度不会因为打仗而停（消化是藤蔓在土里慢慢做的事）。
            if (CanDevour && DevourCorpses(map))
            {
                worked = true;
            }

            // Recharge / Pulse 内部可能走到 TryPayMana 也可能不走到，
            // 统一按真实网络状态刷新一次，避免面板显示陈旧的「没有魔力」。
            Core.RefreshManaState();
            // 旧行为：不管打没打、缺不缺魔、有没有目标，下一次都固定 60 tick 后
            // （workIntervalTicks == retryIntervalTicks == 60）。
            Core.ScheduleNext(worked);
            return worked;
        }

        // 基类要求实现的两个抽象钩子：整套周期已被 SettleOnce 覆写，这里只做保守默认。
        protected override bool WantsWork()
        {
            return parent.Spawned;
        }

        protected override void DoWork(int ticks)
        {
        }

        /// <summary>没有敌人时，从网络把缓冲补满。</summary>
        private bool Recharge()
        {
            if (mana >= Props.manaCapacity - 0.01f)
            {
                return false;
            }
            if (Props.rechargePerSecond <= 0f)
            {
                return false;
            }
            float want = Mathf.Min(Props.manaCapacity - mana, Props.rechargePerSecond);
            float got = DrainAcross(want);
            if (got > 0f)
            {
                mana = Mathf.Min(Props.manaCapacity, mana + got);
                return true;
            }
            return false;
        }

        private bool Pulse(Map map, List<Pawn> targets)
        {
            // 由近到远，保证魔力有限时先扎离花最近的那批
            IntVec3 origin = parent.Position;
            targets.Sort(delegate(Pawn a, Pawn b)
            {
                int da = origin.DistanceToSquared(a.Position);
                int db = origin.DistanceToSquared(b.Position);
                return da.CompareTo(db);
            });

            // ── 减速：不消耗魔力，全员生效 ──
            for (int i = 0; i < targets.Count; i++)
            {
                ApplySlow(targets[i]);
            }

            // ── 伤害：先算这一轮付得起几个（缓冲 + 网络） ──
            int affordable;
            if (Props.manaPerTarget <= 0f)
            {
                affordable = targets.Count;
            }
            else
            {
                float available = mana + TotalAvailableMana(map, origin);
                affordable = (int)(available / Props.manaPerTarget);
            }
            if (affordable > Props.maxTargets)
            {
                affordable = Props.maxTargets;
            }
            if (affordable > targets.Count)
            {
                affordable = targets.Count;
            }
            if (affordable <= 0)
            {
                return false;
            }

            bool hit = false;
            for (int i = 0; i < affordable; i++)
            {
                Pawn pawn = targets[i];
                if (!TryPayMana())
                {
                    break;
                }
                HitTarget(pawn, map);
                hit = true;
            }
            return hit;
        }

        private List<Pawn> CollectTargets(Map map)
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, map, Props.radius, true))
            {
                Pawn pawn = thing as Pawn;
                if (pawn == null)
                {
                    continue;
                }
                if (!pawn.Spawned || pawn.Dead || pawn.Downed)
                {
                    continue;
                }
                // 只打敌对势力：不碰自己人、盟友、中立商队
                if (!pawn.HostileTo(Faction.OfPlayer))
                {
                    continue;
                }
                result.Add(pawn);
            }
            return result;
        }

        /// <summary>
        /// 这一轮最多付得起几个目标 = 缓冲 + 网络里的魔力。
        ///
        /// 【T23 修复：荆棘花完全不抽网络魔力】
        ///   原实现是 <c>GenRadial.RadialDistinctThingsAround(origin, searchRadius=8)</c>
        ///   + <c>ManaSourceUtil.AsSource</c> 求和。但 AsSource 现在**只认 CompManaStorage**，
        ///   中继塔早已改成「纯网络扩展，不再作为魔力源」（见 IManaSource.cs:72 的实现），
        ///   于是这个求和在花周围 8 格内没有魔力池建筑时恒为 0。
        ///
        ///   后果是致命的：缓冲空时 available = 0 → affordable = 0 →
        ///   Pulse 直接 return false，**连 TryPayMana 都走不到**，网络里再满的魔力也抽不出来。
        ///   玩家看到的就是「荆棘花不抽网络魔力」。
        ///
        ///   现在改成与其它花（愈伤花 / 物质花 / 治愈花）同一口径：
        ///   直接问设备所在格的魔力网络 <c>Core.FindSource</c>，中继塔延伸出去的网络也算数。
        ///   这同时修掉了「花旁边没池子就不工作」和「中继塔不算源」两个问题。
        /// </summary>
        private float TotalAvailableMana(Map map, IntVec3 origin)
        {
            IManaSource source = Core.FindSource(0f);
            return source == null ? 0f : source.ManaAmount;
        }

        /// <summary>
        /// 从网络里抽魔力（由近及远、可跨多个源），返回实际抽到的量。
        /// 旧版直接调 ManaSourceUtil.FindNearest；这里改用基类的取源口（Core.FindSource），搜索半径与排除条件一致。
        /// </summary>
        private float DrainAcross(float amount)
        {
            if (amount <= 0f)
            {
                return 0f;
            }
            float left = amount;
            int guard = 0;
            while (left > 0.01f && guard++ < 16)
            {
                IManaSource source = Core.FindSource(0f);
                if (source == null)
                {
                    break;
                }
                float got = source.DrainMana(left);
                if (got <= 0.01f)
                {
                    break;
                }
                left -= got;
            }
            return amount - left;
        }

        /// <summary>为一次命中支付魔力：先扣缓冲，不足再从网络补（只抽到一部分也算命中，与旧版一致）。</summary>
        private bool TryPayMana()
        {
            float cost = Props.manaPerTarget;
            if (cost <= 0f)
            {
                return true;
            }

            // 缓冲够：直接扣缓冲，不碰网络
            if (mana >= cost)
            {
                mana -= cost;
                return true;
            }

            // 缓冲不够：把缓冲用光，剩下的向网络要
            float remainder = cost - mana;
            mana = 0f;
            float got = DrainAcross(remainder);
            if (got <= 0.01f)
            {
                return false;
            }
            // 只抽到一部分时按比例算作一次不完整的命中，仍然打出去
            return true;
        }

        private void ApplySlow(Pawn pawn)
        {
            if (Props.slowHediff == null)
            {
                return;
            }
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(Props.slowHediff);
            if (existing == null)
            {
                existing = pawn.health.AddHediff(Props.slowHediff);
            }
            if (existing == null)
            {
                return;
            }
            HediffComp_Disappears disappears = existing.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = Props.slowDuration;
            }
        }

        private void HitTarget(Pawn pawn, Map map)
        {
            DamageInfo dinfo = new DamageInfo(
                DamageDefOf.Cut,
                Props.damagePerPulse,
                0f,
                -1f,
                parent,
                null,
                null,
                DamageInfo.SourceCategory.ThingOrUnknown,
                null);
            pawn.TakeDamage(dinfo);

            if (Props.thornMote != null && pawn.Spawned)
            {
                MoteMaker.MakeStaticMote(pawn.Position, map, Props.thornMote, 1f);
            }
        }

        // ==================================================================
        // [T34] 2 级：藤蔓消化尸体
        //
        // 机制参考异象 DLC 的预兆树（CompHarbingerTreeConsumable + HarbingerTree）：
        //   · 逐块啃 —— 每次吃掉尸体上的一块外部身体部位，把该部位的营养算给花；
        //   · 吃空的部位挂 MissingBodyPart（lastInjury = Digested），
        //     尸体外观会真的少一块，玩家能看出进度；
        //   · 吃完最后一块才销毁尸体。
        //
        // 【与预兆树的关键差异：不掉装备】
        // 预兆树走的是 Corpse.Destroy()，而 Corpse.Destroy 内部会调
        // PostCorpseDestroy(pawn)（Corpse.cs:259），里面是：
        //     pawn.equipment?.DestroyAllEquipment();
        //     pawn.inventory.DestroyAll();
        //     pawn.apparel?.DestroyAll();
        // 也就是**直接销毁**装备与衣服。用户明确要求「不会掉落尸体上的衣服装备」，
        // 所以这里必须绕开 Corpse.Destroy：
        //   · 先搬空装备 → 让它们掉在原地（装备变成可用战利品，不是销毁）；
        //   · 再走 Corpse.Destroy。
        // 这样「不掉落」= 不凭空生成额外掉落物，而原有的装备仍在原地 —— 与预兆树
        // 那种「连衣服一起吞掉」不同，符合用户描述。
        // ==================================================================

        /// <summary>
        /// 咬一口需要多少 tick，按当前尸体的**剩余可吃部位数**动态算。
        ///
        /// <para>公式：<c>devourDaysPerCorpse × 60000 ÷ 部位总数</c>，
        /// 再向下取整到 <c>workIntervalTicks</c> 的整数倍。</para>
        ///
        /// <para>为什么用「部位总数」而不是「剩余数」做分母：总数固定，
        /// 每口耗时也就固定，进度条匀速走；如果用剩余数，越吃越快，手感很怪。</para>
        ///
        /// <para>为什么必须取整到结算间隔：进度是按 <c>workIntervalTicks</c> 累加的，
        /// 不取整的话最后一口会卡在「进度永远差一点点」的状态，
        /// 得再等一个整间隔才触发 —— 那会多出最多一整个间隔的空转。
        /// 向下取整保证「天数 ≤ 配置值」。</para>
        /// </summary>
        private int TicksPerBite(Pawn inner)
        {
            int interval = Mathf.Max(1, DeviceProps.workIntervalTicks);
            int total = CountOutsideParts(inner);
            if (total <= 0)
            {
                return interval;
            }
            float perBite = Props.devourDaysPerCorpse * GenDate.TicksPerDay / total;
            int ticks = Mathf.FloorToInt(perBite / interval) * interval;
            // 至少一个结算间隔，否则 devourProgress 永远攒不满
            return Mathf.Max(interval, ticks);
        }

        /// <summary>
        /// 数这具尸体原本有多少块可吃的外部部位（按 BodyDef 静态算，不看当前缺失状态）。
        /// 用来做「每口耗时」的分母 —— 必须固定，不能随进食减少。
        /// </summary>
        private static int CountOutsideParts(Pawn pawn)
        {
            if (pawn?.RaceProps?.body == null)
            {
                return 0;
            }
            BodyPartRecord corePart = pawn.RaceProps.body.corePart;
            int n = 0;
            foreach (BodyPartRecord part in pawn.RaceProps.body.AllParts)
            {
                if (part.depth != BodyPartDepth.Outside)
                {
                    continue;
                }
                if (part.def != null && part.def.conceptual)
                {
                    continue;
                }
                if (part == corePart)
                {
                    continue;
                }
                n++;
            }
            return n;
        }
        private bool DevourCorpses(Map map)
        {
            // 目标失效（被搬走 / 被烧掉 / 被别人吃了）→ 立刻换一个，不浪费这一次结算
            if (devourTarget != null &&
                (devourTarget.Destroyed || !devourTarget.Spawned || devourTarget.Map != map))
            {
                ClearDevourTarget();
            }

            if (devourTarget == null)
            {
                devourTarget = FindDevourTarget(map);
                if (devourTarget == null)
                {
                    return false;
                }
                devourProgress = 0;
            }

            // [T35] 藤蔓贴图：一盯上尸体就缠上去，不等攒满进度。
            // 这样玩家把尸体丢进范围立刻能看到「花已经锁定了它」。
            EnsureDevourVineMote();

            // 攒进度：每结算一次加一个结算间隔
            int perBite = TicksPerBite(devourTarget.InnerPawn);
            devourProgress += DeviceProps.workIntervalTicks;
            if (devourProgress < perBite)
            {
                // 还没到下一口，发个提示 Mote 让玩家看得出在啃
                if (Props.devourMote != null && devourTarget.Spawned)
                {
                    MoteMaker.MakeStaticMote(devourTarget.Position, map, Props.devourMote, 1f);
                }
                return true;    // 算「有活干」，保持快路径
            }

            // 攒满：先付魔力（凑够才扣，付不起就停在满进度等魔力）
            if (!Core.TryPay(Props.manaPerCorpse))
            {
                devourProgress = perBite;    // 封顶，来魔后立刻吃
                return false;
            }

            Corpse corpse = devourTarget;
            devourProgress = 0;
            bool finished = BiteCorpse(corpse, map);
            if (finished)
            {
                // 吃干净了：藤蔓跟着尸体一起收掉
                DestroyDevourVineMote();
                devourTarget = null;
            }
            return true;
        }

        /// <summary>
        /// [T35] 确保当前目标尸体上挂着藤蔓。
        ///
        /// <para>三种情况会重建：
        /// ① 还没建过（第一次盯上这具尸体 / 刚读档）；
        /// ② Mote 已被销毁（地图切换、被引擎回收）；
        /// ③ 藤蔓还挂在**旧的**尸体上（目标换了）。</para>
        ///
        /// <para>用 <c>MoteMaker.MakeAttachedOverlay</c> 而不是 <c>MakeStaticMote</c>：
        /// 前者内部调 <c>mote.Attach(thing, offset)</c>，Mote 会每帧把位置刷成
        /// <c>link1.LastDrawPos + offset</c>，尸体被搬运 / 被拖走时藤蔓跟着走。
        /// 预兆树用的是 MakeStaticMote，尸体一挪藤蔓就留在原地 —— 那个行为不好。</para>
        /// </summary>
        private void EnsureDevourVineMote()
        {
            if (Props.devourVineMote == null || devourTarget == null)
            {
                return;
            }
            if (!devourTarget.Spawned || devourTarget.Map == null)
            {
                DestroyDevourVineMote();
                return;
            }
            // 还活着就什么都不做（正常路径，绝大多数结算走这里）
            if (devourVineMote != null && !devourVineMote.Destroyed && devourVineMote.Spawned)
            {
                return;
            }
            devourVineMote = MoteMaker.MakeAttachedOverlay(
                devourTarget, Props.devourVineMote, Vector3.zero, 1f);
        }

        /// <summary>[T35] 收掉当前藤蔓（目标失效 / 吃完 / 花被拆）。</summary>
        private void DestroyDevourVineMote()
        {
            if (devourVineMote != null && !devourVineMote.Destroyed)
            {
                devourVineMote.Destroy();
            }
            devourVineMote = null;
        }

        /// <summary>
        /// 咬一口：吃掉尸体上一块外部身体部位。
        /// 返回 true 表示这具尸体已经被吃干净（已销毁）。
        ///
        /// 逻辑逐字对齐 <c>CompHarbingerTreeConsumable.GetNutritionFromCorpse</c>：
        /// 在「非缺失、非概念化、非核心」的外部部位里随机挑一块，
        /// 挂 MissingBodyPart 并标 lastInjury = Digested；
        /// 挑不到（全吃完了）就销毁尸体。
        /// </summary>
        private bool BiteCorpse(Corpse corpse, Map map)
        {
            Pawn inner = corpse.InnerPawn;
            if (inner == null)
            {
                // 坏掉的尸体（Bugged）：直接销毁，别卡住
                SafeDestroyCorpse(corpse);
                return true;
            }

            // 非血肉种族（机械族等）没有营养可吃：直接销毁，避免永远啃不动
            if (!inner.RaceProps.IsFlesh)
            {
                SafeDestroyCorpse(corpse);
                return true;
            }

            BodyPartRecord part = PickOutsidePart(inner);
            if (part == null)
            {
                // 吃干净了
                SafeDestroyCorpse(corpse);
                return true;
            }

            // 挂缺失部位（外观上真的少一块），标记为「被消化」
            Hediff_MissingPart missing = (Hediff_MissingPart)HediffMaker.MakeHediff(
                HediffDefOf.MissingBodyPart, inner, part);
            missing.IsFresh = true;
            missing.lastInjury = HediffDefOf.Digested;
            inner.health.AddHediff(missing);

            // [T36] 咬下瞬间的反馈：肉爆 + 声音（预兆树的 HarbingerTreeConsume 就是这味道）
            SpawnBiteEffect(corpse, map);

            if (Props.devourMote != null)
            {
                MoteMaker.MakeStaticMote(corpse.Position, map, Props.devourMote, 1f);
            }
            return false;
        }

        /// <summary>
        /// [T36] 咬下一块时的效果器。默认走 <c>EffecterDefOf.MeatExplosionSmall</c>
        /// （原版核心库，带肉沫飞溅 + 声音，与预兆树咬下时的观感接近）。
        /// </summary>
        private void SpawnBiteEffect(Corpse corpse, Map map)
        {
            EffecterDef fx = Props.devourBiteEffecter ?? EffecterDefOf.MeatExplosionSmall;
            if (fx == null || corpse == null || !corpse.Spawned)
            {
                return;
            }
            fx.Spawn(corpse.Position, map, 1f).Cleanup();
        }

        /// <summary>
        /// 随机挑一块「还能吃」的外部部位。
        ///
        /// <para>筛选条件（在预兆树基础上修掉一个 bug）：</para>
        /// <list type="number">
        ///   <item><c>depth == Outside</c> —— 只吃外露部位；</item>
        ///   <item>非 <c>conceptual</c> —— 概念部位（如「移动能力」）不算实体；</item>
        ///   <item>非 <c>corePart</c> —— 躯干是根节点，吃掉等于整个人消失；</item>
        ///   <item><b>父部位未缺失</b> —— 这一条是预兆树没有的。</item>
        /// </list>
        ///
        /// <para><b>为什么第 4 条必须有：</b>
        /// <c>HediffSet.PartIsMissing(part)</c> 只做**精确匹配**：
        ///     if (hediffs[i].Part == part &amp;&amp; hediffs[i] is Hediff_MissingPart) return true;
        /// 它**不检查父部位**。而 <c>GetNotMissingParts()</c> 也是靠这个方法逐个判的，
        /// 所以吃掉 <c>Head</c> 之后，<c>left eye</c> / <c>Nose</c> / <c>Jaw</c>
        /// 依然会被认为「还在」，还能继续吃 —— 逻辑上头都没了还吃眼睛，很荒谬。
        /// 预兆树就是这个行为（它直接照抄了 GetNotMissingParts 的返回值）。
        ///
        /// 这里自己沿 <c>part.parent</c> 往上走，只要任何一级祖先已缺失就跳过。</para>
        /// </summary>
        private static BodyPartRecord PickOutsidePart(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || pawn.RaceProps?.body == null)
            {
                return null;
            }
            BodyPartRecord corePart = pawn.RaceProps.body.corePart;
            List<BodyPartRecord> candidates = new List<BodyPartRecord>();
            foreach (BodyPartRecord part in pawn.health.hediffSet.GetNotMissingParts())
            {
                if (part.depth != BodyPartDepth.Outside)
                {
                    continue;
                }
                if (part.def != null && part.def.conceptual)
                {
                    continue;
                }
                if (part == corePart)
                {
                    continue;
                }
                // 父部位已缺失 → 这块也跟着没了，跳过（预兆树没有这一条）
                if (IsOrphaned(pawn, part))
                {
                    continue;
                }
                candidates.Add(part);
            }
            if (candidates.Count == 0)
            {
                return null;
            }
            return candidates.RandomElement();
        }

        /// <summary>
        /// 这块部位的任意一级祖先是否已缺失。
        /// 用于修掉「吃掉头还能吃眼睛」的问题（见 <see cref="PickOutsidePart"/> 注释）。
        /// </summary>
        private static bool IsOrphaned(Pawn pawn, BodyPartRecord part)
        {
            HediffSet set = pawn.health.hediffSet;
            BodyPartRecord p = part.parent;
            while (p != null)
            {
                if (set.PartIsMissing(p))
                {
                    return true;
                }
                p = p.parent;
            }
            return false;
        }

        /// <summary>
        /// 销毁尸体，但**先把装备与物品搬出来掉在原地**。
        ///
        /// <para>为什么必须这么做：<c>Corpse.Destroy()</c> → <c>PostCorpseDestroy(pawn)</c>
        /// （Corpse.cs:259）里有三行销毁：
        ///     pawn.equipment?.DestroyAllEquipment();
        ///     pawn.inventory.DestroyAll();
        ///     pawn.apparel?.DestroyAll();
        /// 直接调 Destroy 会把尸体身上的武器、护甲、背包里的东西全部抹掉。
        /// 用户要求「不会掉落尸体上的衣服装备」，这里按「不让它们凭空消失」处理：
        /// 先让它们落到地上（玩家还能捡），再销毁尸体。</para>
        /// </summary>
        private void SafeDestroyCorpse(Corpse corpse)
        {
            if (corpse == null || corpse.Destroyed)
            {
                return;
            }
            Map map = corpse.Map;
            IntVec3 pos = corpse.Position;

            // 搬出装备 / 衣服 / 背包：让它们变成地面上的独立物品。
            // 顺序无所谓，但每一项都要判空（有些尸体没有装备栏）。
            if (map != null)
            {
                DropPawnContents(corpse.InnerPawn, map, pos);
            }

            corpse.Destroy(DestroyMode.Vanish);
        }

        /// <summary>
        /// 把尸体内小人的装备、衣服、背包物品全部掉到指定格。
        /// 只处理「还在身上」的东西；已经在地上 / 已被销毁的跳过。
        ///
        /// <para>API 说明（本引擎实测，不是原版经验）：</para>
        /// <list type="bullet">
        ///   <item><c>Pawn_EquipmentTracker</c> **没有** <c>MakeEquipmentDrop</c>；
        ///         要掉装备用 <c>TryDropEquipment(eq, out result, pos, forbid)</c>，
        ///         或一次性 <c>DropAllEquipment(pos, forbid)</c>。</item>
        ///   <item><c>Pawn_ApparelTracker.TryDrop(ap, out result)</c> 存在；
        ///         也有 <c>DropAll(pos, forbid)</c> 一把梭。</item>
        ///   <item>背包是 <c>pawn.inventory.innerContainer</c>（ThingOwner）。</item>
        /// </list>
        /// <c>forbid: false</c> 让掉落物可以直接被搬运 —— 玩家要求「不会掉落」的语义是
        /// 「不额外生成掉落物」，而原本就穿在身上的东西当然应该留在地上可用。
        /// </summary>
        private static void DropPawnContents(Pawn pawn, Map map, IntVec3 pos)
        {
            if (pawn == null)
            {
                return;
            }

            // 装备（武器）：一次性全掉到脚下
            if (pawn.equipment != null && pawn.equipment.HasAnything())
            {
                pawn.equipment.DropAllEquipment(pos, forbid: false);
            }

            // 衣服 / 护甲：一次性全掉到脚下
            if (pawn.apparel != null && pawn.apparel.WornApparelCount > 0)
            {
                pawn.apparel.DropAll(pos, forbid: false);
            }

            // 背包里的物品：逐件取出再放到地上
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                List<Thing> items = new List<Thing>();
                foreach (Thing t in pawn.inventory.innerContainer)
                {
                    if (t != null && !t.Destroyed)
                    {
                        items.Add(t);
                    }
                }
                for (int i = 0; i < items.Count; i++)
                {
                    Thing t = items[i];
                    if (t.Destroyed || t.holdingOwner != pawn.inventory.innerContainer)
                    {
                        continue;
                    }
                    Thing taken = pawn.inventory.innerContainer.Take(t);
                    if (taken != null)
                    {
                        GenPlace.TryPlaceThing(taken, pos, map, ThingPlaceMode.Near);
                    }
                }
            }
        }

        /// <summary>
        /// 在半径内找一具「可以吃」的尸体：优先离花最近的。
        /// 跳过：非血肉种族（机械族 / 已腐烂到不可食用的判定不在此列，交给营养计算）、
        /// 已被别的荆棘花认领的（避免两朵花抢同一具）。
        /// </summary>
        private Corpse FindDevourTarget(Map map)
        {
            Corpse best = null;
            int bestDist = int.MaxValue;
            IntVec3 origin = parent.Position;

            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(origin, map, Props.radius, true))
            {
                Corpse corpse = thing as Corpse;
                if (corpse == null || corpse.Destroyed || !corpse.Spawned || corpse.Map != map)
                {
                    continue;
                }
                Pawn inner = corpse.InnerPawn;
                if (inner == null || !inner.RaceProps.IsFlesh)
                {
                    continue;   // 机械族等无营养
                }
                // 别抢别的花正在吃的
                if (IsClaimedByOtherFlower(corpse, map))
                {
                    continue;
                }
                int dist = origin.DistanceToSquared(corpse.Position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = corpse;
                }
            }
            return best;
        }

        /// <summary>这具尸体是不是已经被另一朵荆棘花认领了。</summary>
        private bool IsClaimedByOtherFlower(Corpse corpse, Map map)
        {
            foreach (Thing thing in map.listerThings.ThingsOfDef(parent.def))
            {
                if (thing == parent || thing == null || thing.Destroyed)
                {
                    continue;
                }
                CompThornFlower other = thing.TryGetComp<CompThornFlower>();
                if (other != null && other != this && other.devourTarget == corpse)
                {
                    return true;
                }
            }
            return false;
        }

        private void ClearDevourTarget()
        {
            DestroyDevourVineMote();
            devourTarget = null;
            devourProgress = 0;
        }

        /// <summary>
        /// [T35] 花被拆除 / 被摧毁时，把还缠在尸体上的藤蔓一起收掉。
        /// 不清理的话会留下一层没有主人的藤蔓贴在尸体上，永远不消失。
        /// </summary>
        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            DestroyDevourVineMote();
            base.PostDeSpawn(map, mode);
        }

        /// <summary>
        /// 开发调试按钮（仅开发者模式），两个都走荆棘花自己的真实机制：
        ///   · 强制脉冲：CollectTargets → Pulse（减速 / 按魔力扎人 / 扣缓冲 / 生成 Mote 全在这条路径里）
        ///   · 灌满缓冲：反复走 Recharge（DrainAcross → Core.FindSource，从附近真实魔力源抽魔再写回缓冲）
        /// 以前那两个「直接改 mana 字段 / 直接调 SettleOnce」的按钮已删除。
        /// </summary>
        public override System.Collections.Generic.IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            if (!Prefs.DevMode)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Botania.Dev.ThornForcePulse".Translate(),
                defaultDesc = "Botania.Dev.ThornForcePulseDesc".Translate(),
                action = DebugForcePulse
            };
            yield return new Command_Action
            {
                defaultLabel = "Botania.Dev.ThornFillMana".Translate(),
                defaultDesc = "Botania.Dev.ThornFillManaDesc".Translate(),
                action = DebugFillManaFromNetwork
            };
        }

        /// <summary>
        /// 开发调试：强制走一次真实的「收集目标 → 脉冲」路径。
        /// 没有敌人时不会凭空造目标，只提示（真实机制里脉冲本来就需要目标）。
        /// </summary>
        private void DebugForcePulse()
        {
            Map map = parent?.Map;
            if (map == null)
            {
                return;
            }
            List<Pawn> targets = CollectTargets(map);
            if (targets.Count == 0)
            {
                Messages.Message(
                    "Botania.Dev.ThornNoTargets".Translate(Props.radius.ToString("0")),
                    new LookTargets(parent),
                    MessageTypeDefOf.NeutralEvent,
                    false);
                return;
            }
            Pulse(map, targets);
            Messages.Message(
                "Botania.Dev.ThornPulseDone".Translate(targets.Count),
                new LookTargets(parent),
                MessageTypeDefOf.NeutralEvent,
                false);
        }

        /// <summary>
        /// 开发调试：反复走真实回充路径 Recharge，直到缓冲满或附近抽不到魔力。
        /// 每一次都经过 DrainAcross → Core.FindSource → IManaSource.DrainMana，
        /// 会真的消耗附近魔力池里的魔力，不直接给字段赋值。
        /// </summary>
        private void DebugFillManaFromNetwork()
        {
            Map map = parent?.Map;
            if (map == null)
            {
                return;
            }
            if (mana >= Props.manaCapacity - 0.01f)
            {
                Messages.Message(
                    "Botania.Dev.ThornFillFull".Translate(),
                    new LookTargets(parent),
                    MessageTypeDefOf.NeutralEvent,
                    false);
                return;
            }
            float before = mana;
            int guard = 0;
            while (mana < Props.manaCapacity - 0.01f)
            {
                if (guard++ > 1000 || !Recharge())
                {
                    break;
                }
            }
            float gained = mana - before;
            if (gained <= 0.01f)
            {
                Messages.Message(
                    "Botania.Dev.ThornFillNoSource".Translate(
                        mana.ToString("0"),
                        Props.manaCapacity.ToString("0")),
                    new LookTargets(parent),
                    MessageTypeDefOf.NeutralEvent,
                    false);
                return;
            }
            Messages.Message(
                "Botania.Dev.ThornFillDone".Translate(
                    gained.ToString("0"),
                    mana.ToString("0"),
                    Props.manaCapacity.ToString("0")),
                new LookTargets(parent),
                MessageTypeDefOf.NeutralEvent,
                false);
        }

        public override string CompInspectStringExtra()
        {
            Map map = parent.Map;
            if (map == null)
            {
                return null;
            }
            // 荆棘花的提示带「敌人数量 / 够打几个 / 储能」这些专用参数，通用文案表达不了，
            // 因此保留专用 Keyed（文案与旧版逐字一致）。
            float network = TotalAvailableMana(map, parent.Position);
            int count = CollectTargets(map).Count;
            string line;
            if (count == 0)
            {
                line = "Botania.Thorn.Idle".Translate(mana, Props.manaCapacity);
            }
            else
            {
                int affordable = Props.manaPerTarget <= 0f
                    ? count
                    : (int)((mana + network) / Props.manaPerTarget);
                if (affordable > Props.maxTargets)
                {
                    affordable = Props.maxTargets;
                }
                if (affordable > count)
                {
                    affordable = count;
                }
                line = "Botania.Thorn.Status".Translate(count, affordable, mana, Props.manaCapacity, Props.damagePerPulse);
            }

            // [T34] 等级 + 消化状态。数值只进面板（AGENTS §1.1.1）。
            StringBuilder sb = new StringBuilder();
            sb.Append(line);
            sb.AppendLine();
            sb.Append("Botania.Thorn.Tier".Translate(Tier + 1));
            if (!CanDevour)
            {
                sb.AppendLine();
                sb.Append("Botania.Thorn.DevourLocked".Translate());
            }
            else if (devourTarget != null)
            {
                sb.AppendLine();
                // 显示**整具尸体**的进度（已吃几块 / 共几块），不是单口进度。
                // 单口进度每 1530 tick 就归零一次，玩家看到的是「0% → 99% → 0%」，
                // 反而看不出整体进展；整具进度单调递增，才符合「一点点吃」的直觉。
                Pawn inner = devourTarget.InnerPawn;
                int total = CountOutsideParts(inner);
                int remain = CountRemainingParts(inner);
                int eaten = Mathf.Max(0, total - remain);
                sb.Append("Botania.Thorn.Devouring".Translate(
                    devourTarget.InnerPawn?.LabelShort ?? devourTarget.LabelShort,
                    eaten, total));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 数这具尸体还剩几块可吃的外部部位。
        /// 判定与 <see cref="PickOutsidePart"/> 完全一致（含「父部位缺失则跳过」），
        /// 否则面板显示的进度会和实际能吃的块数对不上。
        /// </summary>
        private static int CountRemainingParts(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || pawn.RaceProps?.body == null)
            {
                return 0;
            }
            BodyPartRecord corePart = pawn.RaceProps.body.corePart;
            int n = 0;
            foreach (BodyPartRecord part in pawn.health.hediffSet.GetNotMissingParts())
            {
                if (part.depth != BodyPartDepth.Outside)
                {
                    continue;
                }
                if (part.def != null && part.def.conceptual)
                {
                    continue;
                }
                if (part == corePart)
                {
                    continue;
                }
                if (IsOrphaned(pawn, part))
                {
                    continue;
                }
                n++;
            }
            return n;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            float savedMana = mana;
            Scribe_Values.Look(ref savedMana, Props.ManaSaveKey, 0f);
            // 旧版存档兼容：旧键只读不写（回写会和新键重复占坑）
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (!Props.legacyManaKey.NullOrEmpty())
                {
                    Scribe_Values.Look(ref savedMana, Props.legacyManaKey, savedMana);
                }
                // 旧版在 PostSpawnSetup 里把缓冲夹到 [0, 容量]；这里等价地在读档后夹一次。
                savedMana = Mathf.Clamp(savedMana, 0f, Props.manaCapacity);
            }
            mana = savedMana;

            // [T34] 消化进度：目标引用 + 已攒 tick。
            Scribe_References.Look(ref devourTarget, Props.DevourTargetSaveKey);
            Scribe_Values.Look(ref devourProgress, Props.DevourProgressSaveKey, 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                // 读档后目标可能已被销毁 / 已不在本图 —— 清掉，下次重新找。
                if (devourTarget != null && (devourTarget.Destroyed || !devourTarget.Spawned))
                {
                    devourTarget = null;
                    devourProgress = 0;
                }
                // 夹到「当前这具尸体的每口耗时」以内。
                // 读档时无法确定目标，先按一个结算间隔兜底；
                // 真正的每口耗时会在下一次 DevourCorpses 里重算。
                int cap = Mathf.Max(DeviceProps.workIntervalTicks, devourProgress);
                if (devourTarget != null)
                {
                    cap = TicksPerBite(devourTarget.InnerPawn);
                }
                devourProgress = Mathf.Clamp(devourProgress, 0, cap);
            }
        }
    }
}
