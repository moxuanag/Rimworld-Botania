using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力地灯的放置规则：地灯是「发光地板」，任何建筑都能盖在它上面，
    /// 且**盖上去时不要把原来那件东西拆掉**。
    ///
    /// <para><b>为什么需要这个 PlaceWorker</b></para>
    ///
    /// <para>地灯 <c>fillPercent = 0</c>、<c>passability = PassThroughOnly</c>，
    /// 本该被当成地板。但 RimWorld 的建造判定有两条不同的路径，
    /// 方向相反，只改 Def 字段只能解决其中一条：</para>
    ///
    /// <list type="bullet">
    /// <item>
    /// <b>路径 A：<c>GenConstruct.CanPlaceBlueprintOver</c>（GenConstruct.cs:535）</b>
    /// —— 判断「能不能把这个蓝图放在那件东西上面」。
    /// 调用是 <c>newDef.ForceAllowPlaceOver(oldDef)</c>，
    /// 问的是**新建筑**（床）自己的 PlaceWorker。
    /// 这条路径靠 <c>building.isEdifice = false</c> 走
    /// <c>IsEdificeOverNonEdifice</c> 分支（行 559-569）就能放行。
    /// </item>
    /// <item>
    /// <b>路径 B：<c>GenConstruct.BlocksConstruction</c>（GenConstruct.cs:726）</b>
    /// —— 判断「这件事物会不会挡住建造」，也就是**要不要先把它拆掉**。
    /// 调用是 <c>thingDef.entityDefToBuild.ForceAllowPlaceOver(t.def)</c>，
    /// 问的是**新建筑自己（entityDefToBuild = 地灯成品）**的 PlaceWorker。
    /// 这条路径 <c>isEdifice</c> 管不到，必须由本类返回 <c>true</c> 才能放行。
    /// </item>
    /// </list>
    ///
    /// <para>如果不实现本类，玩家在花/草丛/家具上放地灯时，
    /// <c>Designator_Build.DesignateSingleCell</c>（Designator_Build.cs:558）
    /// 会先调 <c>GenSpawn.WipeExistingThings</c> 把原来的东西
    /// <c>DestroyMode.Deconstruct</c> 拆掉，然后才放蓝图 ——
    /// 玩家看到的就是「盖个灯先把花铲了」。</para>
    ///
    /// <para><b>为什么蓝图也会擦</b>：<c>entDef.blueprintDef</c> 由
    /// <c>ThingDefGenerator_Buildings.NewBlueprintDef_Thing</c> 生成，
    /// 它**不复制** <c>building.isEdifice</c>（对比 <c>NewFrameDef_Thing:223</c>
    /// 是复制了的），所以蓝图 def 的 <c>isEdifice</c> 是默认值 <c>true</c>。
    /// 于是 <c>SpawningWipes(蓝图, 花)</c> 命中
    /// <c>thingDef.IsEdifice() && buildableDef2.IsEdifice()</c> 那条，
    /// 把花判成「该被擦掉」。本类在 <c>BlocksConstruction</c> 更早的位置
    /// （行 726 早于行 758）就返回 <c>false</c>，绕过整个擦除判定。</para>
    /// </summary>
    public class PlaceWorker_FloorLamp : PlaceWorker
    {
        /// <summary>地灯自己的 defName，用来避免「地灯盖地灯」时互相放行导致叠放。</summary>
        public const string FloorLampDefName = "Botania_ManaFloorLamp";

        /// <summary>
        /// 允许其它建筑盖在地灯上，且不擦除被盖住的东西。
        ///
        /// <para><b>放行条件</b>（全部满足才返回 <c>true</c>）：</para>
        /// <list type="bullet">
        /// <item>对方不是 null；</item>
        /// <item>对方不是地灯自己（防止地灯叠地灯）；</item>
        /// <item>对方是 <see cref="ThingDef"/>（TerrainDef 不需要放行）；</item>
        /// <item>对方是 <see cref="ThingCategory.Building"/> 或
        ///       <see cref="ThingCategory.Plant"/> —— 只放行「盖建筑」和「盖在植物上」，
        ///       物品、尸体等仍按原版规则处理。</item>
        /// </list>
        ///
        /// <para><b>为什么不再排除 <c>Fillage == Full</c></b>：
        /// T39 版本排除了它，结果是床（<c>fillPercent = 1</c>）依旧擦花。
        /// 而 <c>Fillage</c> 在 <c>BlocksConstruction</c> 行 771 才用到，
        /// 那时本方法已经返回 <c>false</c> 提前退出了，排除它没有意义，
        /// 只会让「地灯盖在花上」这条被漏掉（花 <c>fillPercent = 0.15</c> → Partial，
        /// 其实能过，但草丛之类 <c>Full</c> 的会漏）。</para>
        /// </summary>
        public override bool ForceAllowPlaceOver(BuildableDef other)
        {
            if (other == null)
            {
                return false;
            }
            if (other.defName == FloorLampDefName)
            {
                return false;
            }
            if (!(other is ThingDef otherThing))
            {
                return false;
            }
            // 只放行「盖建筑」和「盖在植物上」。
            // 物品、尸体、投影等继续走原版逻辑（该压过去就压过去）。
            return otherThing.category == ThingCategory.Building
                || otherThing.category == ThingCategory.Plant;
        }
    }
}
