using System.Collections.Generic;
using System.Linq;
using Exosuit;
using HarmonyLib;
using VFEPirates;
using Verse;

namespace WarcasketExosuits
{
    [StaticConstructorOnStartup]
    public static class Startup
    {
        private const string WarcasketTag = "Warcasket";

        /// <summary>Warcaskets are stronger as exosuits, so raids pay more points for them.</summary>
        private const float CombatPowerFactor = 1.25f;

        /// <summary>Converted parts by slot, cores first.</summary>
        public static readonly List<List<ThingDef>> PartsBySlot;

        static Startup()
        {
            new Harmony("thepawn.WarcasketExosuits").PatchAll(typeof(Startup).Assembly);

            var parts = DefDatabase<ThingDef>.AllDefs.OfType<WarcasketDef>().Where(def => def.isArmor || def.isHelmet || def.isShoulderPads).ToList();
            foreach (var part in parts.Where(def => !IsConverted(def)))
            {
                Log.Warning($"[Warcasket Exosuits] {part.defName} from {part.modContentPack?.Name ?? "an unknown mod"} was not converted to an exosuit. Move Warcasket Exosuits below the mod (or just to the bottom of the load order)");
            }

            PartsBySlot = parts.Where(IsConverted)
                .GroupBy(def => def.GetCompProperties<CompProperties_ExosuitModule>().occupiedSlots[0])
                .OrderBy(group => group.Key.uiPriority)
                .Select(group => group.Cast<ThingDef>().ToList())
                .ToList();

            WarcasketWeapons.AddSuitsToTiers(PartsBySlot[0]);

            foreach (var kind in DefDatabase<PawnKindDef>.AllDefs.Where(IsWarcasketKind))
            {
                kind.combatPower *= CombatPowerFactor;
            }
        }

        public static bool IsConverted(ThingDef def)
        {
            return def is WarcasketDef && def.HasComp<CompSuitModule>();
        }

        public static bool IsWarcasketKind(PawnKindDef kind)
        {
            return kind.apparelTags != null && kind.apparelTags.Any(tag => tag.StartsWith(WarcasketTag));
        }
    }
}
