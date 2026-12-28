using System.Collections.Generic;
using Verse;

namespace Botania
{
    /// <summary>
    /// 地面预警贴图的宿主组件：每帧把 <see cref="GroundTelegraph"/> 的登记项画出来。
    ///
    /// 注册方式：本引擎（同原版）在 Map.FillComponents 里用
    /// typeof(MapComponent).AllSubclassesNonAbstract() 反射自动实例化所有 MapComponent 子类，
    /// 所以只要继承 MapComponent + 提供 (Map) 构造函数即可，无需 XML 声明，也不要手动往
    /// map.components 里 Add（会自动加一次，再加就画两遍）。
    /// </summary>
    public class MapComponent_GroundTelegraph : MapComponent
    {
        internal List<GroundTelegraph.Entry> Entries = new List<GroundTelegraph.Entry>();

        public MapComponent_GroundTelegraph(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            if (Entries.Count > 0)
            {
                GroundTelegraph.TickFor(map, Entries);
            }
        }

        public override void MapComponentDraw()
        {
            GroundTelegraph.DrawFor(map);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref Entries, "groundTelegraphs", LookMode.Deep);
            Entries ??= new List<GroundTelegraph.Entry>();
        }
    }
}
