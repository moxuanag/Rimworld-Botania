using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Botania
{
    /// <summary>无阵营的测试靶。伤害只跳字，位移由命中的技能自己处理。</summary>
    public class Pawn_TrainingDummy : Pawn
    {
        private int textColumn;

        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            // 1.7 的伤口、倒地与死亡早于 PostApplyDamage。在生成伤口前吸收，
            // 不走普通 Pawn 的受击通知、反击或阵营关系变化。
            absorbed = true;
            if (!Spawned || !dinfo.Def.harmsHealth || dinfo.Amount <= 0f)
            {
                return;
            }

            // 连射时错开相邻数字。显示零甲入射伤害，不依赖开发者开关和游戏时钟。
            Vector3 pos = DrawPos + BossSkillFx.BodyOffset(this);
            pos.x += (textColumn - 1) * 0.32f;
            textColumn = (textColumn + 1) % 3;
            MoteMaker.ThrowText(pos, Map, dinfo.Amount.ToString("0.##"), Color.white, 1f);
        }

        // 直接施加致死状态、强制倒地等操作可以绕过 TakeDamage。
        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null) => ResetHealth();
        public override void Notify_Downed() => ResetHealth();

        private void ResetHealth()
        {
            health.forceDowned = false;
            health.Reset();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            // 关闭开发者模式后也可以清理测试靶，不产生尸体或掉落物。
            yield return new Command_Action
            {
                defaultLabel = "Botania.TrainingDummy.Remove".Translate(),
                defaultDesc = "Botania.TrainingDummy.RemoveDesc".Translate(),
                icon = TexCommand.ClearPrioritizedWork,
                action = () =>
                {
                    if (Spawned) Destroy(DestroyMode.Vanish);
                }
            };
        }

        [DebugAction("Botania", "生成沙袋人偶", actionType = DebugActionType.ToolMap,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SpawnTrainingDummy()
        {
            Map map = Find.CurrentMap;
            IntVec3 cell = UI.MouseCell();
            if (map == null || !cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map)
                || cell.GetFirstPawn(map) != null || cell.GetEdifice(map) != null)
            {
                Messages.Message("Botania.TrainingDummy.InvalidCell".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamed("Botania_TrainingDummy");
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null,
                PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false, allowFood: false, allowPregnant: false,
                allowAddictions: false, dontGiveWeapon: true, forceNoGear: true));
            GenSpawn.Spawn(pawn, cell, map, Rot4.South);
        }
    }

    public class JobGiver_TrainingDummy : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn) => JobMaker.MakeJob(JobDefOf.Wait, 600);
    }
}
