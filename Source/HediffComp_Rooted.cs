using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 通用定身组件：每 tick 停住脚步，到点自己结束。
    ///
    /// ============ 为什么不用 statFactors 压 MoveSpeed ============
    /// StatDef「MoveSpeed」的 minValue = 0.15（读 Data/Core/Defs/Stats_Pawns_General.xml 实测）。
    /// 写 0.02 会被引擎 clamp 到 0.15，目标仍能以 15% 速度移动 —— 那不是定身，只是减速。
    /// 原来的 Botania_WardenGrip 就是这么写的，等于没生效。
    ///
    /// ============ 为什么不用 capMods 压 Moving 到 0 ============
    /// RimWorld 把 Moving=0 判定为 incapacitated，目标直接倒地。
    /// 「定身」和「击倒」是两种不同的控制，不能混。
    ///
    /// ============ 为什么不用 HediffCompProperties_Disappears ============
    /// 本引擎里它的行为与预期不一致，HediffComp_GaiaRooted 的注释记录过
    /// 「不消失 → 永久定身」的实测事故。这里自己记 endTick，到点 RemoveHediff，
    /// 不依赖那个组件。
    ///
    /// 与 HediffComp_GaiaRooted 的区别：
    ///   那个绑死了根须特效（Botania_Mote_GaiaRoots）和持续伤害，只服务盖亚的缠绕。
    ///   这个不带特效、不带伤害，是纯粹的「不许动」，任何 Boss 都能用。
    /// </summary>
    public class HediffCompProperties_Rooted : HediffCompProperties
    {
        /// <summary>默认持续时长（tick）。</summary>
        public int durationTicks = 180;

        /// <summary>是否每 tick 强制停步。</summary>
        public bool stopPather = true;

        public HediffCompProperties_Rooted()
        {
            compClass = typeof(HediffComp_Rooted);
        }
    }

    public class HediffComp_Rooted : HediffComp
    {
        /// <summary>外部指定的持续时长（&gt;0 时覆盖 Def 里的 durationTicks）。</summary>
        public int overrideDurationTicks = -1;

        private int endTick = -1;

        private HediffCompProperties_Rooted Props => (HediffCompProperties_Rooted)props;

        /// <summary>外部指定定身时长（在 AddHediff 之后调用）。</summary>
        public void SetDuration(int ticks)
        {
            if (ticks > 0)
            {
                endTick = Find.TickManager.TicksGame + ticks;
            }
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            endTick = Find.TickManager.TicksGame + Props.durationTicks;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);

            Pawn pawn = parent?.pawn;
            if (pawn == null || pawn.Dead || pawn.Map == null)
            {
                return;
            }

            // 到点：自己结束，不靠 Disappears 组件
            if (endTick > 0 && Find.TickManager.TicksGame >= endTick)
            {
                pawn.health?.RemoveHediff(parent);
                return;
            }

            if (Props.stopPather)
            {
                pawn.pather?.StopDead();
            }
        }

        /// <summary>健康面板括号里显示剩余秒数。</summary>
        public override string CompLabelInBracketsExtra
        {
            get
            {
                if (endTick <= 0)
                {
                    return null;
                }
                int left = endTick - Find.TickManager.TicksGame;
                if (left <= 0)
                {
                    return null;
                }
                return "Botania.RootedBracket".Translate((left / 60f).ToString("0.0"));
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref endTick, "botaniaRootedEndTick", -1);
        }
    }
}
