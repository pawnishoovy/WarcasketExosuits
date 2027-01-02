using System.Linq;
using Exosuit;
using HarmonyLib;
using RimWorld;
using VFEPirates;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// The framework only collects a core's modules at a maintenance bay or for its own pawnkinds.
    /// Anyone dressed another way would have a suit with no structure points, which is destroyed by the first hit.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Notify_ApparelAdded))]
    public static class Pawn_ApparelTracker_Notify_ApparelAdded_Patch
    {
        public static void Postfix(Pawn_ApparelTracker __instance, Apparel apparel)
        {
            if (apparel.IsModule() && __instance.pawn.TryGetExosuitCore(out var core) && Startup.IsConverted(core.def))
            {
                core.ModuleRecache();
            }
        }
    }

    /// <summary>
    /// Warcasket pawnkinds pick their parts through ordinary apparel tags, so they can come out with a slot empty.
    /// This runs before weapons are generated, because warcasket weapons need the suit.
    /// </summary>
    [HarmonyPatch(typeof(PawnApparelGenerator), nameof(PawnApparelGenerator.GenerateStartingApparelFor))]
    public static class PawnApparelGenerator_GenerateStartingApparelFor_Patch
    {
        public static void Postfix(Pawn pawn)
        {
            if (pawn.apparel == null || !pawn.apparel.WornApparel.Any(worn => Startup.IsConverted(worn.def)))
            {
                return;
            }

            var tags = pawn.kindDef.apparelTags;
            foreach (var parts in Startup.PartsBySlot)
            {
                if (pawn.apparel.WornApparel.Any(worn => parts.Contains(worn.def)))
                {
                    continue;
                }
                var tagged = parts.Where(part => tags != null && part.apparel.tags.Any(tags.Contains)).ToList();
                var part = (tagged.Any() ? tagged : parts).RandomElement();
                pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(part), dropReplacedApparel: false);
            }

            foreach (var worn in pawn.apparel.WornApparel.Where(worn => worn.IsModule()))
            {
                pawn.apparel.Lock(worn);
            }
        }
    }

    /// <summary>
    /// Foundries that are already built would still offer to weld a pawn in, and fail.
    /// </summary>
    [HarmonyPatch(typeof(Building_WarcasketFoundry), nameof(Building_WarcasketFoundry.CannotUseNowReason))]
    public static class Building_WarcasketFoundry_CannotUseNowReason_Patch
    {
        public static void Postfix(ref string __result)
        {
            __result = "WCX.FoundryDisabled".Translate();
        }
    }
}
