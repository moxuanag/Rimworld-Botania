using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 建造炮塔时画出它的攻击范围预览环。半径从炮管（<c>building.turretGunDef</c>）
    /// 的 <see cref="VerbProperties.range"/> 现读，所以射程改了环会自己跟着变，
    /// 不需要在 XML 里再写一遍数字。
    ///
    /// <para><b>为什么不直接用原版的 <c>PlaceWorker_ShowTurretRadius</c></b>：
    /// 原版（<c>PlaceWorker_ShowTurretRadius.cs</c>）找 Verb 的条件是
    /// <code>
    /// v.verbClass == typeof(Verb_Shoot) || typeof(Verb_Spray).IsAssignableFrom(v.verbClass)
    /// </code>
    /// 注意前半段是<b>精确相等</b>。Botania 的三个炮管用的都是
    /// <see cref="Botania.Verb_ManaTurretShot"/>（继承自 <c>Verb_Shoot</c>），
    /// <c>Verb_ManaTurretShot == typeof(Verb_Shoot)</c> 为 false，后半段
    /// <c>Verb_Spray.IsAssignableFrom(Verb_ManaTurretShot)</c> 也是 false，
    /// 于是 <c>Verbs.Find(...)</c> 返回 <c>null</c>，
    /// 下一行 <c>verbProperties.range</c> 直接 NullReferenceException。
    ///
    /// 也就是说：把原版那个 PlaceWorker 挂上去，不但不显示环，还会在建造时报错。
    /// 所以这里自己写一份，改用 <c>is</c> 判断（能认继承链），
    /// 并且对 null 做兜底，找不到 Verb 就静默不画。</para>
    /// </summary>
    public class PlaceWorker_TurretRadius : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing)
        {
            base.DrawGhost(def, center, rot, ghostCol, thing);

            VerbProperties verb = TurretVerbOf(def);
            if (verb == null)
            {
                return;
            }

            // 与建成后原版炮塔的死区一致。全图射程的外圈常在地图外。
            BotaniaOverlays.DrawRadiusRingSafe(center, verb.range);
            float minRange = verb.EffectiveMinRange(true);
            if (minRange > 0.1f && minRange < verb.range)
            {
                BotaniaOverlays.DrawRadiusRingSafe(center, minRange);
            }
        }

        /// <summary>从炮塔 Def 读出主武器的射程，读不到就返回 0。</summary>
        public static float TurretRangeOf(ThingDef def)
        {
            return TurretVerbOf(def)?.range ?? 0f;
        }

        /// <summary>
        /// <para>挑 Verb 的顺序：先找「远程射击类」（<c>Verb_Shoot</c> /
        /// <c>Verb_Spray</c> 及其子类），找不到再退一步取第一个 range &gt; 0 的 Verb。
        /// 退这一步是为了兼容将来可能换用别的 Verb 基类的炮管 ——
        /// 只要它写了 range，就还能画出圈来。</para>
        /// </summary>
        private static VerbProperties TurretVerbOf(ThingDef def)
        {
            ThingDef gunDef = def?.building?.turretGunDef;
            if (gunDef?.Verbs == null || gunDef.Verbs.Count == 0)
            {
                return null;
            }

            // 第一优先：远程射击类 Verb（含子类）。原版用的是精确相等，这里用 is 才认继承。
            for (int i = 0; i < gunDef.Verbs.Count; i++)
            {
                VerbProperties verb = gunDef.Verbs[i];
                if (verb?.verbClass == null)
                {
                    continue;
                }
                if (typeof(Verb_Shoot).IsAssignableFrom(verb.verbClass)
                    || typeof(Verb_Spray).IsAssignableFrom(verb.verbClass))
                {
                    if (verb.range > 0f)
                    {
                        return verb;
                    }
                }
            }

            // 第二优先：任何写了 range 的 Verb（兜底，保证换了 Verb 基类也还能显示）。
            for (int i = 0; i < gunDef.Verbs.Count; i++)
            {
                VerbProperties verb = gunDef.Verbs[i];
                if (verb != null && verb.range > 0f)
                {
                    return verb;
                }
            }

            return null;
        }
    }
}
