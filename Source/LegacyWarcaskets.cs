using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using VFEPirates;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// Saves from before this mod can hold pawns and corpses entombed in old-style warcaskets.
    /// Finds them on load, tells the player, and clears them up.
    /// </summary>
    public class LegacyWarcaskets : GameComponent
    {
        private const int MaxNamesListed = 12;

        private static readonly AccessTools.FieldRef<Pawn_ApparelTracker, List<Apparel>> LockedApparel =
            AccessTools.FieldRefAccess<Pawn_ApparelTracker, List<Apparel>>("lockedApparel");

        private static readonly string[] EntombedTraits = { "VFEP_WarcasketTrait", "VFEP_Shellcasket", "VFEP_WarcasketTrait_Mech" };

        public LegacyWarcaskets(Game game)
        {
        }

        public override void LoadedGame()
        {
            // The window stack isn't ready while the game is still loading.
            LongEventHandler.ExecuteWhenFinished(() => Check());
        }

        /// <returns>Whether there was anything to clear up.</returns>
        public static bool Check()
        {
            var affected = AllPawns().Where(pawn => OldParts(pawn).Any() || OldTraits(pawn).Any()).ToList();
            if (!affected.Any())
            {
                return false;
            }

            var names = affected.Take(MaxNamesListed).Select(pawn => $"{pawn.LabelCap} {(pawn.Dead ? "WCX.Legacy.Dead".Translate() : TaggedString.Empty)}").ToLineList("  - ");
            if (affected.Count > MaxNamesListed)
            {
                names += "\n  " + "WCX.Legacy.More".Translate(affected.Count - MaxNamesListed);
            }
            Find.WindowStack.Add(new Dialog_MessageBox(
                "WCX.Legacy.Text".Translate(affected.Count, names),
                buttonAText: "OK".Translate(),
                buttonAAction: () => affected.ForEach(CleanUp),
                title: "WCX.Legacy.Title".Translate())
            {
                closeOnCancel = false,
            });
            return true;
        }

        private static IEnumerable<Pawn> AllPawns()
        {
            var pawns = new HashSet<Pawn>(PawnsFinder.All_AliveOrDead);
            // Pawns inside corpses, graves and other containers.
            var held = new List<Pawn>();
            foreach (var map in Find.Maps)
            {
                ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForGroup(ThingRequestGroup.Pawn), held);
                pawns.UnionWith(held);
            }
            pawns.UnionWith(ThingOwnerUtility.GetAllThingsRecursively(Find.World).OfType<Pawn>());
            pawns.UnionWith(pawns.SelectMany(pawn => ThingOwnerUtility.GetAllThingsRecursively(pawn)).OfType<Corpse>().Select(corpse => corpse.InnerPawn).ToList());
            pawns.Remove(null);
            return pawns;
        }

        private static List<Apparel_Warcasket> OldParts(Pawn pawn)
        {
            return pawn.apparel?.WornApparel.OfType<Apparel_Warcasket>().ToList() ?? new List<Apparel_Warcasket>();
        }

        private static List<Trait> OldTraits(Pawn pawn)
        {
            return pawn.story?.traits?.allTraits.Where(trait => EntombedTraits.Contains(trait.def.defName)).ToList() ?? new List<Trait>();
        }

        private static void CleanUp(Pawn pawn)
        {
            OldTraits(pawn).ForEach(trait => pawn.story.traits.RemoveTrait(trait, unsuppressConflicts: true));

            var oldParts = OldParts(pawn);
            if (!oldParts.Any())
            {
                return;
            }

            // Held back, or it would be dropped as soon as the pawn no longer has the armor to carry it.
            var weapon = pawn.equipment?.Primary;
            if (weapon != null)
            {
                pawn.equipment.Remove(weapon);
            }

            foreach (var part in oldParts)
            {
                pawn.apparel.Remove(part);
                // VFE Pirates blocks unlocking these, which would leave the tracker holding a destroyed part.
                LockedApparel(pawn.apparel)?.Remove(part);
            }
            // People who aren't the player's, faction leaders for one, get the same parts back as an exosuit.
            if (!pawn.Dead && pawn.Faction != Faction.OfPlayer && pawn.HostFaction == null)
            {
                foreach (var part in oldParts.Where(part => Startup.IsConverted(part.def)))
                {
                    var replacement = (Apparel)ThingMaker.MakeThing(part.def);
                    replacement.SetColor(part.DrawColor);
                    pawn.apparel.Wear(replacement, dropReplacedApparel: false, locked: true);
                }
            }
            oldParts.ForEach(part => part.Destroy());

            if (weapon != null)
            {
                if (EquipmentUtility.CanEquip(weapon, pawn))
                {
                    pawn.equipment.AddEquipment(weapon);
                }
                else if (pawn.MapHeld == null || !GenPlace.TryPlaceThing(weapon, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near))
                {
                    pawn.inventory.innerContainer.TryAdd(weapon);
                }
            }
        }
    }
}
