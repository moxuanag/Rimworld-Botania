using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 造物花的组件配置（规格 M4.4 / M5.2 / M6.1）。
    /// 公共的「找魔力源 / 凑够才扣 / 存档键前缀」继承 <see cref="CompProperties_ManaDevice"/>，
    /// 这里只放造物花特有的三个可调数值，XML 都能覆盖。
    /// </summary>
    public class CompProperties_MatterFlower : CompProperties_ManaDevice
    {
        /// <summary>M5.2 价格系数：消耗魔力 = 材料市值 × 数量 × 本值。</summary>
        public float manaMultiplier = 80f;

        /// <summary>M4.4 一次最多造多少个（固定 75，不随魔力动态调整）。</summary>
        public int maxCount = 75;

        /// <summary>M6.1 每多少 tick 生成一对汇聚 mote。</summary>
        public int particleIntervalTicks = 15;

        public CompProperties_MatterFlower()
        {
            compClass = typeof(CompMatterFlower);

            // 本花完全手动（M5.1 / M9）：基类的周期结算不参与生产，
            // 间隔取大值只是让基类的计时器空转得少一点。
            workIntervalTicks = 3600;
            retryIntervalTicks = 3600;
            manaTolerance = 0.01f;
            saveKeyPrefix = "botaniaMatter";
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (manaMultiplier <= 0f)
            {
                yield return "manaMultiplier must be greater than 0.";
            }
            if (maxCount <= 0)
            {
                yield return "maxCount must be greater than 0.";
            }
            if (particleIntervalTicks <= 0)
            {
                yield return "particleIntervalTicks must be greater than 0.";
            }
        }
    }

    /// <summary>
    /// 造物花：终极功能花，**手动**把魔力变成材料（规格 M3~M7）。
    ///
    /// 它不产魔、不自动干活、不自动扫描：
    ///   · 选择材料（M3）——每次点击都重新扫 <see cref="DefDatabase{T}"/>，配方解锁后立刻可见；
    ///   · 设置数量（M4）——滑块 + 输入框双向同步，1~75；
    ///   · 生产（M5）——先确认魔力够，再把产物全部落地，全成功才 <c>Core.TryPay</c> 扣费；
    ///     放不下 / 魔力不够都一分不扣。
    /// 表现（M6）交给 <see cref="MatterFlowerOverlay"/>。
    /// </summary>
    /// <remarks>
    /// <c>[StaticConstructorOnStartup]</c>：本类有 <c>static Texture2D</c> 字段（按钮图标），
    /// 引擎要求贴图资源必须在主线程加载，标了这个特性才会把静态初始化排到主线程
    /// （否则启动日志会报 "probably needs a StaticConstructorOnStartup attribute"）。
    /// </remarks>
    [StaticConstructorOnStartup]
    public class CompMatterFlower : CompManaDevice
    {
        // ---- M3.2 材料扫描的分类白/黑名单（按 ThingCategoryDef.defName 判定，不猜 defName）----

        /// <summary>M3.2-2：thingCategories 必须含其中之一（Botania 材料 / 花瓣 / 原版原料 / 制成品）。</summary>
        private static readonly HashSet<string> IncludeCategories = new HashSet<string>
        {
            "BotaniaItems",
            "BotaniaPetals",
            "ResourcesRaw",
            "Manufactured"
        };

        /// <summary>
        /// M3.2-3：thingCategories 含其中任何一个就排除。
        /// 本引擎没有名为 Armor / Furniture 的分类，对应的是 Apparel* / ArmorHeadgear / BuildingsFurniture；
        /// 另外把 Botania 自己的武器分类与尸体分类也列上，避免「能造出武器」。
        /// </summary>
        private static readonly HashSet<string> ExcludeCategories = new HashSet<string>
        {
            "Foods", "FoodMeals", "FoodRaw", "MeatRaw", "PlantFoodRaw", "AnimalProductRaw", "EggsUnfertilized",
            "Weapons", "WeaponsMelee", "WeaponsRanged", "WeaponsUnique", "Grenades",
            "BotaniaMelee", "BotaniaRanged",
            "Apparel", "Headgear", "ArmorHeadgear", "ApparelArmor", "ApparelUtility", "ApparelNoble", "HeadgearNoble",
            "Buildings", "BuildingsFurniture", "BuildingsProduction", "BuildingsArt",
            "Corpses", "CorpsesHumanlike", "CorpsesAnimal", "CorpsesInsect", "CorpsesMechanoid",
            "Unfinished"
        };

        /// <summary>M3.3 当前选中的材料；默认未选。</summary>
        private ThingDef matterMaterial;

        /// <summary>M4.1 一次造多少个；默认 1。</summary>
        private int matterCount = 1;

        private static Texture2D countIcon;
        private static Texture2D produceIcon;

        public CompProperties_MatterFlower Props => (CompProperties_MatterFlower)props;

        /// <summary>M4.4 上限固定 75（XML 可覆盖，但不随魔力变化）。</summary>
        private int MaxCount => Mathf.Max(1, Props.maxCount);

        /// <summary>花中央格（5×5 的中心，产物落在这里附近）。</summary>
        private IntVec3 CenterCell => GenAdj.OccupiedRect(parent).CenterCell;

        /// <summary>本次预计消耗魔力（未选材料时为 0）。</summary>
        private float CurrentCost => matterMaterial == null ? 0f : CostFor(matterMaterial, matterCount);

        private static Texture2D CountIcon
        {
            get
            {
                if (countIcon == null)
                {
                    countIcon = ContentFinder<Texture2D>.Get("UI/Icons/Botania/Transfer", false) ?? TexCommand.Install;
                }
                return countIcon;
            }
        }

        private static Texture2D ProduceIcon
        {
            get
            {
                if (produceIcon == null)
                {
                    produceIcon = ContentFinder<Texture2D>.Get("UI/Icons/Botania/Bloom", false) ?? TexCommand.Replant;
                }
                return produceIcon;
            }
        }

        // ================= M5.1 / M9：不自动生产 =================

        /// <summary>本花从不「想」自己干活，因此基类的周期结算永远不会扣魔力。</summary>
        protected override bool WantsWork()
        {
            return false;
        }

        protected override void DoWork(int ticks)
        {
        }

        /// <summary>
        /// 覆写基类整套周期：造物花只走玩家点击这条路（M5.1），
        /// 这里仅维持基类计时器的节奏，不扫描、不生产、不扣费。
        /// </summary>
        protected override bool SettleOnce()
        {
            Core.ScheduleNext(false);
            return false;
        }

        // ================= M6 动画 =================

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned)
            {
                return;
            }
            // M6.3：只在 Spawned 时运行，未选中也运行（CompTick 与选中状态无关）。
            MatterFlowerOverlay.Tick(parent, parent.Map, CenterCell, Props.particleIntervalTicks);
        }

        // ================= M3 材料扫描 =================

        /// <summary>
        /// M3.2 动态扫描可选材料：Item、分类命中白名单、不命中黑名单、市值 &gt; 0，按市值降序。
        /// M3.4 每次点击按钮重新调用一次（不缓存）。
        /// </summary>
        public static List<ThingDef> ValidMaterials()
        {
            List<ThingDef> result = new List<ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def == null || def.category != ThingCategory.Item)
                {
                    continue;
                }
                // 尸体也是 Item，但语义上不是「材料」
                if (def.IsCorpse || def.thingCategories == null)
                {
                    continue;
                }

                bool included = false;
                bool excluded = false;
                foreach (ThingCategoryDef category in def.thingCategories)
                {
                    if (category == null || category.defName.NullOrEmpty())
                    {
                        continue;
                    }
                    if (!included && IncludeCategories.Contains(category.defName))
                    {
                        included = true;
                    }
                    if (ExcludeCategories.Contains(category.defName))
                    {
                        excluded = true;
                        break;
                    }
                }
                if (!included || excluded)
                {
                    continue;
                }

                // M3.2-4：市值必须大于 0（0 市值的材料造出来等于白送）
                if (def.BaseMarketValue <= 0f)
                {
                    continue;
                }
                result.Add(def);
            }

            // 市值降序；同价按 defName 排，保证每次打开顺序稳定。
            result.Sort((a, b) =>
            {
                int byValue = b.BaseMarketValue.CompareTo(a.BaseMarketValue);
                return byValue != 0 ? byValue : string.CompareOrdinal(a.defName, b.defName);
            });
            return result;
        }

        /// <summary>M3.1 材料按钮与 FloatMenu 的图标：材料自身 uiIcon，没有就兜底，不留空白。</summary>
        private Texture2D MaterialIcon()
        {
            if (matterMaterial != null && matterMaterial.uiIcon != null)
            {
                return matterMaterial.uiIcon;
            }
            return TexCommand.Replant;
        }

        /// <summary>M3.2 点击「选择材料」：重新扫描并弹 FloatMenu。</summary>
        private void ShowMaterialMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (ThingDef def in ValidMaterials())
            {
                ThingDef captured = def;
                Texture2D icon = captured.uiIcon != null ? captured.uiIcon : TexCommand.Replant;
                string label = captured.LabelCap + " · " + captured.BaseMarketValue.ToString("F1");
                // 第三个参数是本引擎的 shownItemForIcon：列表里直接画出材料图标。
                options.Add(new FloatMenuOption(label, delegate { matterMaterial = captured; }, captured, icon));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("Botania.Matter.NoMaterial".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        // ================= M4 数量设置 =================

        private void OpenCountWindow()
        {
            Find.WindowStack.Add(new Dialog_MatterCount(this));
        }

        /// <summary>M4.2/M4.3 写回数量并钳制到 1~75。</summary>
        private void SetCount(int value)
        {
            matterCount = Mathf.Clamp(value, 1, MaxCount);
        }

        /// <summary>
        /// 数量设置窗口（M4）：滑块与输入框双向同步，确认才写回，取消不改。
        /// 放在同文件内，避免为一个小对话框再开一个 .cs。
        /// </summary>
        private class Dialog_MatterCount : Window
        {
            private readonly CompMatterFlower flower;
            private int count;
            private string buffer;

            public override Vector2 InitialSize => new Vector2(380f, 200f);

            public Dialog_MatterCount(CompMatterFlower flower)
            {
                this.flower = flower;
                int max = flower.MaxCount;
                count = Mathf.Clamp(flower.matterCount, 1, max);
                buffer = count.ToString();
                doCloseX = true;
                draggable = true;
                forcePause = true;
                absorbInputAroundWindow = true;
                closeOnAccept = true;
                closeOnCancel = true;
            }

            public override void DoWindowContents(Rect inRect)
            {
                int max = flower.MaxCount;

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), "Botania.Matter.CountTitle".Translate());
                Text.Font = GameFont.Small;

                // M4.2-1 滑块（1~75）：滑动后立刻同步输入框
                float slid = Widgets.HorizontalSlider(
                    new Rect(0f, 48f, inRect.width, 30f),
                    count,
                    1f,
                    max,
                    false,
                    null,
                    null,
                    null,
                    1f);
                int slidInt = Mathf.Clamp(Mathf.RoundToInt(slid), 1, max);
                if (slidInt != count)
                {
                    count = slidInt;
                    buffer = count.ToString();
                }

                // M4.2-2 手填输入框：合法数值立刻同步滑块，越界留到确认时钳制
                Rect fieldRect = new Rect(0f, 92f, 90f, 28f);
                string edited = Widgets.TextField(fieldRect, buffer);
                if (edited != buffer)
                {
                    buffer = edited;
                    if (int.TryParse(buffer, out int parsed) && parsed >= 1 && parsed <= max)
                    {
                        count = parsed;
                    }
                }

                // M4.3 确认写回 / 取消不改
                Rect okRect = new Rect(inRect.width - 210f, inRect.height - 36f, 100f, 32f);
                Rect cancelRect = new Rect(inRect.width - 100f, inRect.height - 36f, 100f, 32f);
                if (Widgets.ButtonText(okRect, "OK".Translate()))
                {
                    // 输入框里的数字优先（可能刚改完还没同步），仍然钳制到 1~75
                    flower.SetCount(int.TryParse(buffer, out int typed) ? typed : count);
                    Close(true);
                }
                if (Widgets.ButtonText(cancelRect, "Cancel".Translate()))
                {
                    Close(true);
                }
            }
        }

        // ================= M5 生产 =================

        /// <summary>M5.2 价格公式：材料市值 × 数量 × manaMultiplier。</summary>
        private float CostFor(ThingDef material, int count)
        {
            if (material == null)
            {
                return 0f;
            }
            return material.BaseMarketValue * count * Props.manaMultiplier;
        }

        /// <summary>
        /// M5 生产：完全手动。
        /// 顺序刻意是「先验魔力（不扣）→ 全部落地 → 才扣钱」：
        /// 任何一步失败都能全身而退，绝不出现「扣了钱没拿到东西」或「扣了半份」。
        /// </summary>
        private void TryProduce()
        {
            Map map = parent?.Map;
            if (map == null || !parent.Spawned)
            {
                return;
            }
            ThingDef material = matterMaterial;
            if (material == null)
            {
                Messages.Message("Botania.Matter.NoMaterial".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            int count = Mathf.Clamp(matterCount, 1, MaxCount);
            float cost = CostFor(material, count);

            // M5.2 魔力不够：提示并中止，一分不扣
            if (Core.FindSource(cost) == null)
            {
                Messages.Message("Botania.Matter.NoMana".Translate(cost.ToString("F0")), MessageTypeDefOf.RejectInput, false);
                return;
            }

            // M5.4 先尝试把 count 个材料全部放到中心格附近（squareRadius 2）；
            // 有一个放不下就回收已生成的，提示 NoSpace，不扣魔力。
            IntVec3 center = CenterCell;
            List<Thing> placed = new List<Thing>(count);
            bool allPlaced = true;
            for (int i = 0; i < count; i++)
            {
                Thing thing = ThingMaker.MakeThing(material, null);
                if (thing == null)
                {
                    allPlaced = false;
                    break;
                }
                // 一件一件放：近邻模式会自动并进已有同类堆叠，避免一次生成 75 个单件。
                thing.stackCount = 1;
                if (GenPlace.TryPlaceThing(thing, center, map, ThingPlaceMode.Near, squareRadius: 2))
                {
                    placed.Add(thing);
                }
                else
                {
                    thing.Destroy();
                    allPlaced = false;
                    break;
                }
            }

            if (!allPlaced)
            {
                for (int i = 0; i < placed.Count; i++)
                {
                    Thing t = placed[i];
                    // 叠进老堆叠的会被自动销毁，这里只清还在场上的
                    if (t != null && !t.Destroyed)
                    {
                        t.Destroy();
                    }
                }
                Messages.Message("Botania.Matter.NoSpace".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            // M5.3 产物已全部落地，现在才真正扣魔力（凑不够一分不扣）
            if (!Core.TryPay(cost))
            {
                for (int i = 0; i < placed.Count; i++)
                {
                    Thing t = placed[i];
                    if (t != null && !t.Destroyed)
                    {
                        t.Destroy();
                    }
                }
                Messages.Message("Botania.Matter.NoMana".Translate(cost.ToString("F0")), MessageTypeDefOf.RejectInput, false);
            }
        }

        // ================= M7 面板 =================

        public override string CompInspectStringExtra()
        {
            // M7.2：只列「材料 · 数量 · 本次消耗」。
            // 刻意不拼基类的「设备正在运转 / 已停工」——造物花是手动花（M5.1/M9），
            // 那行文案会让人以为它在自动消耗魔力。
            StringBuilder sb = new StringBuilder();
            sb.Append("Botania.Matter.InspectMaterial".Translate(MaterialLabel()));
            sb.AppendLine();
            sb.Append("Botania.Matter.InspectCount".Translate(matterCount.ToString()));
            sb.AppendLine();
            sb.Append("Botania.Matter.InspectCost".Translate(CurrentCost.ToString("F0")));
            return sb.ToString();
        }

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            foreach (StatDrawEntry entry in base.SpecialDisplayStats())
            {
                yield return entry;
            }
            // 本引擎里 BasicsNonPawn 存在；万一被别的语言包去掉也不至于崩。
            StatCategoryDef category = StatCategoryDefOf.BasicsNonPawn ?? StatCategoryDefOf.Basics;
            yield return new StatDrawEntry(
                category,
                "Botania.Matter.StatMaterial".Translate(),
                MaterialLabel(),
                null,
                3000);
            yield return new StatDrawEntry(
                category,
                "Botania.Matter.StatCount".Translate(),
                matterCount.ToString(),
                null,
                2990);
            yield return new StatDrawEntry(
                category,
                "Botania.Matter.StatCost".Translate(),
                CostFormula(),
                null,
                2980);
        }

        private string MaterialLabel()
        {
            return matterMaterial != null
                ? matterMaterial.LabelCap
                : "Botania.Matter.NoMaterial".Translate();
        }

        /// <summary>信息卡里的魔力公式：市值 × 数量 × 系数 = 总消耗。</summary>
        private string CostFormula()
        {
            if (matterMaterial == null)
            {
                return "Botania.Matter.NoMaterial".Translate();
            }
            float unit = matterMaterial.BaseMarketValue;
            return unit.ToString("F2") + " × " + matterCount + " × " + Props.manaMultiplier.ToString("F0")
                + " = " + CurrentCost.ToString("F0");
        }

        // ================= M3/M4/M5 Gizmo =================

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!parent.Spawned)
            {
                yield break;
            }

            // 1) 选择材料（M3.1）
            yield return new Command_Action
            {
                defaultLabel = "Botania.Matter.SelectMaterial".Translate(MaterialLabel()),
                defaultDesc = "Botania.Matter.SelectMaterialDesc".Translate(),
                icon = MaterialIcon(),
                action = ShowMaterialMenu
            };

            // 2) 设置数量（M4.1）
            yield return new Command_Action
            {
                defaultLabel = "Botania.Matter.SetCount".Translate(matterCount.ToString()),
                defaultDesc = "Botania.Matter.SetCountDesc".Translate(),
                icon = CountIcon,
                action = OpenCountWindow
            };

            // 3) 生产（M5.1）：未选材料或魔力不够时禁用
            float cost = CurrentCost;
            Command_Action produce = new Command_Action
            {
                defaultLabel = "Botania.Matter.Produce".Translate(cost.ToString("F0")),
                defaultDesc = "Botania.Matter.ProduceDesc".Translate(),
                icon = ProduceIcon,
                action = TryProduce
            };
            if (matterMaterial == null)
            {
                produce.Disable("Botania.Matter.NoMaterial".Translate());
            }
            else if (Core.FindSource(cost) == null)
            {
                produce.Disable("Botania.Matter.NoMana".Translate(cost.ToString("F0")));
            }
            yield return produce;
        }

        // ================= M7.1 存档 =================

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Defs.Look(ref matterMaterial, "botaniaMatterMaterial");
            Scribe_Values.Look(ref matterCount, "botaniaMatterCount", 1);
            // 读档后按当前上限钳制（XML 里的 maxCount 可能被调过）
            matterCount = Mathf.Clamp(matterCount, 1, MaxCount);
        }
    }
}
