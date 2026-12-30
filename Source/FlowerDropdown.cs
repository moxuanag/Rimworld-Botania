using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace Botania
{
    // 原版只给外层按钮排序，下拉项按 Def 加载顺序显示，按钮标题取当前建筑。
    // 在原版 ResolveDesignators 完成后复用它生成的建造命令，保留科研和 DLC 限制。
    [StaticConstructorOnStartup]
    internal sealed class FlowerDropdown : Designator_Dropdown
    {
        // RimWorld 1.7 只公开了 SetActiveDesignator。读取当前项可保留玩家刚选的花。
        private static readonly FieldInfo Active = typeof(Designator_Dropdown).GetField(
            "activeDesignator", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly DesignatorDropdownGroupDef group;

        static FlowerDropdown()
        {
            var category = DefDatabase<DesignationCategoryDef>.GetNamedSilentFail("Botania");
            if (category != null)
                Organize(category.AllResolvedDesignators);
        }

        internal static void Organize(List<Designator> cards)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (!(cards[i] is Designator_Dropdown card) || card.Elements.Count == 0 ||
                    !(card.Elements[0] is Designator_Build build))
                    continue;

                var group = build.PlacingDef.designatorDropdown;
                switch (group?.defName)
                {
                    case "Botania_ManaFlowers":
                    case "Botania_FunctionFlowers":
                    case "Botania_DefenseFlowers":
                        cards[i] = new FlowerDropdown(group, card.Elements);
                        break;
                }
            }
        }

        private FlowerDropdown(DesignatorDropdownGroupDef group, List<Designator> flowers)
        {
            this.group = group;
            flowers.Sort((a, b) => a.Order.CompareTo(b.Order));
            Order = flowers[0].Order;
            foreach (var flower in flowers)
                Add(flower);
        }

        public override string Label => group.LabelCap;

        // 先研究同档的第二朵花时，卡面和打开菜单时的默认蓝图也必须已解锁。
        // 具体选项仍由原版 SetupFloatMenu 每次打开时按 Visible 筛选。
        public override bool Visible
        {
            get
            {
                if (Active?.GetValue(this) is Designator current && current.Visible)
                    return true;

                foreach (var flower in Elements)
                {
                    if (!flower.Visible)
                        continue;
                    SetActiveDesignator(flower, false);
                    return true;
                }
                return false;
            }
        }
    }
}
