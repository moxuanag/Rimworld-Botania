using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Botania
{
    // 三种花按实际入网量结算。缓存会让本次扣费和产生魔力的对象错位。
    public abstract class CompProperties_AdvancedProducer : CompProperties_ManaProducer
    {
        public float manaPerSecond = 12f;

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (bufferCapacity != 0f || manaPerSecond <= 0f)
                yield return "Advanced flowers need positive output and zero buffer capacity.";
            if (PlaceWorker_RadiusFromComp.RadiusOf(parentDef) <= 0f)
                yield return "Advanced flowers need a positive RadiusRing.";
        }
    }

    public abstract class CompManaAdvancedProducer : CompManaProducer
    {
        private float lastAccepted;

        // 作用范围只从 RadiusRing 取，实际作用、放置预览和选中圈共用一份数值。
        protected float Range => PlaceWorker_RadiusFromComp.RadiusOf(parent.def);

        protected IEnumerable<Pawn> ColonistsInRange()
        {
            float radius = Range;
            foreach (Pawn pawn in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (!pawn.Dead && pawn.Spawned && pawn.Map == parent.Map && pawn.Position.InHorDistOf(parent.Position, radius))
                    yield return pawn;
            }
        }

        protected sealed override float ProducePerSettle(int ticks)
        {
            lastAccepted = 0f;
            return OfferMana(ticks / (float)GenTicks.TicksPerRealSecond);
        }

        protected abstract float OfferMana(float seconds);

        protected override void OnManaAccepted(float acceptedMana)
        {
            lastAccepted = acceptedMana;
        }

        public override string CompInspectStringExtra()
        {
            if (!parent.Spawned)
                return null;
            string status = HasTarget()
                ? "Botania.FlowerLastDelivery".Translate(lastAccepted.ToString("0.##"))
                : ProducerProps.NoPoolKey.Translate();
            return status + "\n" + ExtraInspectString();
        }
    }

    public class CompProperties_ManaTidalFungus : CompProperties_AdvancedProducer
    {
        public float manaPerPollutedCell = 6000f;

        public CompProperties_ManaTidalFungus()
        {
            compClass = typeof(CompManaTidalFungus);
            saveKeyPrefix = "botaniaTidalFungus";
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (manaPerPollutedCell <= 0f)
                yield return "manaPerPollutedCell must be positive.";
        }
    }

    public class CompManaTidalFungus : CompManaAdvancedProducer
    {
        private CompProperties_ManaTidalFungus Props => (CompProperties_ManaTidalFungus)props;
        private float manaSincePollution;
        private IntVec3 candidate = IntVec3.Invalid;
        private int retryAt;

        protected override float OfferMana(float seconds)
        {
            if (!ModsConfig.BiotechActive || Find.TickManager.TicksGame < retryAt || !HasTarget())
                return 0f;

            Map map = parent.Map;
            if (!candidate.IsValid || !candidate.CanPollute(map))
            {
                candidate = IntVec3.Invalid;
                int count = GenRadial.NumCellsInRadius(Range);
                for (int i = 0; i < count; i++)
                {
                    IntVec3 cell = parent.Position + GenRadial.RadialPattern[i];
                    if (cell.InBounds(map) && cell.CanPollute(map))
                    {
                        candidate = cell;
                        break;
                    }
                }
            }
            if (!candidate.IsValid)
            {
                // 范围耗尽后每 5 秒才复查一次，平时只检查缓存的一格。
                retryAt = Find.TickManager.TicksGame + 5 * GenTicks.TicksPerRealSecond;
                return 0f;
            }
            retryAt = 0;

            // 最后一格也最多换一格的额度。下次结算再找新格，防止多付。
            return Math.Min(Props.manaPerSecond * seconds, Props.manaPerPollutedCell - manaSincePollution);
        }

        protected override void OnManaAccepted(float acceptedMana)
        {
            base.OnManaAccepted(acceptedMana);
            manaSincePollution += acceptedMana;
            if (manaSincePollution >= Props.manaPerPollutedCell)
            {
                candidate.Pollute(parent.Map, false);
                manaSincePollution = 0f;
                candidate = IntVec3.Invalid;
            }
        }

        public override void PostDeSpawn(Map map, DestroyMode mode)
        {
            candidate = IntVec3.Invalid;
            retryAt = 0;
            base.PostDeSpawn(map, mode);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref manaSincePollution, "botaniaTidalPollutionProgress");
        }

        protected override string ExtraInspectString()
        {
            if (retryAt != 0)
                return "Botania.TidalExhausted".Translate();
            return "Botania.TidalProgress".Translate(manaSincePollution.ToString("0.#"), Props.manaPerPollutedCell.ToString("0"));
        }
    }

    public class CompProperties_ManaDeathrestOrchid : CompProperties_AdvancedProducer
    {
        public float wakePulse = 600f;

        public CompProperties_ManaDeathrestOrchid()
        {
            compClass = typeof(CompManaDeathrestOrchid);
            saveKeyPrefix = "botaniaDeathrestOrchid";
        }
    }

    public class CompManaDeathrestOrchid : CompManaAdvancedProducer
    {
        private CompProperties_ManaDeathrestOrchid Props => (CompProperties_ManaDeathrestOrchid)props;
        private HashSet<int> sleeping = new HashSet<int>();
        private HashSet<int> next = new HashSet<int>();

        protected override float OfferMana(float seconds)
        {
            if (!ModsConfig.BiotechActive)
                return 0f;

            // 断网也要更新快照，避免重新联网补发。移出范围、死亡和强制打断都不算完成。
            int completed = 0;
            next.Clear();
            foreach (Pawn pawn in ColonistsInRange())
            {
                if (pawn.Deathresting)
                    next.Add(pawn.thingIDNumber);
                else if (sleeping.Contains(pawn.thingIDNumber)
                    && pawn.genes?.GetFirstGeneOfType<Gene_Deathrest>()?.Active == true
                    && !pawn.health.hediffSet.HasHediff(HediffDefOf.InterruptedDeathrest))
                    completed++;
            }
            (sleeping, next) = (next, sleeping);
            return sleeping.Count * Props.manaPerSecond * seconds + completed * Props.wakePulse;
        }

        public override void PostDeSpawn(Map map, DestroyMode mode)
        {
            sleeping.Clear();
            base.PostDeSpawn(map, mode);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Collections.Look(ref sleeping, "botaniaDeathrestOrchidSleepers", LookMode.Value);
            sleeping ??= new HashSet<int>();
        }

        protected override string ExtraInspectString() =>
            "Botania.DeathrestOrchidSleepers".Translate(sleeping.Count);
    }

    public class CompProperties_ManaPsyfocusBloom : CompProperties_AdvancedProducer
    {
        public float psyfocusPerSecond = 0.0006f;

        public CompProperties_ManaPsyfocusBloom()
        {
            compClass = typeof(CompManaPsyfocusBloom);
            saveKeyPrefix = "botaniaPsyfocusBloom";
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (psyfocusPerSecond <= 0f)
                yield return "psyfocusPerSecond must be positive.";
        }
    }

    public class CompManaPsyfocusBloom : CompManaAdvancedProducer
    {
        private CompProperties_ManaPsyfocusBloom Props => (CompProperties_ManaPsyfocusBloom)props;
        private readonly List<(Pawn_PsychicEntropyTracker tracker, float focus)> donors = new();
        private float offered;
        private int donorCount;

        protected override float OfferMana(float seconds)
        {
            donors.Clear();
            offered = 0f;
            donorCount = 0;
            if (!ModsConfig.RoyaltyActive)
                return 0f;

            foreach (Pawn pawn in ColonistsInRange())
            {
                Pawn_PsychicEntropyTracker tracker = pawn.psychicEntropy;
                if (tracker == null || !tracker.NeedsPsyfocus || !tracker.IsCurrentlyMeditating || tracker.CurrentPsyfocus <= 0f)
                    continue;
                float focus = Math.Min(tracker.CurrentPsyfocus, Props.psyfocusPerSecond * seconds);
                donors.Add((tracker, focus));
                offered += focus * Props.manaPerSecond / Props.psyfocusPerSecond;
            }
            donorCount = donors.Count;
            return offered;
        }

        protected override void OnManaAccepted(float acceptedMana)
        {
            base.OnManaAccepted(acceptedMana);
            // 只扣已经入网的部分。多人同时冥想时按各自能提供的比例分摊。
            float fraction = Math.Min(1f, acceptedMana / offered);
            foreach (var donor in donors)
                donor.tracker.OffsetPsyfocusDirectly(-donor.focus * fraction);
            donors.Clear();
        }

        protected override void OnNoTarget() => donors.Clear();

        protected override string ExtraInspectString() =>
            "Botania.PsyfocusBloomDonors".Translate(donorCount);
    }
}
