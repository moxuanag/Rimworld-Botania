using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力弹的发射逻辑：开火前先扣 50 魔力。
    /// 扣不出来就不开火（并把原因提示给玩家），而不是打出一发空气弹。
    /// </summary>
    public class Verb_ManaBolt : Verb_Shoot
    {
        private const int WarnIntervalTicks = 180;

        private int lastWarnTick = -99999;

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
        /// 魔力不足时把整把武器的远程 verb 判为「不可用」。
        ///
        /// 为什么必须在这一层拦（而不是只在 TryCastShot 里返回 false）：
        ///   狩猎/战斗的 JobDriver 会反复调 TryCastShot，失败就当成「这一发没打出去」继续重试；
        ///   于是每 WarnIntervalTicks 就弹一次提示，玩家看到的是左上角刷屏。
        ///   而 Verse/Verb.cs:437 Available() 是「这把武器现在能不能用」的总闸门：
        ///     · Verse/Pawn.cs:2937 equipment.PrimaryEq.PrimaryVerb.Available() 决定小人是否进入远程战斗状态；
        ///     · Verb_LaunchProjectile.cs:245 / Verb_SpewFire.cs:37 也都先查 base.Available()。
        ///   返回 false 后小人不会尝试开火，狩猎会直接判定武器打不了。
        ///
        /// 不影响近战：ThingDef.tools（法杖的 shaft，钝击 7）由引擎自动生成 Verb_MeleeAttack，
        ///   与 verbs 是两套独立逻辑，Available() 只管远程那一个。
        ///   所以魔力耗尽时小人仍会拿法杖当钝器砸（敌人贴近时）。
        ///
        /// 原版同类写法参考：Available() 里 verbProps.consumeFuelPerShot > 0 时查 CompRefuelable.Fuel。
        /// </summary>
        public override bool Available()
        {
            if (!base.Available())
            {
                return false;
            }
            CompManaWeapon weapon = FindWeapon();
            if (weapon == null)
            {
                // 不是以法杖形态使用，交给原版判断
                return true;
            }
            // 一发都打不出去就不算「可用」。提示改由检视面板显示（CompManaWeapon.CompInspectStringExtra），
            // 不再每次开火弹窗——那样狩猎时会刷屏。
            return weapon.Mana >= weapon.Props.manaPerShot;
        }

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
                // 正常路径下 Available() 已经拦住了「魔力不够」，走不到这里。
                // 保留这个分支只作为兜底（例如 Available() 之后、真正开火之前魔力被别的东西抽走），
                // 此时静默返回 false，不弹窗——提示统一由检视面板给出。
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
