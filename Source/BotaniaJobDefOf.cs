using Verse;

namespace Botania
{
    /// <summary>
    /// [T14] 模组自己的 JobDef 引用缓存。
    ///
    /// 为什么需要：本引擎（Waylith/Brutal，无 Harmony）没有原版那种
    /// DefOf 自动生成流程，自定义 JobDef 要在代码里拿到实例，
    /// 只能自己起一个 [StaticConstructorOnStartup] 类做一次查找。
    /// 直接写 DefDatabase&lt;JobDef&gt;.GetNamed("Botania_RechargeWand") 也行，
    /// 但那样每次调用都查字典；这里缓存一次，和原版 JobDefOf 的用法保持一致。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class BotaniaJobDefOf
    {
        public static readonly JobDef Botania_RechargeWand;

        static BotaniaJobDefOf()
        {
            Botania_RechargeWand = DefDatabase<JobDef>.GetNamed("Botania_RechargeWand", errorOnFail: false);
        }
    }
}
