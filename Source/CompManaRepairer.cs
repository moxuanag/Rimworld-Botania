using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    public class CompProperties_ManaRepairer : CompProperties_ManaDevice
    {
        /// <summary>修复半径（格）。</summary>
        public float radius = 8f;

        /// <summary>每个目标每周期最多修复多少点耐久。</summary>
        public float hpPerCycle = 5f;

        /// <summary>每修复 1 点耐久消耗的魔力。</summary>
        public float manaPerHp = 5f;

        /// <summary>默认上限（玩家可在模组设置里改，或直接关掉上限）。</summary>
        public int maxTargets = 4;

        /// <summary>修建筑吗。</summary>
        public bool repairBuildings = true;

        /// <summary>修地上的物品（武器/服装/工具）吗。</summary>
        public bool repairItems;

        /// <summary>开关按钮的图标。</summary>
        public string toggleIcon = "UI/Icons/Botania/Repair";

        public CompProperties_ManaRepairer()
        {
            compClass = typeof(CompManaRepairer);

            // 基类配置：取魔半径 6 格、每 60 tick 一个周期（成功/失败都用同一间隔，保持旧行为）
            searchRadius = 6f;
            workIntervalTicks = 60;
            retryIntervalTicks = 60;
            manaTolerance = 0.01f;
            saveKeyPrefix = "botaniaRepairer";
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
            if (hpPerCycle <= 0f)
            {
                yield return "hpPerCycle must be greater than 0.";
            }
            if (manaPerHp < 0f)
            {
                yield return "manaPerHp must not be negative.";
            }
            if (maxTargets <= 0)
            {
                yield return "maxTargets must be greater than 0.";
            }
            if (!repairBuildings && !repairItems)
            {
                yield return "neither repairBuildings nor repairItems is enabled, the building would do nothing.";
            }
        }
    }

    /// <summary>
    /// 用魔力修复范围内的耐久。
    /// 建筑恢复器（repairBuildings）与装备修复器（repairItems）共用这套逻辑。
    ///
    /// 一个周期的账：
    ///   目标数 = min(范围内待修的东西, 上限)      ← 上限可在模组设置里关掉
    ///   每目标修补 hpPerCycle 点
    ///   总耗魔 = 目标数 × hpPerCycle × manaPerHp   ← 多修一个目标就多一份钱
    /// 魔力不够就按比例少修，抽不到则完全不动。
    /// </summary>
    public class CompManaRepairer : CompManaDevice
    {
        private bool enabled = true;

        /// <summary>上一周期实际修复的总耐久（仅用于检视显示）。</summary>
        private float lastRepaired;

        private int lastTargets;

        private float lastManaSpent;

        public CompProperties_ManaRepairer Props => (CompProperties_ManaRepairer)props;

        public bool Enabled => enabled;

        private Map Map => parent.Map;

        /// <summary>
        /// 生效的上限。建筑修复与装备修复各有一套设置，互不影响；
        /// 关掉上限就是「范围内多少都修」。
        /// </summary>
        private int EffectiveLimit
        {
            get
            {
                BotaniaModSettings settings = BotaniaModSettings.Instance;
                if (settings == null)
                {
                    return Mathf.Max(1, Props.maxTargets);
                }
                if (Props.repairItems)
                {
                    return settings.limitItemTargets
                        ? Mathf.Max(1, settings.maxItemTargets)
                        : int.MaxValue;
                }
                return settings.limitStructureTargets
                    ? Mathf.Max(1, settings.maxStructureTargets)
                    : int.MaxValue;
            }
        }

        /// <summary>
        /// 覆写整套周期：修复器是「按实际修理点数计费、可部分支付、多抽要退」，
        /// 与基类的「固定额、凑够才扣」语义不同，因此自己控制付款，只复用基类的
        /// 计时调度、取源（<see cref="ManaDeviceCore.FindSource"/>）与存档。
        /// </summary>
        protected override bool SettleOnce()
        {
            bool want = enabled && parent.Spawned && Map != null;
            if (want)
            {
                RunCycle();
            }
            else
            {
                // 关掉时不会跑 RunCycle、也就不会碰 TryPay / FindSource，
                // 主动把魔力状态刷成真实值，否则面板会一直显示上一次的结果。
                Core.RefreshManaState();
            }
            bool worked = want && lastRepaired > 0f;
            // 关掉时也保持同一节奏（老行为：每 60 tick 看一次，不做额外退避）
            Core.ScheduleNext(worked);
            return worked;
        }

        // 基类要求实现的两个抽象钩子：整套周期已被 SettleOnce 覆写，这里只做保守默认。
        protected override bool WantsWork()
        {
            return enabled;
        }

        protected override void DoWork(int ticks)
        {
        }

        private void RunCycle()
        {
            lastRepaired = 0f;
            lastTargets = 0;
            lastManaSpent = 0f;

            List<Thing> candidates = FindCandidates();
            if (candidates.Count == 0)
            {
                return;
            }

            // 越破越优先，免得火力分散在满血的墙上
            candidates.Sort((a, b) => Frac(a).CompareTo(Frac(b)));

            int count = Mathf.Min(candidates.Count, EffectiveLimit);

            // 每个目标这一周期「最多能修多少整数点」
            float[] caps = new float[count];
            float wantedHp = 0f;
            for (int i = 0; i < count; i++)
            {
                int missing = candidates[i].MaxHitPoints - candidates[i].HitPoints;
                caps[i] = Mathf.Min(Props.hpPerCycle, missing);
                wantedHp += caps[i];
            }
            if (wantedHp <= 0.01f)
            {
                return;
            }

            // 先看有多少魔力可用（不先扣，避免扣了钱没修到东西）
            IManaSource source = Core.FindSource(0f);
            float wantedMana = wantedHp * Props.manaPerHp;
            float available = source == null
                ? 0f
                : (Props.manaPerHp > 0f ? Mathf.Min(wantedMana, source.ManaAmount) : wantedMana);
            if (Props.manaPerHp <= 0f && source == null)
            {
                available = wantedMana; // 免费修复
            }

            float hpBudget = Props.manaPerHp > 0f ? available / Props.manaPerHp : wantedHp;
            hpBudget = Mathf.Min(hpBudget, wantedHp);
            if (hpBudget <= 0.01f)
            {
                return;
            }

            // 分配成整数点：先按均分取整，再把剩余预算逐点补上
            int[] heals = new int[count];
            int totalHeal = 0;
            float perTarget = hpBudget / count;
            for (int i = 0; i < count; i++)
            {
                int want = Mathf.RoundToInt(caps[i]);
                int heal = Mathf.Clamp(Mathf.FloorToInt(perTarget), 0, want);
                heals[i] = heal;
                totalHeal += heal;
            }
            int budgetInt = Mathf.FloorToInt(hpBudget + 0.0001f);
            for (int pass = 0; pass < 16 && totalHeal < budgetInt; pass++)
            {
                bool added = false;
                for (int i = 0; i < count && totalHeal < budgetInt; i++)
                {
                    int want = Mathf.RoundToInt(caps[i]);
                    if (heals[i] < want)
                    {
                        heals[i]++;
                        totalHeal++;
                        added = true;
                    }
                }
                if (!added)
                {
                    break;
                }
            }
            if (totalHeal <= 0)
            {
                return;
            }

            // 只按「真正要修的点数」扣费
            float charge = totalHeal * Props.manaPerHp;
            float spent = 0f;
            if (charge > 0.01f)
            {
                if (source == null)
                {
                    return;
                }
                spent = source.DrainMana(charge);
                if (spent + 0.01f < charge)
                {
                    // 魔力被别的设备抢走了：按实际到手的量砍掉修不完的部分
                    int affordable = Mathf.FloorToInt(spent / Props.manaPerHp);
                    for (int i = count - 1; i >= 0 && totalHeal > affordable; i--)
                    {
                        int cut = Mathf.Min(heals[i], totalHeal - affordable);
                        heals[i] -= cut;
                        totalHeal -= cut;
                    }
                    if (totalHeal <= 0)
                    {
                        // 一点也修不了：把抽出来的钱全部退回去
                        source.AddMana(spent);
                        return;
                    }
                }

                // 按实际修复点数结算，把多抽的零钱退回去（例：抽 7、每点 5，只修 1 点 → 退 2）
                float finalCost = totalHeal * Props.manaPerHp;
                if (spent > finalCost + 0.01f)
                {
                    source.AddMana(spent - finalCost);
                }
            }

            lastManaSpent = totalHeal * Props.manaPerHp;
            for (int i = 0; i < count; i++)
            {
                Thing thing = candidates[i];
                if (thing == null || thing.Destroyed || heals[i] <= 0)
                {
                    continue;
                }
                int missing = thing.MaxHitPoints - thing.HitPoints;
                int heal = Mathf.Clamp(heals[i], 0, missing);
                if (heal <= 0)
                {
                    continue;
                }
                thing.HitPoints += heal;
                lastRepaired += heal;
                lastTargets++;
            }
        }

        private static float Frac(Thing thing)
        {
            int max = thing.MaxHitPoints;
            if (max <= 0)
            {
                return 1f;
            }
            return (float)thing.HitPoints / max;
        }

        private List<Thing> FindCandidates()
        {
            List<Thing> result = new List<Thing>();
            Map map = Map;
            if (map == null)
            {
                return result;
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, map, Props.radius, true))
            {
                if (thing == parent || thing.Destroyed)
                {
                    continue;
                }
                if (!thing.def.useHitPoints || thing.MaxHitPoints <= 0)
                {
                    continue;
                }
                if (thing.HitPoints >= thing.MaxHitPoints)
                {
                    continue;
                }
                // 蓝图、框架、正在施工的东西不该被"修"
                if (thing.def.IsBlueprint || thing.def.IsFrame)
                {
                    continue;
                }
                // 尸体防着点：它也是 Item，但修尸体毫无意义
                if (thing is Corpse || thing.def.IsCorpse)
                {
                    continue;
                }
                if (thing.def.category == ThingCategory.Building)
                {
                    if (!Props.repairBuildings)
                    {
                        continue;
                    }
                    // 只修自己阵营的（中立/敌对建筑不管）
                    if (thing.Faction != null && thing.Faction != Faction.OfPlayer)
                    {
                        continue;
                    }
                }
                else if (thing.def.category == ThingCategory.Item)
                {
                    if (!Props.repairItems)
                    {
                        continue;
                    }
                }
                else
                {
                    // 人、植物等一律不碰
                    continue;
                }
                result.Add(thing);
            }
            return result;
        }

        /// <summary>向最近的魔力源抽 mana，返回实际抽到的量。</summary>
        private float TakeMana(float want)
        {
            Map map = Map;
            if (map == null || want <= 0f)
            {
                return 0f;
            }
            IManaSource source = Core.FindSource(1f);
            if (source == null)
            {
                return 0f;
            }
            return source.DrainMana(want);
        }

        public override string CompInspectStringExtra()
        {
            if (!enabled)
            {
                return "Botania.RepairerOff".Translate();
            }
            StringBuilder sb = new StringBuilder();
            int limit = EffectiveLimit;
            string limitText = limit == int.MaxValue
                ? "Botania.RepairerLimitUnlimited".Translate()
                : limit.ToString();
            sb.Append("Botania.RepairerWorking".Translate(
                Props.radius.ToString("F0"),
                limitText,
                Props.hpPerCycle.ToString("F0"),
                Props.manaPerHp.ToString("F1")));
            if (lastRepaired > 0.01f)
            {
                sb.Append("\n");
                sb.Append("Botania.RepairerLast".Translate(
                    lastRepaired.ToString("F0"),
                    lastTargets.ToString(),
                    lastManaSpent.ToString("F0")));
            }
            return sb.ToString();
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!parent.Spawned)
            {
                yield break;
            }
            yield return new Command_Toggle
            {
                defaultLabel = "Botania.RepairerToggle".Translate(),
                defaultDesc = "Botania.RepairerToggleDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get(Props.toggleIcon, false) ?? BaseContent.BadTex,
                isActive = () => enabled,
                toggleAction = () =>
                {
                    enabled = !enabled;
                    lastRepaired = 0f;
                    lastTargets = 0;
                    lastManaSpent = 0f;
                }
            };

            // ---- 开发调试按钮（仅开发者模式）----
            if (!Prefs.DevMode)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Botania.Dev.RepairNow".Translate(),
                defaultDesc = "Botania.Dev.RepairNowDesc".Translate(),
                action = delegate { SettleOnce(); }
            };
            yield return new Command_Action
            {
                defaultLabel = "Botania.Dev.DamageAround".Translate(),
                defaultDesc = "Botania.Dev.DamageAroundDesc".Translate(),
                action = delegate { DamageTargetsAround(); }
            };
        }

        /// <summary>
        /// 开发调试：把范围内的可修目标打残到半血，方便立刻测试「修复 → 扣费」。
        /// </summary>
        private void DamageTargetsAround()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            int touched = 0;
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, map, Props.radius, true))
            {
                if (thing == parent || thing.Destroyed || thing.MaxHitPoints <= 0)
                {
                    continue;
                }
                if (thing.def.category != ThingCategory.Building && thing.def.category != ThingCategory.Item)
                {
                    continue;
                }
                int target = thing.MaxHitPoints / 2;
                if (thing.HitPoints > target)
                {
                    thing.HitPoints = target;
                    touched++;
                }
            }
            Messages.Message("Botania.Dev.DamageAroundDone".Translate(touched),
                new LookTargets(parent), MessageTypeDefOf.NeutralEvent, false);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref enabled, "manaRepairerEnabled", true);
        }
    }
}
