using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力地灯的放置规则：允许其它建筑盖在它上面。
    ///
    /// <para><b>为什么需要这个类：</b>
    /// 地灯的 <c>fillPercent</c> 是 0，<c>altitudeLayer</c> 是 Floor，
    /// 看起来像地板，但它的 <c>category</c> 仍是 <c>ThingCategory.Building</c>
    /// （继承自 <c>LampBase</c>），因此 <c>ThingDef.IsEdifice()</c> 返回 true。
    /// 而 <c>GenConstruct.BlocksConstruction</c>（GenConstruct.cs:758）有这一条：
    ///     if (t.def.IsEdifice() &amp;&amp; thingDef2.IsEdifice()) return true;
    /// 床、物品架也是 edifice，于是两者被判为冲突，床放不上去。</para>
    ///
    /// <para><b>正确解法：</b>不删 <c>fillPercent</c>（那是控制遮挡与光照的），
    /// 而是实现 <c>PlaceWorker.ForceAllowPlaceOver</c>。
    /// <c>GenConstruct.BlocksConstruction</c> 在判定 edifice 冲突**之前**会先问：
    ///     if (thingDef.entityDefToBuild.ForceAllowPlaceOver(t.def)) return false;   // 行 726
    /// 这个方法会遍历目标 Def 的所有 PlaceWorker，任意一个返回 true 就放行。
    /// 原版 <c>PlaceWorker_OnSteamGeyser</c> 就是同一个机制（允许盖在蒸汽喷泉上）。</para>
    ///
    /// <para><b>为什么只放行「非实心建筑」：</b>
    /// 全部放行会让两盏地灯叠在同一格（互相覆盖后拆一盏留下鬼影），
    /// 也会让墙、门这类实心建筑盖在灯上（视觉与光照都会乱）。
    /// 这里按 <c>Fillage == Full</c> 排除墙与门，其余（床、物品架、桌子、雕塑……）放行。</para>
    /// </summary>
    public class PlaceWorker_FloorLamp : PlaceWorker
    {
        /// <summary>地灯自己的 defName（PlaceWorker 拿不到 parentDef，只能按名字认）。</summary>
        public const string FloorLampDefName = "Botania_ManaFloorLamp";

        /// <summary>
        /// 允许哪些 def 盖在地灯上。返回 true = 放行。
        /// </summary>
        public override bool ForceAllowPlaceOver(BuildableDef otherDef)
        {
            if (otherDef == null)
            {
                return false;
            }

            // 不允许叠同款地灯：两盏灯在同一格会互相盖住，
            // 拆掉其中一盏后另一盏的光照状态容易错乱。
            if (otherDef.defName == FloorLampDefName)
            {
                return false;
            }

            ThingDef td = otherDef as ThingDef;
            if (td == null)
            {
                // TerrainDef 之类的不是 ThingDef，交给引擎按地形规则处理
                return false;
            }

            // 墙、门这类 Fillage == Full 的实心建筑不放行：
            // 它们本该占满整格，盖在灯上会让灯光穿透墙体。
            if (td.Fillage == FillCategory.Full)
            {
                return false;
            }

            // 只放行建筑类（床、物品架、桌子、雕塑、灯……）。
            // 物品（ThingCategory.Item）本来就靠 fillPercent 判定，
            // 走不到 edifice 那条分支，这里不必处理。
            if (td.category != ThingCategory.Building)
            {
                return false;
            }

            return true;
        }
    }
}
