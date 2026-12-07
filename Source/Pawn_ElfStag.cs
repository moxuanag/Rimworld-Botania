using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 精灵 Boss：阿尔夫海姆之鹿（有角魔鹿）。敏捷型。
    ///
    /// ============ 三个技能（覆盖伤害 / 控制 / 增益 / 减益） ============
    ///   角冲     伤害 + 控制   直线冲锋，撞到的单位掉血并被推开
    ///   林间疾驰 增益         短时大幅加速 + 闪避，逼你等它停下
    ///   惊鹿回望 减益         范围砍命中/闪避/瞄准，让它的冲锋更难躲
    ///
    /// ============ 设计意图 ============
    /// 快、脆、贴脸打。三个技能串成一个循环：
    ///   疾驰冲上来 → 角冲撞飞你 → 你想反击，但被惊鹿回望砍了命中，打不中它。
    /// 破解方式：等它技能间隙（冷却期）集中输出，因为它的血量只有盖亚的三分之一。
    ///
    /// 与 Pawn_GaiaBoss 的关系：**不复用**。
    ///   GaiaBoss 有 3000 行、绑定了世界之魂/阶段护盾/破墙/召唤种子等专属逻辑，
    ///   抽基类风险远大于收益。这里独立实现，只复用 GaiaSkills 的静态几何与伤害工具。
    ///
    /// 状态机与 GaiaBoss 同构（这样玩家手感一致、代码也好读）：
    ///   Idle --(索敌成功)--> Warn --(预警结束)--> Act --(动画结束)--> Cooldown --> Idle
    /// </summary>
    public class Pawn_ElfStag : Pawn
    {
        // ---------------- 存档字段 ----------------
        /// <summary>当前索敌目标。</summary>
        private Thing currentTarget;
        private int nextTargetScanTick = -1;
        /// <summary>下一次放置爆炸法阵的时刻。</summary>
        private int nextRuneTick = -1;
        /// <summary>当前法阵倒计时结束时刻（期间站定不移动）。</summary>
        private int runeWarnUntil = -1;

        // ---------------- 常量 ----------------
        private int Now => Find.TickManager.TicksGame;

        /// <summary>交战距离（格）。1.5 格 = 近战攻击距离，鹿会一直贴到身边打。</summary>
        public const float EngageRange = 1.5f;

        /// <summary>当前索敌目标，供 JobGiver 读取。</summary>
        public Thing AITarget => currentTarget;

        /// <summary>是否正在等待法阵引爆（此时站定不移动）。</summary>
        public bool IsCastingRune => Now < runeWarnUntil;

        // ================= 生命周期 =================

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
        }

        protected override void Tick()
        {
            base.Tick();
            if (Dead || Map == null)
            {
                return;
            }
            TickCombat();
            TickRune();
        }

        // ================= 索敌与移动 =================

        private void TickCombat()
        {
            if (Now >= nextTargetScanTick)
            {
                nextTargetScanTick = Now + 30;
                currentTarget = FindNearestEnemy();
            }
        }

        /// <summary>
        /// 周期性在玩家当前位置放爆炸法阵：交给通用 GroundTelegraph 画倒计时/变色/旋转/淡出，
        /// 到点回调 <see cref="ExplodeRune"/>。
        /// </summary>
        private void TickRune()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            if (nextRuneTick < 0)
            {
                nextRuneTick = Now + StagRune.Interval;
                return;
            }
            if (Now < nextRuneTick)
            {
                return;
            }
            Thing target = currentTarget;
            if (target == null || target.Destroyed || !target.Spawned)
            {
                return;
            }
            nextRuneTick = Now + StagRune.Interval;
            SpawnRuneAt(map, target.Position);
        }

        /// <summary>在指定格放一座法阵（TickRune 和调试按钮共用）。</summary>
        private void SpawnRuneAt(Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map))
            {
                return;
            }
            GroundTelegraph.Add(map, cell, StagRune.WarnTicks,
                StagRune.RuneTexture, StagRune.DiameterCells,
                StagRune.StartColor, StagRune.EndColor, 1f,
                ExplodeRune, StagRune.WaterTicks, StagRune.WaterTexture);
            runeWarnUntil = Now + StagRune.WarnTicks;
        }

        /// <summary>法阵到点爆炸：35 点伤害、半径 3 格。签名匹配 Action&lt;Map, IntVec3&gt;。</summary>
        private void ExplodeRune(Map map, IntVec3 cell)
        {
            // ignoredThings 传自己：爆炸不该伤到放法阵的鹿。
            // 命名参数写法已用编译探针验证（ignoredThings 是第 24 个参数）。
            GenExplosion.DoExplosion(cell, map, StagRune.Radius, DamageDefOf.Bomb, this,
                (int)StagRune.Damage,
                ignoredThings: new List<Thing> { this });
        }

        // ================= 开发者调试按钮 =================

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            // 技能调试按钮只给开发者：必须同时开开发者模式和 god mode（与盖亚一致）。
            if (!Prefs.DevMode || !DebugSettings.godMode)
            {
                yield break;
            }

            yield return StagRuneGizmo();
        }

        /// <summary>调试按钮：点一下再点地图任意格，在该格放一座爆炸法阵。</summary>
        private Command_Target StagRuneGizmo()
        {
            Texture2D icon = ContentFinder<Texture2D>.Get("UI/Gaia/StagRune", false)
                ?? BaseContent.BadTex;
            Command_Target cmd = new Command_Target
            {
                defaultLabel = "Botania.StagRune.Label".Translate(),
                defaultDesc = "Botania.StagRune.Desc".Translate(),
                icon = icon,
                targetingParams = new TargetingParameters
                {
                    canTargetLocations = true,
                    canTargetPawns = false,
                    canTargetBuildings = false,
                    canTargetAnimals = false,
                    canTargetMechs = false,
                    canTargetSelf = false
                }
            };
            cmd.action = ti =>
            {
                if (ti.IsValid && Map != null)
                {
                    SpawnRuneAt(Map, ti.Cell);
                }
            };
            return cmd;
        }

        private Thing FindNearestEnemy()
        {
            Map map = Map;
            if (map == null)
            {
                return null;
            }
            List<Thing> candidates = map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget);
            Thing best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                Thing th = candidates[i];
                if (th == null || th == this || th.Destroyed || !th.Spawned)
                {
                    continue;
                }
                if (!IsEnemy(th))
                {
                    continue;
                }
                if (th is Pawn p && p.Downed)
                {
                    continue;
                }
                float d = th.Position.DistanceTo(Position);
                if (d > 60f)
                {
                    continue;
                }
                if (d < bestDist)
                {
                    bestDist = d;
                    best = th;
                }
            }
            return best;
        }

        private bool IsEnemy(Thing th)
        {
            if (th.Faction == null)
            {
                return false;
            }
            return th.Faction.HostileTo(Faction);
        }

        private int CountNearbyEnemies(float radius)
        {
            Map map = Map;
            if (map == null)
            {
                return 0;
            }
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            int count = 0;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed)
                {
                    continue;
                }
                if (p.Faction == null || !p.Faction.HostileTo(Faction))
                {
                    continue;
                }
                if (p.Position.DistanceTo(Position) <= radius)
                {
                    count++;
                }
            }
            return count;
        }

        // ================= 存档 =================

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref stagTalismanDropped, "stagTalismanDropped", false);
            Scribe_References.Look(ref currentTarget, "stagTarget");
            Scribe_Values.Look(ref nextTargetScanTick, "stagNextScan", -1);
            Scribe_Values.Look(ref runeWarnUntil, "stagRuneWarnUntil", -1);
        }

        // ---------------- 击杀掉落护符 ----------------

        /// <summary>
        /// 击杀时掉落一枚护符（阿尔夫海姆之鹿 → Botania_TalismanElf）。
        ///
        /// 为什么挂在 Kill 上而不是 Tick：Pawn 死亡后会被 Corpse 替换并离开地图，
        /// Tick 不再执行，写在 tick 里的掉落永远不会触发（盖亚 Boss 那边实测踩过）。
        /// </summary>
        private bool stagTalismanDropped;

        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            Map map = Map;
            IntVec3 pos = Position;
            bool already = stagTalismanDropped;
            stagTalismanDropped = true;
            base.Kill(dinfo, exactCulprit);
            if (!already)
            {
                BossTalismanDrop.SpawnOne(map, pos, "Botania_TalismanElf");
            }
        }

        
    }
}
