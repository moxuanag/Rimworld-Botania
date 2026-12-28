using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 材料转化的公共逻辑：白雏菊（自动）和森林法杖（手动）共用同一张规则表，
    /// 保证"把木头变活木"从哪条路走都是同一个结果。
    /// </summary>
    public static class ManaTransmutation
    {
        public static ManaConversionRule FindRule(List<ManaConversionRule> rules, ThingDef def)
        {
            if (rules == null || def == null)
            {
                return null;
            }
            for (int i = 0; i < rules.Count; i++)
            {
                ManaConversionRule rule = rules[i];
                if (rule == null)
                {
                    continue;
                }
                if (rule.fromDef != null && def == rule.fromDef)
                {
                    return rule;
                }
                if (rule.fromDef == null && rule.fromCategory != null && def.IsWithinCategory(rule.fromCategory))
                {
                    return rule;
                }
            }
            return null;
        }

        /// <summary>
        /// 把这个物品堆转化掉。调用方负责先扣魔力。
        /// </summary>
        public static bool TryConvert(Thing input, ManaConversionRule rule)
        {
            if (rule == null)
            {
                return false;
            }
            return TryConvert(input, rule, rule.count);
        }

        /// <summary>
        /// 按指定数量转化（不超过堆叠数）。返回是否真的转化了。
        /// </summary>
        public static bool TryConvert(Thing input, ManaConversionRule rule, int wanted)
        {
            if (input == null || rule == null || rule.toDef == null || input.Map == null)
            {
                return false;
            }
            int count = Math.Min(wanted, input.stackCount);
            if (count <= 0)
            {
                return false;
            }

            if (!TryPlaceProduct(rule.toDef, count, input.PositionHeld, input.Map, out _))
            {
                return false;
            }
            input.SplitOff(count).Destroy(DestroyMode.Vanish);
            return true;
        }

        /// <summary>
        /// Near 可能把部分产物并入旧堆后才返回 false。按引擎回调记录实际接收的堆与增量，
        /// 这样落地或付款失败时只撤回本次新增的部分，不丢原料，也不白送成品。
        /// </summary>
        internal static bool TryPlaceProduct(ThingDef def, int count, IntVec3 cell, Map map,
            out List<(Thing stack, int added)> placed, int squareRadius = 1)
        {
            var changes = new List<(Thing stack, int added)>();
            placed = changes;
            while (count > 0)
            {
                Thing output = ThingMaker.MakeThing(def);
                int batch = Math.Min(count, Math.Max(1, def.stackLimit));
                output.stackCount = batch;
                if (!GenPlace.TryPlaceThing(output, cell, map, ThingPlaceMode.Near,
                    placedAction: (stack, added) => changes.Add((stack, added)), squareRadius: squareRadius))
                {
                    if (!output.Destroyed && !output.Spawned)
                    {
                        output.Destroy(DestroyMode.Vanish);
                    }
                    UndoPlacement(changes);
                    return false;
                }
                count -= batch;
            }
            return true;
        }

        internal static void UndoPlacement(List<(Thing stack, int added)> placed)
        {
            for (int i = placed.Count - 1; i >= 0; i--)
            {
                var (stack, added) = placed[i];
                if (!stack.Destroyed && added > 0)
                {
                    stack.SplitOff(Math.Min(added, stack.stackCount)).Destroy(DestroyMode.Vanish);
                }
            }
        }
    }
}
