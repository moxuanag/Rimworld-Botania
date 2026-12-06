using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>护符相关的判定工具。护符本身不带逻辑，效果由被它增强的东西主动查询。</summary>
    public static class TalismanUtil
    {
        public const string ElfTalismanDefName = "Botania_TalismanElf";
        public const string TerrasteelTalismanDefName = "Botania_TalismanTerrasteel";
        public const string GaiaTalismanDefName = "Botania_TalismanGaia";

        /// <summary>乘数常量：精灵护符对法杖的四项加成。</summary>
        public const float ElfManaFactor = 2.0f;
        public const float ElfRangeFactor = 1.5f;
        public const float ElfWarmupFactor = 0.7f;

        /// <summary>
        /// 佩戴者身上是否有指定 defName 的护符（Apparel）。null 安全。
        ///
        /// 为什么用 defName 字符串比较而不是 <c>ThingDef</c> 静态字段：
        /// 本模组的 Def 全部由 XML 提供，C# 侧没有 DefOf 类；
        /// <c>DefDatabase&lt;ThingDef&gt;.GetNamedSilentFail</c> 在 Mod 构造函数阶段
        /// 还返回 null（见 <c>BotaniaMod.cs:47</c> 的同类注释），字符串比较没有这个时序问题。
        /// </summary>
        public static bool Wears(Pawn pawn, string talismanDefName)
        {
            if (pawn == null || talismanDefName.NullOrEmpty())
            {
                return false;
            }
            // 未穿戴 / 已死亡的小人 apparel 可能为 null；WornApparel 也可能为 null。
            if (pawn.apparel?.WornApparel == null)
            {
                return false;
            }
            foreach (Apparel apparel in pawn.apparel.WornApparel)
            {
                if (apparel?.def != null && apparel.def.defName == talismanDefName)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>是否佩戴精灵护符。</summary>
        public static bool WearsElfTalisman(Pawn pawn)
        {
            return Wears(pawn, ElfTalismanDefName);
        }
    }
}
