using System;
using System.Linq;
using Exosuit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// Never shuts down under a living pilot. Once its structure is gone it stays on as a broken shell, and hits reach the pilot,
    /// whom the suit's life support (VEF's preventDowning and preventKilling, set on the def) keeps fighting.
    /// </summary>
    public class SarcophagusCore : WarcasketCore
    {
        /// <summary>The core always keeps one structure point, so that the framework doesn't count it as wrecked and gantries can repair it.</summary>
        public const int BrokenStructure = 1;

        /// <summary>Empty suits, and those on a gantry or field dock, follow the framework's rules.</summary>
        public bool SustainsPilot => Wearer != null && Wearer.Spawned && !Wearer.Dead;

        private bool Broken => SustainsPilot && Health <= BrokenStructure;

        protected override bool AbsorbsHit(DamageInfo dinfo)
        {
            return !Broken || !dinfo.Def.harmsHealth;
        }

        public override void OnHealthChanged(float amount)
        {
            if (Health > 0f || !SustainsPilot)
            {
                base.OnHealthChanged(amount);
                return;
            }

            // The framework would disable or destroy the suit here.
            lastHitAmount = 0f;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                ApplyDamageToModules(modules.Sum(module => module.TryGetComp<CompSuitModule>()?.HP ?? 0));
                SetHPDirty();
            });
            if (Wearer.Faction == Faction.OfPlayer)
            {
                Messages.Message("WCX.SarcophagusBroken".Translate(Wearer.LabelShort), Wearer, MessageTypeDefOf.NegativeEvent);
            }
        }
    }

    /// <summary>The core's module comp, which is what decides how far damage can take it.</summary>
    public class CompSarcophagusModule : CompSuitModule
    {
        public override int DamageFloor => parent is SarcophagusCore { SustainsPilot: true } ? SarcophagusCore.BrokenStructure : base.DamageFloor;
    }

    /// <summary>Stops pilots whom only the suit keeps alive from climbing out unwarned.</summary>
    public class CapabilityWorker_LifeSupport : CapabilityWorker
    {
        /// <summary>Below this, the game doesn't build up blood loss.</summary>
        private const float MinBleedRate = 0.1f;

        /// <summary>What the game heals on someone standing up: 8 naturally, and about 8 more from wounds tended at average quality.</summary>
        private const float TendedHealingPerDay = 16f;

        // HediffSet.BleedRateTotal is always 0 in this suit, because VEF's preventBleeding patches it. This is the rate behind it.
        private static readonly Func<HediffSet, float> RealBleedRate =
            AccessTools.MethodDelegate<Func<HediffSet, float>>(AccessTools.Method(typeof(HediffSet), "CalculateBleedRate"));

        public override bool AllowsAutoGearDown(Pawn pilot, CapabilitySet set)
        {
            return GearDownWarningText(pilot, set) == null;
        }

        public override string GearDownWarningText(Pawn pilot, CapabilitySet set)
        {
            var health = pilot?.health;
            if (health == null || health.Dead || health.hediffSet.HasPreventsDeath)
            {
                return null;
            }
            if (HasFatalCondition(pilot))
            {
                return "WCX.SarcophagusGearOffWarning".Translate(pilot.LabelShort);
            }
            if (health.ShouldBeDeadFromLethalDamageThreshold())
            {
                // Tending doesn't lower this, only healing does.
                float excess = health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(injury => injury.Severity) - health.LethalDamageThreshold;
                float healedPerDay = TendedHealingPerDay * pilot.HealthScale * pilot.GetStatValue(StatDefOf.InjuryHealingFactor);
                return "WCX.SarcophagusGearOffInjuries".Translate(pilot.LabelShort, TicksToText(excess / healedPerDay));
            }
            float bleedRate = RealBleedRate(health.hediffSet);
            if (bleedRate >= MinBleedRate)
            {
                float bloodLoss = health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss)?.Severity ?? 0f;
                return "WCX.SarcophagusGearOffBleeding".Translate(pilot.LabelShort, TicksToText((HediffDefOf.BloodLoss.lethalSeverity - bloodLoss) / bleedRate));
            }
            return null;
        }

        /// <summary>Anything that kills at once, other than the total damage of all injuries.</summary>
        private static bool HasFatalCondition(Pawn pilot)
        {
            var hediffs = pilot.health.hediffSet;
            // The suit props up vital capacities, so those are worked out from the body alone.
            return hediffs.hediffs.Any(hediff => hediff.CauseDeathNow())
                || PawnCapacityUtility.CalculatePartEfficiency(hediffs, pilot.RaceProps.body.corePart) <= 0f
                || DefDatabase<PawnCapacityDef>.AllDefs.Any(capacity =>
                    capacity.lethalFlesh && capacity.Worker.CalculateCapacityLevel(hediffs) <= capacity.minForCapable);
        }

        private static string TicksToText(float days)
        {
            return ((int)(days * GenDate.TicksPerDay)).ToStringTicksToPeriod();
        }
    }
}
