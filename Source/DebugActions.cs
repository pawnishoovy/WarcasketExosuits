using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Exosuit;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using VFEPirates;
using Verse;
using Verse.AI.Group;

namespace WarcasketExosuits
{
    public static class DebugActions
    {
        private const string Category = "Warcasket Exosuits";
        private const string GantryResearch = "WG_HeavyExoskeleton";

        /// <summary>Weapon and, with Combat Extended, its ammo.</summary>
        private static readonly (string defName, int count)[] Gear =
        {
            ("VFEP_WarcasketGun_Autorifle", 1),
            ("Ammo_20x82mmMauser_AP", 200),
        };

        private static Map Map => Find.CurrentMap;

        [DebugAction(Category, "Spawn test setup...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnTestSetup()
        {
            ChooseSet(SpawnTestSetup);
        }

        [DebugAction(Category, "Fit set to gantry...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FitSetToGantry()
        {
            ChooseSet(set =>
            {
                var bay = UI.MouseCell().GetThingList(Map).OfType<Building_MaintenanceBay>().FirstOrDefault();
                if (bay == null)
                {
                    Reject("No maintenance gantry here.");
                    return;
                }
                foreach (var part in set)
                {
                    bay.AddOrReplaceModule(MakeItem(part));
                }
            });
        }

        [DebugAction(Category, "Wear set...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void WearSet()
        {
            ChooseSet(set =>
            {
                foreach (var pawn in PawnsAtMouse())
                {
                    if (pawn.apparel == null || pawn.PawnWearingExosuitCore())
                    {
                        Reject("This pawn can't wear apparel, or already has an exosuit on.");
                        continue;
                    }
                    foreach (var part in set)
                    {
                        pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(part), locked: true);
                    }
                }
            });
        }

        [DebugAction(Category, "Spawn all module items", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnAllItems()
        {
            foreach (var part in Startup.PartsBySlot.SelectMany(parts => parts))
            {
                GenPlace.TryPlaceThing(MakeItem(part), UI.MouseCell(), Map, ThingPlaceMode.Near);
            }
        }

        [DebugAction(Category, "Spawn hostile warcasket pawn...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnHostile()
        {
            var kinds = DefDatabase<PawnKindDef>.AllDefs.Where(Startup.IsWarcasketKind);
            Choose(kinds, kind => $"{kind.label} ({kind.defName})", kind =>
            {
                var faction = Find.FactionManager.AllFactions.FirstOrDefault(f => f.def == kind.defaultFactionDef && f.HostileTo(Faction.OfPlayer))
                    ?? Find.FactionManager.RandomEnemyFaction(allowNonHumanlike: false);
                var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
                GenSpawn.Spawn(pawn, UI.MouseCell(), Map);
                LordMaker.MakeNewLord(faction, new LordJob_AssaultColony(faction, canKidnap: false, canTimeoutOrFlee: false), Map, new List<Pawn> { pawn });
            });
        }

        [DebugAction(Category, "Suit structure to 10%", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void WearDownSuit(Pawn pawn)
        {
            if (!pawn.TryGetExosuitCore(out var core))
            {
                Reject("This pawn has no exosuit on.");
                return;
            }
            foreach (var module in core.modules)
            {
                var comp = module.TryGetComp<CompSuitModule>();
                comp.HP = Math.Max(1, comp.MaxHP / 10);
            }
            core.RefreshHP();
        }

        [DebugAction(Category, "Suit structure to zero", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void KnockOutSuit(Pawn pawn)
        {
            if (!pawn.TryGetExosuitCore(out var core))
            {
                Reject("This pawn has no exosuit on.");
                return;
            }
            core.Health = 0f;
        }

        /// <summary>Bleeding wounds that can't kill or sever anything by themselves: none on the head or neck, and none that spread to organs.</summary>
        [DebugAction(Category, "Injure pilot through suit", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void InjurePilot(Pawn pawn)
        {
            const int Hits = 4;
            const float Damage = 8f;
            ExosuitArmorModel.passingThroughToPilot = true;
            try
            {
                for (int i = 0; i < Hits && !pawn.Dead; i++)
                {
                    var health = pawn.health.hediffSet;
                    if (!health.GetNotMissingParts(depth: BodyPartDepth.Outside)
                        .Where(part => !IsHeadOrNeck(part) && health.GetPartHealth(part) > Damage)
                        .TryRandomElement(out var target))
                    {
                        Reject("No part left that can take a survivable wound.");
                        return;
                    }
                    var wound = new DamageInfo(DamageDefOf.Cut, Damage, armorPenetration: 999f, hitPart: target);
                    wound.SetAllowDamagePropagation(false);
                    pawn.TakeDamage(wound);
                }
            }
            finally
            {
                ExosuitArmorModel.passingThroughToPilot = false;
            }
        }

        private static bool IsHeadOrNeck(BodyPartRecord part)
        {
            for (; part != null; part = part.parent)
            {
                if (part.def == BodyPartDefOf.Head || part.def.tags.Contains(BodyPartTagDefOf.BreathingPathway))
                {
                    return true;
                }
            }
            return false;
        }

        [DebugAction(Category, "Refill suit charges", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RefillCharges(Pawn pawn)
        {
            foreach (var reloadable in pawn.apparel?.WornApparel.Select(worn => worn.GetComp<CompApparelReloadable>()).Where(comp => comp != null) ?? Enumerable.Empty<CompApparelReloadable>())
            {
                Traverse.Create(reloadable).Field("remainingCharges").SetValue(reloadable.MaxCharges);
            }
        }

        [DebugAction(Category, "Entomb in old-style warcasket", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EntombOldStyle(Pawn pawn)
        {
            if (pawn.apparel == null || pawn.PawnWearingExosuitCore())
            {
                Reject("This pawn can't wear apparel, or already has an exosuit on.");
                return;
            }
            foreach (var def in SetFor(VFEP_DefOf.VFEP_Warcasket_Warcasket))
            {
                // Same as ThingMaker, but with the class these parts had before they were converted.
                var part = new Apparel_Warcasket { def = def };
                part.PostMake();
                part.PostPostMake();
                pawn.apparel.Wear(part, locked: true);
            }
            pawn.story?.traits?.GainTrait(new Trait(VFEP_DefOf.VFEP_WarcasketTrait));
        }

        [DebugAction(Category, "Check for old-style warcaskets", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CheckLegacy()
        {
            if (!LegacyWarcaskets.Check())
            {
                Messages.Message("No old-style warcaskets found.", MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }

        private static void SpawnTestSetup(List<ThingDef> set)
        {
            var center = UI.MouseCell();
            if (!CellRect.CenteredOn(center, 7).InBounds(Map))
            {
                Reject("Too close to the map edge.");
                return;
            }

            var items = set.Select(ItemFor).ToList();
            var projects = set.SelectMany(part => part.researchPrerequisites ?? new List<ResearchProjectDef>())
                .Append(DefDatabase<ResearchProjectDef>.GetNamed(GantryResearch)).Distinct();
            foreach (var project in projects.Where(project => !project.IsFinished))
            {
                Find.ResearchManager.FinishProject(project, doCompletionLetter: false);
            }

            SpawnBuilding(Exosuit.ThingDefOf.MF_Building_MaintenanceBay, center);
            SpawnBuilding(Exosuit.ThingDefOf.MF_Building_ComponentStorage, center + new IntVec3(0, 0, 3));
            var benches = items.Where(item => item.recipeMaker != null).SelectMany(item => item.recipeMaker.recipeUsers).Distinct().ToList();
            for (int i = 0; i < benches.Count; i++)
            {
                SpawnBuilding(benches[i], center + new IntVec3(5, 0, i * 4));
            }

            var shelfCell = center + new IntVec3(-1, 0, 3);
            var floorCell = center + new IntVec3(0, 0, -4);
            foreach (var part in set)
            {
                GenPlace.TryPlaceThing(MakeItem(part), shelfCell, Map, ThingPlaceMode.Near);
                shelfCell += IntVec3.East;
            }
            foreach (var ingredient in items.Where(item => item.costList != null).SelectMany(item => item.costList))
            {
                Place(ingredient.thingDef, ingredient.count, floorCell);
            }
            foreach (var (defName, count) in Gear)
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def != null)
                {
                    Place(def, count, floorCell);
                }
            }
        }

        /// <summary>The core with its matching parts, which share its texture folder. Cores come first: fitting one clears the other slots.</summary>
        private static List<ThingDef> SetFor(ThingDef core)
        {
            return Startup.PartsBySlot
                .Select(parts => parts.Contains(core) ? core : parts.FirstOrDefault(part => TextureFolder(part) == TextureFolder(core)) ?? parts[0])
                .ToList();
        }

        private static string TextureFolder(ThingDef part)
        {
            return Path.GetDirectoryName(part.apparel.wornGraphicPath);
        }

        private static ThingDef ItemFor(ThingDef part)
        {
            return part.GetCompProperties<CompProperties_ExosuitModule>().ItemDef;
        }

        /// <summary>Crafted items start without charges; these come loaded.</summary>
        private static Thing MakeItem(ThingDef part)
        {
            var item = ThingMaker.MakeThing(ItemFor(part));
            item.TryGetComp<CompSuitModule>().RemainingCharges = part.GetCompProperties<CompProperties_ApparelReloadable>()?.maxCharges ?? 0;
            return item;
        }

        /// <summary>Asks for a set, then turns the cursor into a tool that applies it.</summary>
        private static void ChooseSet(Action<List<ThingDef>> onClick)
        {
            Choose(Startup.PartsBySlot[0], core => core.label, core => onClick(SetFor(core)));
        }

        private static void Choose<T>(IEnumerable<T> choices, Func<T, string> label, Action<T> onClick)
        {
            Find.WindowStack.Add(new Dialog_DebugOptionListLister(choices.Select(choice =>
                new DebugMenuOption(label(choice), DebugMenuOptionMode.Tool, () => onClick(choice)))));
        }

        private static List<Pawn> PawnsAtMouse()
        {
            return UI.MouseCell().GetThingList(Map).OfType<Pawn>().ToList();
        }

        private static void Reject(string message)
        {
            Messages.Message(message, MessageTypeDefOf.RejectInput, historical: false);
        }

        private static void SpawnBuilding(ThingDef def, IntVec3 cell)
        {
            var building = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            building.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(building, cell, Map, Rot4.North);
        }

        private static void Place(ThingDef def, int count, IntVec3 cell)
        {
            while (count > 0)
            {
                var thing = ThingMaker.MakeThing(def);
                thing.stackCount = Math.Min(count, def.stackLimit);
                count -= thing.stackCount;
                GenPlace.TryPlaceThing(thing, cell, Map, ThingPlaceMode.Near);
            }
        }
    }
}
