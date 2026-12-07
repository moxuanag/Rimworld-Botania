using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>盖亚护符「主动护盾」的三态。</summary>
    public enum TimedShieldState
    {
        /// <summary>可激活。</summary>
        Ready = 0,

        /// <summary>护盾开着，剩余时间见 <see cref="CompTimedShield.TicksLeft"/>。</summary>
        Active = 1,

        /// <summary>冷却中，剩余时间见 <see cref="CompTimedShield.TicksLeft"/>。</summary>
        Cooling = 2
    }

    /// <summary>
    /// 「主动护盾」类装备的配置（盖亚护符用）。
    /// XML 字段名必须与这里的字段名逐字一致。
    ///
    /// **物品 Def 必须写 <c>&lt;tickerType&gt;Normal&lt;/tickerType&gt;</c>**，
    /// 否则 <c>CompTick</c> 不跑（Verse.Thing.cs:714-721 只在 Normal 分支调 <c>Tick()</c>）。
    /// </summary>
    public class CompProperties_TimedShield : CompProperties
    {
        /// <summary>护盾持续时间（tick）。60000 tick = 24 小时。</summary>
        public int durationTicks = 60000;

        /// <summary>冷却时间（tick）。60000 tick = 24 小时。</summary>
        public int cooldownTicks = 60000;

        /// <summary>Gizmo 上显示的名字。</summary>
        public string shieldLabel = "盖亚壁垒";

        /// <summary>
        /// 护盾气泡的最小 / 最大绘制直径（格）。
        /// 原版 <c>CompProperties_Shield</c> 有同样的两个字段，取值 <c>minDrawSize 2.5</c> /
        /// <c>maxDrawSize 2.8</c>（Data/Royalty/.../Apparel_Mech.xml 的 ShieldBubble 那段）。
        /// 本护盾无耐久，所以永远用 <see cref="maxDrawSize"/>。
        /// </summary>
        public float minDrawSize = 2.5f;

        /// <summary>护盾气泡的实际绘制直径（格）。本护盾恒用这个值。</summary>
        public float maxDrawSize = 2.8f;

        /// <summary>
        /// 存档键前缀。本引擎的存档把组件字段平铺在 Thing 节点下（没有按类分组），
        /// 所以键必须够独特，避免同一件东西上多个组件撞键（AGENTS.md §7）。
        /// </summary>
        public string saveKeyPrefix = "botaniaTimedShield";

        public CompProperties_TimedShield()
        {
            compClass = typeof(CompTimedShield);
        }

        public string StateSaveKey => saveKeyPrefix + "State";
        public string EndTickSaveKey => saveKeyPrefix + "StateEndTick";

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (durationTicks <= 0)
            {
                yield return "durationTicks must be greater than 0.";
            }
            if (cooldownTicks <= 0)
            {
                yield return "cooldownTicks must be greater than 0.";
            }
            if (saveKeyPrefix.NullOrEmpty())
            {
                yield return "saveKeyPrefix must not be empty (save fields are flat per Thing).";
            }
        }
    }

    /// <summary>
    /// 盖亚护符的「主动护盾」。
    ///
    /// <para><b>状态机</b>（时间全部用「绝对结束时刻」记，不用倒计时，见下方说明）</para>
    /// <code>
    /// Ready  --点 Gizmo-->      Active  (结束时刻 = now + durationTicks)
    /// Active --到结束时刻-->    Cooling (结束时刻 = now + cooldownTicks)
    /// Cooling--到结束时刻-->    Ready
    /// Active --卸下 / 丢失佩戴者--> Cooling（**立刻**转，冷却从这一刻重新计满）
    /// </code>
    ///
    /// <para><b>为什么冷却存成绝对刻而不是倒计时</b>：本引擎里 <c>CompTick</c> 只在物品
    /// 位于「会 tick 的持有者」下才跑（Verse.Thing.cs:700-775 的 <c>DoTick</c> 递归，
    /// 经 <c>ThingOwner.DoTick</c> → <c>at.DoTick()</c>，_dev/_decomp/ilspy/_ThingOwner.cs:106-121）。
    /// 存绝对刻的话，即使物品躺在地上/箱子里不 tick，冷却照样按游戏时间推进，
    /// 不会出现「脱下放仓库 → 冷却暂停」的漏洞。</para>
    ///
    /// <para><b>怎么防住「戴 1 秒 → 摘 → 再戴」刷冷却</b>（三处，缺一不可）：</para>
    /// <list type="number">
    /// <item><see cref="Notify_Unequipped"/>：一旦摘下来，Active 立刻转 Cooling，并把结束时刻重置为
    /// <c>now + cooldownTicks</c>（<b>不是</b>沿用原来的到期时刻）。也就是说「戴 1 秒再摘」拿不到任何好处，
    /// 冷却从头开始满额计。</item>
    /// <item><see cref="CompTick"/> 里的「佩戴者丢失」兜底：状态是 Active 但
    /// <see cref="Wearer"/> 为 null（未走 Notify_Unequipped 的极端路径，如被直接销毁/掉在地上），
    /// 同样转 Cooling 并重置结束时刻。判断在 <c>stateEndTick</c> 到期判断之前。</item>
    /// <item><see cref="CompGetWornGizmosExtra"/> 只在 <see cref="State"/> 为 Ready 时才允许点击，
    /// Active / Cooling 一律 <c>Disabled = true</c>；因此「再戴」时看到的是冷却中的按钮，
    /// 点不动，也就没有第二次激活。</item>
    /// </list>
    ///
    /// <para><b>拦截子弹：走的是伤害入口，不是 <c>CompAllowVerbCast</c></b></para>
    /// <para><c>CompAllowVerbCast</c> 的语义是「本组件允不允许佩戴者施放某个 verb」，
    /// 调用链是 <c>Verb.FirstApparelPreventingShooting()</c> →
    /// <c>apparel.AllowVerbCast(verb)</c> → 各 comp 的 <c>CompAllowVerbCast</c>
    /// （_dev/_decomp/ilspy/Verse.Verb.cs:735-751、_dev/_decomp/ilspy/_Apparel.cs:276-287）。
    /// 它是「禁止佩戴者开火」的开关（原版盾带正是靠它让穿戴者不能射击，CompShield.cs:325-332），
    /// **和「拦不拦外面射进来的子弹」无关**，所以本组件不重写它。</para>
    ///
    /// <para>真正的「外部子弹被挡掉」入口是伤害管线：
    /// <c>Pawn.PreApplyDamage</c>（_dev/_decomp/ilspy/_Pawn.cs:1919-1931）→
    /// <c>Pawn_HealthTracker.PreApplyDamage</c>：遍历 <c>wornApparel</c> 调
    /// <c>CheckPreAbsorbDamage(dinfo)</c>，一旦返回 true 就 <c>absorbed = true</c> 并直接 return
    /// （_dev/_decomp/ilspy/Pawn_HealthTracker.cs:351-366）。<c>CheckPreAbsorbDamage</c> 内部
    /// 逐个 comp 调 <c>PostPreApplyDamage(ref dinfo, out absorbed)</c>（_dev/_decomp/ilspy/_Apparel.cs:262-274）。
    /// 本组件重写的方法就是 <see cref="PostPreApplyDamage"/>，与原版 <c>CompShield</c> 同一个钩子
    /// （CompShield.cs:210-235）。</para>
    ///
    /// <para>「佩戴者自己射出去的子弹不受影响」在同一个方法里判：
    /// <c>dinfo.Instigator == Wearer</c> 时直接放行（子弹的 instigator 是开火者的
    /// <c>launcher</c>，见 _dev/_decomp/RimWorld.Bullet.cs:23-26 构造 <c>DamageInfo</c> 时把
    /// <c>launcher</c> 当 instigator 传进去）。</para>
    ///
    /// <para><b>无耐久</b>：不扣任何 energy、不限次数，只受 duration / cooldown 两个时间参数约束。</para>
    /// </summary>
    public class CompTimedShield : ThingComp
    {
        private TimedShieldState state = TimedShieldState.Ready;

        /// <summary>当前状态的结束时刻（TicksGame）。Ready 时无意义。</summary>
        private int stateEndTick;

        public CompProperties_TimedShield Props => (CompProperties_TimedShield)props;

        public TimedShieldState State => state;

        /// <summary>当前佩戴者；没在身上返回 null（护甲走 apparel tracker，武器走 equipment tracker）。</summary>
        public Pawn Wearer => EquipUtil.GetHolder(parent);

        /// <summary>护盾正在生效 = Active 且没到期、且还戴在人身上。</summary>
        public bool ShieldActive
        {
            get
            {
                if (state != TimedShieldState.Active)
                {
                    return false;
                }
                if (Find.TickManager.TicksGame >= stateEndTick)
                {
                    return false;
                }
                return Wearer != null;
            }
        }

        /// <summary>当前状态还剩多少 tick（Ready 返回 0）。</summary>
        public int TicksLeft
        {
            get
            {
                if (state == TimedShieldState.Ready)
                {
                    return 0;
                }
                int left = stateEndTick - Find.TickManager.TicksGame;
                return left > 0 ? left : 0;
            }
        }

        public override void CompTick()
        {
            base.CompTick();

            // ① 先处理「Active 但人已经不在了」的兜底：必须排在到期判断之前，
            //    否则「戴 1 秒 → 摘 → 再戴」在极端路径下可能漏掉一次转冷却。
            if (state == TimedShieldState.Active && Wearer == null)
            {
                EnterCooling();
                return;
            }

            if (state == TimedShieldState.Ready)
            {
                return;
            }

            // ② 到点推进：Active → Cooling → Ready。只用 TicksGame，不叠 IsHashIntervalTick。
            int now = Find.TickManager.TicksGame;
            if (now < stateEndTick)
            {
                return;
            }
            if (state == TimedShieldState.Active)
            {
                EnterCooling();
            }
            else if (state == TimedShieldState.Cooling)
            {
                state = TimedShieldState.Ready;
                stateEndTick = 0;
            }
        }

        /// <summary>
        /// 摘下装备：护盾立刻结束、**冷却从头开始满额计**（防「戴 1 秒 → 摘 → 再戴」）。
        /// Apparel / ThingWithComps 会把这一路转发给每个 comp：
        /// ThingWithComps.cs:851-858（Notify_Unequipped 遍历 comps），
        /// Pawn_ApparelTracker.Notify_ApparelRemoved → apparel.Notify_Unequipped(pawn)
        /// （_dev/_decomp/ilspy/_Pawn_ApparelTracker.cs:784-800）。
        /// </summary>
        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            if (state == TimedShieldState.Active)
            {
                EnterCooling();
            }
        }

        private void EnterCooling()
        {
            int cooldown = Props.cooldownTicks > 0 ? Props.cooldownTicks : 60000;
            state = TimedShieldState.Cooling;
            stateEndTick = Find.TickManager.TicksGame + cooldown;
        }

        private void Activate()
        {
            if (state != TimedShieldState.Ready)
            {
                return;
            }
            int duration = Props.durationTicks > 0 ? Props.durationTicks : 60000;
            state = TimedShieldState.Active;
            stateEndTick = Find.TickManager.TicksGame + duration;
        }

        // ---------------------------------------------------------------- 拦截

        /// <summary>
        /// 挡掉外面射进来的子弹 / 爆炸破片；佩戴者自己打出去的不受影响。
        /// 钩子来源见类注释：Pawn_HealthTracker.cs:351-366 → _Apparel.cs:262-274。
        /// 生效条件照原版 CompShield 的判据（CompShield.cs:217-234）：
        /// <c>DamageDef.ignoreShields</c> 为 false、且伤害是远程或爆炸
        /// （<c>DamageDef.ignoreShields</c> 定义见 Verse.DamageDef.cs:89，
        /// <c>isRanged</c> / <c>isExplosive</c> 见 Verse.DamageDef.cs:25、99）。
        /// </summary>
        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;

            if (state != TimedShieldState.Active)
            {
                return;
            }

            Pawn wearer = Wearer;
            if (wearer == null)
            {
                return;
            }

            if (dinfo.Def == null || dinfo.Def.ignoreShields)
            {
                return;
            }
            if (!dinfo.Def.isRanged && !dinfo.Def.isExplosive)
            {
                return;
            }

            // 佩戴者自己射出去的**子弹**：放行，护盾只挡外部来袭，不挡自己的火力。
            // 子弹的 instigator 就是 launcher（RimWorld.Bullet.cs:23-26）。
            //
            // 只对 isRanged 放行、**不**对 isExplosive 放行：
            // 自己扔的手雷在自己脚下炸开时 instigator 也是自己，但那是自伤，
            // 主人要的是「护盾只抵挡外部子弹」，不是「免疫自己的爆炸物」。
            Thing instigator = dinfo.Instigator;
            if (dinfo.Def.isRanged && (instigator == wearer || instigator == parent))
            {
                return;
            }

            absorbed = true;
        }

        // ---------------------------------------------------------------- 绘制（护盾气泡）

        /// <summary>
        /// 原版护盾气泡的材质：<c>Other/ShieldBubble</c>，Transparent 着色器。
        /// 路径与着色器照抄原版 <c>CompShield</c>（_dev/_decomp/ilspy/CompShield.cs:29）：
        /// <c>MaterialPool.MatFrom("Other/ShieldBubble", ShaderDatabase.Transparent)</c>。
        /// 没有这张图就整个不画（<see cref="BubbleMat"/> 为 null 时 Draw 直接 return）。
        /// </summary>
        private static Material bubbleMat;

        private static Material BubbleMat
        {
            get
            {
                if (bubbleMat == null)
                {
                    // ContentFinder 找不到时 MatFrom 会返回 null 并刷一条红字，
                    // 所以先安静探测一次，确认存在再建材质。
                    if (ContentFinder<Texture2D>.Get("Other/ShieldBubble", false) == null)
                    {
                        return null;
                    }
                    bubbleMat = MaterialPool.MatFrom("Other/ShieldBubble", ShaderDatabase.Transparent);
                }
                return bubbleMat;
            }
        }

        /// <summary>护盾开着时，画在原版护盾腰带同一个位置。</summary>
        public override void CompDrawWornExtras()
        {
            base.CompDrawWornExtras();
            DrawBubble();
        }

        /// <summary>物品掉在地上被选中时也画（与原版 CompShield 的双出口一致）。</summary>
        public override void PostDraw()
        {
            base.PostDraw();
            DrawBubble();
        }

        /// <summary>
        /// 画护盾气泡。几何与朝向完全照原版 <c>CompShield.Draw()</c>
        /// （_dev/_decomp/ilspy/CompShield.cs:303-322）：
        /// <list type="bullet">
        /// <item>位置 = <c>PawnOwner.Drawer.DrawPos</c>（角色绘制原点）；</item>
        /// <item>尺寸 = <c>Lerp(minDrawSize, maxDrawSize, energy)</c>。本护盾**无耐久**，
        ///       所以 energy 恒取 1，即永远用 maxDrawSize；</item>
        /// <item>平面尺寸 <c>(size, 1f, size)</c>，绕 Y 轴按角色朝向转，网格用 <c>MeshPool.plane10</c>。</item>
        /// </list>
        /// </summary>
        private void DrawBubble()
        {
            if (state != TimedShieldState.Active)
            {
                return;
            }

            Pawn wearer = Wearer;
            if (wearer == null || !wearer.Spawned || wearer.Dead)
            {
                return;
            }
            if (wearer.Drawer == null)
            {
                return;
            }
            Material mat = BubbleMat;
            if (mat == null)
            {
                return;
            }

            Vector3 drawPos = wearer.Drawer.DrawPos;
            // 原版把气泡抬到躯干高度（TrueCenter 的 y），否则会贴在地面。
            drawPos.y = wearer.TrueCenter().y;

            float size = Props.maxDrawSize;
            float angle = wearer.Rotation.AsAngle;
            Vector3 scale = new Vector3(size, 1f, size);
            Matrix4x4 matrix = default(Matrix4x4);
            matrix.SetTRS(drawPos, Quaternion.AngleAxis(angle, Vector3.up), scale);
            Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
        }

        // ---------------------------------------------------------------- 存档

        public override void PostExposeData()
        {
            base.PostExposeData();
            int stateInt = (int)state;
            int endTick = stateEndTick;
            Scribe_Values.Look(ref stateInt, Props.StateSaveKey, 0);
            Scribe_Values.Look(ref endTick, Props.EndTickSaveKey, 0);
            // 存档里若是脏值（改过枚举、手改过存档），夹回合法范围，否则 CompTick 会永远推进不了。
            if (stateInt < (int)TimedShieldState.Ready || stateInt > (int)TimedShieldState.Cooling)
            {
                stateInt = (int)TimedShieldState.Ready;
                endTick = 0;
            }
            state = (TimedShieldState)stateInt;
            stateEndTick = endTick;
        }

        // ---------------------------------------------------------------- Gizmo

        /// <summary>
        /// 佩戴时的 Gizmo 出口。原版护甲走的是
        /// <c>Pawn_ApparelTracker.GetGizmos</c> → <c>apparel.GetWornGizmos()</c> →
        /// 各 comp 的 <c>CompGetWornGizmosExtra()</c>
        /// （_dev/_decomp/ilspy/_Pawn_ApparelTracker.cs:743-752、_Apparel.cs:289-300），
        /// 再由 <c>Pawn.GetGizmos</c> 收进小人身上的按钮栏（_dev/_decomp/ilspy/_Pawn.cs:3528-3534）。
        /// </summary>
        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }
            if (Wearer == null)
            {
                yield break;
            }
            yield return MakeShieldGizmo();
        }

        /// <summary>
        /// 物品自身被选中时的出口（<c>ThingWithComps.GetGizmos</c> → 各 comp 的
        /// <c>CompGetGizmosExtra</c>，_dev/_decomp/ilspy/ThingWithComps.cs:536-548）。
        /// 只在「正被佩戴」时给按钮，避免放在地上也能提前激活。
        /// </summary>
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            if (Wearer == null)
            {
                yield break;
            }
            yield return MakeShieldGizmo();
        }

        private Gizmo MakeShieldGizmo()
        {
            Command_Action cmd = new Command_Action
            {
                defaultLabel = Props.shieldLabel,
                action = Activate
            };

            // 图标：ContentFinder.Get(path, false) 找不到时返回 null（不抛异常、不刷红字），
            // 所以按顺序试，全都没有才留空（AGENTS.md 踩坑 10：Command 的 icon 默认为 null，
            // 不给就是个空白方块，所以优先用原版确实存在的贴图兜底）。
            cmd.icon = ShieldIcon();

            switch (state)
            {
                case TimedShieldState.Ready:
                    cmd.defaultDesc = "Botania.TimedShieldReadyDesc".Translate();
                    break;

                case TimedShieldState.Active:
                    cmd.Disabled = true;
                    cmd.disabledReason = "Botania.TimedShieldActiveReason".Translate();
                    cmd.defaultDesc = "Botania.TimedShieldActiveDesc".Translate(TicksLeft.ToStringTicksToPeriod());
                    break;

                default:
                    cmd.Disabled = true;
                    cmd.disabledReason = "Botania.TimedShieldCoolingReason".Translate();
                    cmd.defaultDesc = "Botania.TimedShieldCoolingDesc".Translate(TicksLeft.ToStringTicksToPeriod());
                    break;
            }

            return cmd;
        }

        /// <summary>
        /// 护盾图标：按「原版确实存在的路径」依次尝试。
        /// 实测原版 <c>Assets.zip</c> 里没有 <c>UI/Commands/ShieldBelt</c>
        /// （用 zipfile 列 <c>Resources/Textures/UI/Commands/</c> 共 84 项，无此项），
        /// 所以先试它、再退回确定存在的 <c>UI/Commands/Attack</c>。
        /// 全部拿不到就返回 null（Gizmo 不设 icon，不崩）。
        /// </summary>
        private static Texture2D ShieldIcon()
        {
            Texture2D tex = ContentFinder<Texture2D>.Get("UI/Commands/ShieldBelt", false);
            if (tex != null)
            {
                return tex;
            }
            tex = ContentFinder<Texture2D>.Get("UI/Commands/Attack", false);
            if (tex != null)
            {
                return tex;
            }
            return null;
        }
    }
}
