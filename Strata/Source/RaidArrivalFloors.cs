using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Strata
{
    public enum RaidArrivalFloors
    {
        SurfaceOnly = 0,
        SurfaceAndDecks = 1,
        AnyFloor = 2,
    }

    // Lets an ordinary enemy raid on a multi-floor colony come in on another
    // floor (the "Raids arrive on" setting). A roof deck is reached by drop pod,
    // or by climbing up its edge for factions without pods. An underground
    // level is reached by breaking through the rock. Raids a quest or another
    // mod has already given an arrival, strategy or spawn spot are left alone,
    // and so is every raid when the setting is "Surface only".
    public static class StrataRaidArrival
    {
        // The surface counts this many times when a floor is drawn.
        private const int SurfaceWeight = 2;

        // A floor counts as lived on with a colonist there or this many buildings.
        private const int MinColonyBuildings = 8;

        private const float MinDistanceFromColonists = 18f;

        private const float FallbackDistanceFromColonists = 10f;

        private const int MaxSearchCells = 40000;

        private const int MaxSearchRoots = 16;

        public static RaidArrivalFloors Setting =>
            StrataMod.Settings?.raidArrivalFloors ?? RaidArrivalFloors.SurfaceOnly;

        internal static void TryRedirect(IncidentWorker_Raid worker, IncidentParms parms)
        {
            if ((Setting == RaidArrivalFloors.SurfaceOnly && ForcedFloorForTest == null)
                || worker is not IncidentWorker_RaidEnemy)
            {
                return;
            }
            if (parms.raidArrivalMode != null || parms.raidStrategy != null || parms.spawnCenter.IsValid
                || parms.quest != null || parms.target is not Map surface)
            {
                return;
            }
            if (!StrataMapUtility.IsSurfacePlayerHome(surface) || !LevelGraph.AnyLinkFrom(surface))
            {
                return;
            }
            PawnsArrivalModeDef mode = ArrivalDef;
            if (mode == null)
            {
                return;
            }
            Map floor = PickFloor(surface, out IntVec3 spot);
            if (floor == null || floor == surface)
            {
                return;
            }
            // The raid is still generated for the surface (pocket maps sit off the
            // world grid, and pawn generation reads the tile). The arrival moves
            // the target to the chosen floor once the pawns spawn there.
            pendingFloors.Remove(parms);
            pendingFloors.Add(parms, floor);
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = mode;
            parms.spawnCenter = spot;
        }

        private static readonly ConditionalWeakTable<IncidentParms, Map> pendingFloors =
            new ConditionalWeakTable<IncidentParms, Map>();

        internal static Map PendingFloor(IncidentParms parms)
        {
            return parms != null && pendingFloors.TryGetValue(parms, out Map floor) && !floor.Disposed ? floor : null;
        }

        private static PawnsArrivalModeDef ArrivalDef =>
            DefDatabase<PawnsArrivalModeDef>.GetNamedSilentFail("Strata_OtherFloorArrival");

        // Dev test hook (ShaftDebug): the next raid's floor, used once.
        internal static Map ForcedFloorForTest;

        private static Map PickFloor(Map surface, out IntVec3 spot)
        {
            spot = IntVec3.Invalid;
            Map forced = ForcedFloorForTest;
            ForcedFloorForTest = null;
            if (forced != null)
            {
                bool forcedDeck = StrataMapUtility.IsUpperLevel(forced);
                return TryFindSpot(forced, forcedDeck, out spot) ? forced : null;
            }
            var floors = new List<(Map map, IntVec3 spot)>();
            for (int i = 0; i < SurfaceWeight; i++)
            {
                floors.Add((surface, IntVec3.Invalid));
            }
            bool underground = Setting == RaidArrivalFloors.AnyFloor;
            List<LevelGraph.LevelLink> links = LevelGraph.ReachableLevels(surface);
            for (int i = 0; i < links.Count; i++)
            {
                Map level = links[i].map;
                if (level == null || level == surface || level.Disposed)
                {
                    continue;
                }
                bool deck = StrataMapUtility.IsUpperLevel(level);
                if (!deck && !(underground && StrataMapUtility.IsUnderground(level)))
                {
                    continue;
                }
                if (StrataGravshipUtility.IsGravshipLinkedLevel(level) || !LivedOn(level))
                {
                    continue;
                }
                if (TryFindSpot(level, deck, out IntVec3 found))
                {
                    floors.Add((level, found));
                }
            }
            (Map map, IntVec3 spot) picked = floors.RandomElement();
            spot = picked.spot;
            return picked.map;
        }

        private static bool LivedOn(Map map)
        {
            return map.mapPawns.FreeColonistsSpawnedCount > 0
                || map.listerBuildings.allBuildingsColonist.Count >= MinColonyBuildings;
        }

        // Deck: a walkable cell on the deck's edge. Underground: a walkable cell
        // beside bare rock. Either way away from colonists and reachable from
        // them: the search walks out from the colony's own floor space, so a
        // small deck or dug-out area isn't lost in a whole-map random pick.
        private static bool TryFindSpot(Map map, bool deck, out IntVec3 spot)
        {
            spot = IntVec3.Invalid;
            IReadOnlyList<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            var extraRoots = new List<IntVec3>();
            for (int i = 0; i < colonists.Count; i++)
            {
                extraRoots.Add(colonists[i].Position);
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count && extraRoots.Count < MaxSearchRoots; i++)
            {
                IntVec3 c = buildings[i].InteractionCell;
                if (c.InBounds(map) && c.Walkable(map))
                {
                    extraRoots.Add(c);
                }
            }
            if (extraRoots.Count == 0)
            {
                return false;
            }
            IntVec3 root = extraRoots[0];
            extraRoots.RemoveAt(0);

            float bestSq = MinDistanceFromColonists * MinDistanceFromColonists;
            float fallbackSq = FallbackDistanceFromColonists * FallbackDistanceFromColonists;
            var far = new List<IntVec3>();
            var near = new List<IntVec3>();
            map.floodFiller.FloodFill(root, c => c.Walkable(map) && c.GetDoor(map) == null, c =>
            {
                if (!c.Standable(map) || c.GetEdifice(map) != null || c.InNoBuildEdgeArea(map) || c.Fogged(map))
                {
                    return;
                }
                if (deck ? !BesideOpenSky(map, c) : !BesideRock(map, c))
                {
                    return;
                }
                float closest = float.MaxValue;
                for (int i = 0; i < colonists.Count; i++)
                {
                    closest = Mathf.Min(closest, colonists[i].Position.DistanceToSquared(c));
                }
                if (closest >= bestSq)
                {
                    far.Add(c);
                }
                else if (closest >= fallbackSq)
                {
                    near.Add(c);
                }
            }, MaxSearchCells, false, extraRoots);
            List<IntVec3> pool = far.Count > 0 ? far : near;
            if (pool.Count == 0)
            {
                return false;
            }
            spot = pool.RandomElement();
            return true;
        }

        private static bool BesideOpenSky(Map map, IntVec3 cell)
        {
            for (int i = 0; i < 8; i++)
            {
                IntVec3 n = cell + GenAdj.AdjacentCells[i];
                if (n.InBounds(map) && n.GetTerrain(map)?.defName == UpperDeckUtility.OpenSkyDefName)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool BesideRock(Map map, IntVec3 cell)
        {
            for (int i = 0; i < 4; i++)
            {
                IntVec3 n = cell + GenAdj.CardinalDirections[i];
                if (n.InBounds(map) && n.GetEdifice(map)?.def.building?.isNaturalRock == true)
                {
                    return true;
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(IncidentWorker_Raid), nameof(IncidentWorker_Raid.TryGenerateRaidInfo))]
    public static class Patch_RaidArrivalFloors
    {
        public static void Prefix(IncidentWorker_Raid __instance, IncidentParms parms, bool debugTest)
        {
            if (debugTest || parms == null)
            {
                return;
            }
            try
            {
                StrataRaidArrival.TryRedirect(__instance, parms);
            }
            catch (Exception e)
            {
                StrataFaultGuard.Report(StrataFaultGuard.System.Incidents, "choosing a raid's floor", e);
            }
        }
    }

    // Raiders coming in on a roof deck or an underground level. The spawn spot
    // was picked with the floor (StrataRaidArrival).
    public class PawnsArrivalModeWorker_StrataOtherFloor : PawnsArrivalModeWorker
    {
        public override bool CanUseWith(IncidentParms parms)
        {
            // Only ever set by StrataRaidArrival, never drawn by the storyteller.
            return false;
        }

        public override bool TryResolveRaidSpawnCenter(IncidentParms parms)
        {
            Map floor = StrataRaidArrival.PendingFloor(parms);
            return floor != null && parms.spawnCenter.IsValid && parms.spawnCenter.InBounds(floor);
        }

        public override void Arrive(List<Pawn> pawns, IncidentParms parms)
        {
            Map map = StrataRaidArrival.PendingFloor(parms) ?? (Map)parms.target;
            // From here on (letter, lord) the raid belongs to the floor it came in on.
            parms.target = map;
            if (StrataMapUtility.IsUpperLevel(map) && UsesDropPods(parms.faction))
            {
                PawnsArrivalModeWorkerUtility.DropInDropPodsNearSpawnCenter(parms, pawns);
                return;
            }
            bool underground = StrataMapUtility.IsUnderground(map);
            for (int i = 0; i < pawns.Count; i++)
            {
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(parms.spawnCenter, map, 4);
                GenSpawn.Spawn(pawns[i], cell, map, parms.spawnRotation);
                if (underground)
                {
                    FilthMaker.TryMakeFilth(cell, map, ThingDefOf.Filth_RubbleRock);
                    FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), map, 2f, Color.gray);
                }
            }
            if (underground)
            {
                SoundDefOf.Roof_Collapse?.PlayOneShot(new TargetInfo(parms.spawnCenter, map));
            }
        }

        private static bool UsesDropPods(Faction faction)
        {
            return faction?.def != null && faction.def.techLevel >= TechLevel.Industrial;
        }
    }
}
