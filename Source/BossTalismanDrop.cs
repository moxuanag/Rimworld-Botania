using System;
using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// Boss 击杀掉落护符的共用逻辑。
    ///
    /// <para><b>为什么必须挂在 <c>Kill</c> 上</b></para>
    /// Pawn 一旦死亡就会被 Corpse 替换并离开地图，<c>Tick</c> 不再执行；
    /// 写在 tick 里的掉落永远不会触发（盖亚 Boss 那边已经实测踩过，
    /// 见 <see cref="Pawn_GaiaBoss.Kill"/> 的注释）。
    ///
    /// <para><b>三个 Boss ↔ 三枚护符（主人 2026-12-07 定）</b></para>
    /// | Boss | combatPower | 掉落 |
    /// |---|---|---|
    /// | 阿尔夫海姆之鹿 <c>Botania_ElfStag</c> | 450 | 一级 · 精灵护符 |
    /// | 泰拉守望者 <c>Botania_TerrasteelWarden</c> | 700 | 二级 · 泰拉护符 |
    /// | 盖亚·世界之魂 <c>Botania_GaiaWorldSoul</c> | 900 | 三级 · 盖亚护符 |
    ///
    /// 盖亚那只在自己类里已经有完整掉落表（核心 / 尘 / 锭 / 蓝图），
    /// 那边直接调 <see cref="SpawnOne"/> 补一行即可，不走本类。
    /// </summary>
    public static class BossTalismanDrop
    {
        /// <summary>
        /// 在指定格生成一枚护符。找不到 Def 只警告不抛异常
        /// （掉落缺席不该让 Boss 死亡流程炸掉）。
        /// </summary>
        public static void SpawnOne(Map map, IntVec3 pos, string talismanDefName)
        {
            if (map == null || !pos.IsValid || talismanDefName.NullOrEmpty())
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(talismanDefName);
            if (def == null)
            {
                Log.Warning("[Botania] Boss 掉落找不到护符 Def: " + talismanDefName);
                return;
            }
            try
            {
                Thing thing = ThingMaker.MakeThing(def);
                if (thing == null)
                {
                    Log.Warning("[Botania] Boss 掉落护符 MakeThing 返回 null: " + talismanDefName);
                    return;
                }
                GenSpawn.Spawn(thing, pos, map, WipeMode.VanishOrMoveAside);
                BotaniaDebug.Log("[Botania] Boss 掉落护符：" + def.LabelCap + " @ " + pos);
            }
            catch (Exception e)
            {
                Log.Warning("[Botania] Boss 掉落护符异常 " + talismanDefName + ": " + e);
            }
        }
    }
}
