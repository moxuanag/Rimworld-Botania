using RimWorld;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>
    /// 魔力弹的发射逻辑：开火前先扣 50 魔力。
    /// 扣不出来就不开火（并把原因提示给玩家），而不是打出一发空气弹。
    /// </summary>
    public class Verb_ManaBolt : Verb_Shoot
    {
        private const int WarnIntervalTicks = 180;

        /// <summary>
        /// 精灵护符专用的高伤弹丸 Def。
        /// 基础弹丸 <c>Botania_ManaBolt</c> 的 <c>damageAmountBase = 11</c>
        /// （<c>Defs/ThingDefs_Items/Weapons_Botania.xml:165</c>），
        /// ×1.5 = 16.5，取整 **17**。除伤害外其余字段（damageDef / stoppingPower / speed / 贴图）
        /// 与基础弹丸逐项相同，手感不变。
        /// </summary>
        private const string ElfProjectileDefName = "Botania_ManaBoltElf";

        /// <summary>基础魔力弹的 defName。只有它才吃精灵护符的伤害加成。</summary>
        private const string BaseManaBoltDefName = "Botania_ManaBolt";

        private int lastWarnTick = -99999;

        /// <summary>持有者身上是否戴着精灵护符。每次现查，不缓存（护符戴/摘没有回调派发给武器）。</summary>
        private bool HasElfTalisman => TalismanUtil.WearsElfTalisman(CasterPawn);

        /// <summary>
        /// 精灵护符让持有者的法杖射得更远。
        ///
        /// 覆盖链（自下而上，已核对反编译源码）：
        ///   Verse.Verb.EffectiveRange          → verbProps.AdjustedRange(this, Caster)   （Verb.cs:207）
        ///   Verse.Verb_LaunchProjectile        → base × RangedWeapon_RangeMultiplier
        ///   Verse.Verb_ManaBolt（本类）         → base × 1.5（戴精灵护符时）
        /// 本类的 base 已经是「武器射程 × 射程倍率 stat」，所以这里只叠护符乘数，
        /// 不会漏掉原版的 stat 计算，也不会重复叠加。
        ///
        /// 注意 <c>AdjustedRange</c> 内部**不读** <c>EffectiveRange</c>（它读 rangeStat / range 字段，
        /// 见 VerbProperties.cs 的 AdjustedRange 实现），所以这里没有无限递归的风险。
        /// </summary>
        public override float EffectiveRange
        {
            get
            {
                float range = base.EffectiveRange;
                return HasElfTalisman ? range * TalismanUtil.ElfRangeFactor : range;
            }
        }

        /// <summary>
        /// 精灵护符让持有者的法杖起手更快（前摇 ×0.7）。
        ///
        /// 同样叠在 base 上：Verb_LaunchProjectile.WarmupTime 先乘
        /// <c>RangedWeapon_WarmupMultiplier</c>，本类再乘护符系数。
        /// 前摇真正生效的地方是 <c>Verb.TryStartCastOn</c>（Verb.cs:357）：
        /// <c>(WarmupTime × AimingDelayFactor).SecondsToTicks()</c>，
        /// 而它读的就是这个虚属性，所以覆盖后立刻生效，不需要另外改状态机。
        /// </summary>
        public override float WarmupTime
        {
            get
            {
                float t = base.WarmupTime;
                return HasElfTalisman ? t * TalismanUtil.ElfWarmupFactor : t;
            }
        }

        /// <summary>
        /// 实际发射的弹丸（伤害 ×1.5 的实现处）。
        ///
        /// 实现方式：覆盖父类的虚属性 <c>Verb_LaunchProjectile.Projectile</c>。
        /// 依据（反编译 Assembly-CSharp.dll，文件 <c>Verse.Verb_LaunchProjectile.cs</c>）：
        ///
        /// 1. 该属性在 <c>Verse.Verb_LaunchProjectile.cs:16</c> 声明为
        ///    <c>public virtual ThingDef Projectile { get; }</c>，是引擎预留的扩展点。
        /// 2. 它就是 <c>Verb_LaunchProjectile.TryCastShot()</c> 里取弹丸的**唯一入口**：
        ///    <c>ThingDef projectile = Projectile;</c>（<c>Verse.Verb_LaunchProjectile.cs:75</c>）。
        ///    该文件里另一处 <c>= Projectile;</c> 在 <c>HighlightFieldRadiusAroundTarget</c>
        ///    （:220），只影响爆炸半径预览，与开火无关。
        ///    所以只要这个属性返回精灵弹，<c>GenSpawn.Spawn(projectile, ...)</c> 生成的就是精灵弹。
        /// 3. 覆盖属性**完全不读写 Def 上的共享 <c>VerbProperties</c> 对象**，
        ///    因此不存在「同 Def 多实例 / 多人同时开火会互相干扰」的问题，
        ///    也不需要论证 <c>TryCastShot</c> 是否能在同一帧内闭合。
        ///
        /// 这条路径同样不需要额外处理连发：<c>ShotsPerBurst</c> 每次开火都会重新读取本属性，
        /// 所以 2 连发的两发都会用精灵弹，前提是护符一直戴着（每次现查，见 <see cref="HasElfTalisman"/>）。
        /// </summary>
        public override ThingDef Projectile => ResolveProjectile();

        /// <summary>
        /// 选弹丸：戴精灵护符时把当前弹丸换成「同款的高伤版」。
        ///
        /// 为什么不改 <c>ProjectileProperties.damageAmountBase</c>：
        /// 那是 **private 字段**（<c>Verse.ProjectileProperties</c>），没有 setter，
        /// 只能靠 <c>GetDamageAmount(Thing, StringBuilder)</c> 读。所以「伤害 ×1.5」只能靠换一个
        /// 伤害更高的弹丸 Def 实现，而不是在运行时改数值。
        ///
        /// <para><b>对全部法杖生效（主人 2026-12-07 定）</b></para>
        /// 三把法杖用的是三个不同的弹丸，各自有一个「精灵版」：
        /// <list type="bullet">
        /// <item>森林法杖 <c>Botania_ManaBolt</c> → <c>Botania_ManaBoltElf</c>（11 → 17）</item>
        /// <item>狙击法杖 <c>Botania_ManaLance</c> → <c>Botania_ManaLanceElf</c>（21 → 32）</item>
        /// <item>霰弹法杖 <c>Botania_ManaBlast</c> → <c>Botania_ManaBlastElf</c>（9 → 14）</item>
        /// </list>
        /// 找不到对应精灵版时**退回原弹丸**，不会打出空弹。
        /// 不在映射表里的弹丸原样返回（将来加新法杖时，没配精灵版就不吃加成，不会出错）。
        /// </summary>
        private ThingDef ResolveProjectile()
        {
            // 取 base（= 父类的 Projectile 属性）而不是绕过它直接读 Def 上的原始弹丸字段：
            // 父类实现会先照顾 CompChangeableProjectile（装填式武器）的情况
            // （Verse.Verb_LaunchProjectile.cs:16-27）。法杖身上没有那个组件，两种写法结果相同，
            // 但读 base 能保证将来给别的武器复用本 Verb 时行为仍然正确。
            ThingDef baseProj = base.Projectile;
            if (!HasElfTalisman || baseProj == null)
            {
                return baseProj;
            }

            string elfName = ElfVariantOf(baseProj.defName);
            if (elfName == null)
            {
                return baseProj;
            }
            ThingDef elf = DefDatabase<ThingDef>.GetNamedSilentFail(elfName);
            return elf ?? baseProj;
        }

        /// <summary>
        /// 原弹丸 defName → 对应的精灵版 defName。不在表里返回 null。
        /// </summary>
        private static string ElfVariantOf(string baseDefName)
        {
            switch (baseDefName)
            {
                case "Botania_ManaBolt":
                    return "Botania_ManaBoltElf";
                case "Botania_ManaLance":
                    return "Botania_ManaLanceElf";
                case "Botania_ManaBlast":
                    return "Botania_ManaBlastElf";
                default:
                    return null;
            }
        }

        /// <summary>
        /// 点得太远时原版是静默丢弃，玩家只会觉得"没反应"。
        /// 这里给一条明确提示，和技能那边的"超出施法范围"保持一致。
        /// </summary>
        public override void OrderForceTarget(LocalTargetInfo target)
        {
            Pawn caster = CasterPawn;
            if (caster == null || !target.IsValid)
            {
                base.OrderForceTarget(target);
                return;
            }
            if (!CanHitTargetFrom(caster.Position, target))
            {
                if (Find.TickManager != null && Find.TickManager.TicksGame - lastWarnTick > WarnIntervalTicks)
                {
                    lastWarnTick = Find.TickManager.TicksGame;
                    Messages.Message(
                        "Botania.BoltOutOfRange".Translate(EffectiveRange.ToString("F0")),
                        MessageTypeDefOf.RejectInput, false);
                }
                return;
            }
            base.OrderForceTarget(target);
        }

        /// <summary>
        /// [T13] 这里**不能**用「魔力不够就让 Available() 返回 false」来实现「不再重试」。
        ///
        /// 踩过的坑（栈溢出 0xc00000fd，狩猎时必崩）：
        ///   JobDriver_Hunt 的 toil 顺序里有一对循环——
        ///     gotoCastPos = Toils_Combat.GotoCastPosition(...)         （JobDriver_Hunt.cs:87）
        ///     ...
        ///     Toils_Jump.JumpIfTargetNotHittable(TargetIndex.A, gotoCastPos)  （:99）
        ///   JumpIfTargetNotHittable 的判定是
        ///     `curJob.verbToUse == null || !IsStillUsableBy(actor) || !CanHitTarget(target)`
        ///     （Toils_Jump.cs:57-66），而 Verb.IsStillUsableBy 第一行就是 `if (!Available()) return false;`
        ///     （Verse/Verb.cs:263-266）。
        ///   于是 Available() 恒 false 时，这个 toil 每次都判定「打不到」→ JumpToToil 跳回 gotoCastPos；
        ///   而 Toils_Jump 生成的 toil 是 Instant 完成模式，TryActuallyStartNextToil 结尾会
        ///   同步递归调用 ReadyForNextToil（Verse/JobDriver.cs:565-568），
        ///   所以跳转不是下一帧重来，而是在**同一个调用栈里**一层层压下去，直到栈耗尽。
        ///
        /// 所以 Available() 保持原版语义（= base.Available()，只看燃料/装备角色限制）。
        /// 「魔力不够时不反复开火」改由 TryCastShot 返回 false 实现——那条路径不会递归：
        ///   TryCastNextBurstShot 在 TryCastShot 失败时把 burstShotsLeft 置 0 并回到 Idle
        ///   （Verse/Verb.cs:517-520），狩猎随后按 FailOn(5000 tick) 超时结束。
        /// 提示也不再弹窗（见下），因此不会刷屏。
        /// </summary>
        public override bool Available()
        {
            // [T13] 递归守卫：万一别的路径造成重入，这里挡住而不是让进程崩掉。
            if (availableDepth > 4)
            {
                Log.ErrorOnce("[Botania] Verb_ManaBolt.Available() 递归深度异常，已强制返回 true。请把这条日志发给作者。",
                    GetType().GetHashCode() ^ 0x5B17);
                return true;
            }
            availableDepth++;
            try
            {
                return base.Available();
            }
            finally
            {
                availableDepth--;
            }
        }

        private int availableDepth;

        protected override bool TryCastShot()
        {
            CompManaWeapon weapon = FindWeapon();
            if (weapon == null)
            {
                // 不是以法杖形态使用（比如 NPC 或其他情况），走原版逻辑
                return base.TryCastShot();
            }

            float cost = weapon.Props.manaPerShot;
            if (!weapon.TrySpend(cost))
            {
                // [T13] 魔力不够这一发：返回 false 让本次射击失败，并**结束当前工作**。
                //
                // 为什么必须结束工作，而不能只返回 false：
                //   狩猎/战斗的 toil 会在 TryCastShot 失败后继续循环重试，直到 JobDriver_Hunt
                //   的 FailOn(TicksGame > jobStartTick + 5000)（:87/:100）超时为止——
                //   那期间小人站着不动、每 0.5 秒试一次，白耗 5 秒。
                //   直接结束工作，小人立刻去做别的事。
                //
                // 为什么用 EndCurrentJob 而不是别的：
                //   Toils_Combat.TrySetJobToUseAttackVerb（Toils_Combat.cs:9-24）里
                //   「拿不到 verb」的既有写法就是 actor.jobs.EndCurrentJob(JobCondition.Incompletable)，
                //   这里沿用同一语义（打不了 → 这个工作做不下去）。
                //   注意：这条路径**不经过** JumpIfTargetNotHittable 的 toil 跳转，
                //   所以不会触发 Toils_Jump + Instant toil 的递归栈溢出（见 Available() 的注释）。
                Pawn caster = CasterPawn;
                if (caster != null && caster.jobs != null && caster.CurJob != null)
                {
                    // [T14] 狩猎 + 未征召 + 网络覆盖内有一格可去 → 转去充能，而不是单纯放弃。
                    // 充能工作会占住小人，避免「领任务→放弃→再领」的每 tick 抖动
                    // （工作分配器不看魔力，见 JobDriver_RechargeWand 的类注释）。
                    // 征召模式下这里返回 false，保持原行为：小人改用近战砸。
                    if (JobDriver_RechargeWand.ShouldRechargeInsteadOfGivingUp(caster, weapon))
                    {
                        IntVec3 cell = JobDriver_RechargeWand.FindClosestRechargeCell(caster, weapon);
                        if (cell.IsValid)
                        {
                            Job recharge = JobMaker.MakeJob(BotaniaJobDefOf.Botania_RechargeWand, cell);
                            caster.jobs.StartJob(
                                recharge,
                                JobCondition.InterruptForced,
                                null,
                                resumeCurJobAfterwards: false,
                                cancelBusyStances: true,
                                null,
                                null,
                                fromQueue: false,
                                canReturnCurJobToPool: false,
                                keepCarryingThingOverride: null,
                                continueSleeping: false,
                                addToJobsThisTick: false);
                            BotaniaDebug.Log($"[Botania] {caster.LabelShort} 法杖没魔，转去 {cell} 充能");
                            return false;
                        }
                    }
                    caster.jobs.EndCurrentJob(JobCondition.Incompletable);
                }
                return false;
            }

            bool fired = base.TryCastShot();
            if (!fired)
            {
                // 没真正打出去就把魔力退回去，避免白扣
                weapon.AddMana(cost);
            }
            return fired;
        }

        private CompManaWeapon FindWeapon()
        {
            Pawn pawn = CasterPawn;
            if (pawn == null || pawn.equipment == null)
            {
                return null;
            }
            ThingWithComps primary = pawn.equipment.Primary;
            if (primary == null)
            {
                return null;
            }
            return primary.GetComp<CompManaWeapon>();
        }
    }
}
