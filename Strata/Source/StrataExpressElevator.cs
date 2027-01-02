using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Strata
{
    // Elevators built beside each other's landings form one shaft. A pawn
    // heading for a floor further along the shaft rides straight there: one
    // wait at the first car, a little longer per extra floor, and it steps out
    // on the floor it wanted instead of changing cars on every level.
    // The rider's floor comes from its stair trip (PortalRelayChain) or from the
    // elevator's "Ride to" order. Gravship shafts are left alone.
    public static class StrataExpressElevator
    {
        // A car counts as part of a shaft when it stands this close to the
        // landing of the car below or above it.
        public const float ShaftReach = 3.9f;

        // Vanilla's 90-tick wait covers one floor; each extra floor adds this.
        public const int TicksPerExtraFloor = 25;

        private const int VanillaEnterDelay = 90;

        private const int MaxShaftFloors = 24;

        private const int ManualTargetTicks = 5000;

        private struct ManualTarget
        {
            public int mapId;
            public int expiresTick;
        }

        private static readonly Dictionary<int, ManualTarget> manualTargets = new Dictionary<int, ManualTarget>();

        private static readonly List<MapPortal> noRide = new List<MapPortal>();

        internal static void ResetSession()
        {
            manualTargets.Clear();
        }

        public static bool IsShaftCar(Thing thing)
        {
            if (thing is IStrataGravshipPortal)
            {
                return false;
            }
            return thing is Building_ElevatorDown
                || thing is Building_ElevatorUp
                || thing is Building_ElevatorBuildUp
                || thing is Building_ElevatorBuildUpLanding;
        }

        public static int RideTicks(int floors)
        {
            return VanillaEnterDelay + TicksPerExtraFloor * Mathf.Max(0, floors - 1);
        }

        internal static void SetManualTarget(Pawn pawn, Map floor, int expiresTick)
        {
            manualTargets[pawn.thingIDNumber] = new ManualTarget { mapId = floor.uniqueID, expiresTick = expiresTick };
        }

        internal static int ManualTargetExpiry => Find.TickManager.TicksGame + ManualTargetTicks;

        internal static void ClearManualTarget(Pawn pawn)
        {
            if (pawn != null)
            {
                manualTargets.Remove(pawn.thingIDNumber);
            }
        }

        private static Map RideTarget(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            int mapId = -1;
            if (manualTargets.TryGetValue(pawn.thingIDNumber, out ManualTarget manual))
            {
                if (manual.expiresTick > Find.TickManager.TicksGame)
                {
                    mapId = manual.mapId;
                }
                else
                {
                    manualTargets.Remove(pawn.thingIDNumber);
                }
            }
            if (mapId < 0)
            {
                mapId = PortalRelayChain.DestMapId(pawn);
            }
            if (mapId < 0)
            {
                return null;
            }
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i].uniqueID == mapId)
                {
                    return maps[i];
                }
            }
            return null;
        }

        // The cars this pawn rides through, starting with 'first'. One entry
        // means an ordinary single-floor ride.
        public static List<MapPortal> PlanRide(Pawn pawn, MapPortal first)
        {
            // Goods packed at a loading dock are bound for the next floor.
            if (!IsShaftCar(first) || !first.Spawned || DockCargo.Carrying(pawn))
            {
                return noRide;
            }
            Map dest = RideTarget(pawn);
            if (dest == null)
            {
                return noRide;
            }
            var hops = new List<MapPortal> { first };
            int destAltitude = StrataDepth.Altitude(dest);
            MapPortal car = first;
            for (int guard = 0; guard < MaxShaftFloors; guard++)
            {
                Map arrive = LevelGraph.OtherMapSafe(car);
                if (arrive == null || arrive == dest)
                {
                    break;
                }
                int altitude = StrataDepth.Altitude(arrive);
                int step = Math.Sign(destAltitude - altitude);
                if (step == 0)
                {
                    break;
                }
                MapPortal next = NextCar(arrive, car.GetDestinationLocation(), altitude + step, pawn, dest);
                if (next == null)
                {
                    break;
                }
                hops.Add(next);
                car = next;
            }
            return hops;
        }

        // The car on 'map' beside 'landingCell' that goes on to the floor at
        // 'wantAltitude' and can take this pawn now.
        private static MapPortal NextCar(Map map, IntVec3 landingCell, int wantAltitude, Pawn pawn, Map dest)
        {
            if (!landingCell.IsValid)
            {
                return null;
            }
            MapPortal best = null;
            float bestDist = float.MaxValue;
            List<Thing> portals = map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] is not MapPortal car || !car.Spawned || !IsShaftCar(car))
                {
                    continue;
                }
                float dist = car.Position.DistanceTo(landingCell);
                if (dist > ShaftReach || dist >= bestDist)
                {
                    continue;
                }
                Map other = LevelGraph.OtherMapSafe(car);
                if (other == null || StrataDepth.Altitude(other) != wantAltitude)
                {
                    continue;
                }
                if (!car.IsEnterable(out _)
                    || StrataPortalUtility.IsSealedPortal(car)
                    || (pawn != null && StairPassage.ClosedTo(car, pawn)))
                {
                    continue;
                }
                if (dest != null && LevelGraph.CostAfter(car, dest) < 0f)
                {
                    continue;
                }
                best = car;
                bestDist = dist;
            }
            return best;
        }

        // Every floor the shaft through 'car' reaches, nearest first, with the car
        // to board on this floor to head that way.
        public static List<(Map floor, MapPortal board)> ShaftFloors(MapPortal car)
        {
            var floors = new List<(Map, MapPortal)>();
            if (!IsShaftCar(car) || !car.Spawned)
            {
                return floors;
            }
            int here = StrataDepth.Altitude(car.Map);
            foreach (int step in new[] { -1, 1 })
            {
                MapPortal board = NextCar(car.Map, car.Position, here + step, null, null);
                MapPortal cursor = board;
                for (int guard = 0; cursor != null && guard < MaxShaftFloors; guard++)
                {
                    Map floor = LevelGraph.OtherMapSafe(cursor);
                    if (floor == null)
                    {
                        break;
                    }
                    floors.Add((floor, board));
                    cursor = NextCar(floor, cursor.GetDestinationLocation(),
                        StrataDepth.Altitude(floor) + step, null, null);
                }
            }
            return floors;
        }

        // Sends the selected pawns on this floor up or down the shaft to 'floor'.
        public static void OrderRide(MapPortal board, Map floor)
        {
            int ordered = 0;
            int expires = ManualTargetExpiry;
            List<Pawn> selected = Find.Selector.SelectedPawns;
            for (int i = 0; i < selected.Count; i++)
            {
                Pawn pawn = selected[i];
                if (!StrataPawnUtility.CanUseLevelPortals(pawn)
                    || pawn.Map != board.Map
                    || !board.IsEnterable(out _)
                    || StairPassage.ClosedTo(board, pawn)
                    || !pawn.CanReach(board, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }
                SetManualTarget(pawn, floor, expires);
                Job job = JobMaker.MakeJob(JobDefOf.EnterPortal, board);
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                ordered++;
            }
            if (ordered == 0)
            {
                Messages.Message("Strata_ElevatorCallNone".Translate(), board, MessageTypeDefOf.RejectInput, historical: false);
            }
        }

        // The car to add beside 'car' so the shaft goes one floor further in
        // 'step' (-1 down, +1 up), or null when it already does or can't.
        public static ThingDef ExtensionDef(MapPortal car, int step)
        {
            Map map = car.Map;
            // The car already goes that way itself, even before its level is open.
            bool goesDown = car is Building_ElevatorDown || car is Building_ElevatorBuildUpLanding;
            if (goesDown == step < 0)
            {
                return null;
            }
            if (NextCar(map, car.Position, StrataDepth.Altitude(map) + step, null, null) != null)
            {
                return null;
            }
            if (AnyCarInShaftTowards(car, step))
            {
                return null;
            }
            ThingDef def;
            if (step < 0)
            {
                def = StrataMapUtility.IsUpperLevel(map) ? null : ElevatorDownDef;
            }
            else
            {
                def = StrataMapUtility.IsUnderground(map) ? null : StrataThingDefOf.Strata_ElevatorBuildUp;
            }
            if (def == null || ExtensionUnderway(car, def))
            {
                return null;
            }
            return def;
        }

        // A blueprint or frame for the next car is already beside this one.
        private static bool ExtensionUnderway(MapPortal car, ThingDef def)
        {
            foreach (ThingDef stage in new[] { def.blueprintDef, def.frameDef })
            {
                if (stage == null)
                {
                    continue;
                }
                List<Thing> things = car.Map.listerThings.ThingsOfDef(stage);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i].Position.DistanceTo(car.Position) <= ShaftReach)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static ThingDef ElevatorDownDef => DefDatabase<ThingDef>.GetNamedSilentFail("Strata_ElevatorDown");

        // A car beside this one already heads that way but is off (unpowered or sealed).
        private static bool AnyCarInShaftTowards(MapPortal car, int step)
        {
            int want = StrataDepth.Altitude(car.Map) + step;
            List<Thing> portals = car.Map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] is MapPortal other && other != car && IsShaftCar(other)
                    && other.Position.DistanceTo(car.Position) <= ShaftReach)
                {
                    Map otherMap = LevelGraph.OtherMapSafe(other);
                    if (otherMap == null || StrataDepth.Altitude(otherMap) == want)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // Places a blueprint for 'def' on a free cell beside 'car'.
        public static bool TryPlaceExtension(MapPortal car, ThingDef def, out string message)
        {
            Map map = car.Map;
            if (!def.IsResearchFinished)
            {
                message = "Strata_ShaftExtend_NeedsResearch".Translate(def.LabelCap);
                return false;
            }
            IntVec3 best = IntVec3.Invalid;
            float bestDist = float.MaxValue;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(car.Position, ShaftReach - 1f, useCenter: false))
            {
                if (!cell.InBounds(map) || car.OccupiedRect().Contains(cell))
                {
                    continue;
                }
                if (!GenConstruct.CanPlaceBlueprintAt(def, cell, Rot4.North, map).Accepted)
                {
                    continue;
                }
                float dist = cell.DistanceToSquared(car.Position);
                if (dist < bestDist)
                {
                    best = cell;
                    bestDist = dist;
                }
            }
            if (!best.IsValid)
            {
                message = "Strata_ShaftExtend_NoRoom".Translate();
                return false;
            }
            GenConstruct.PlaceBlueprintForBuild(def, best, map, Rot4.North, Faction.OfPlayer, null, null, null, true);
            message = null;
            return true;
        }
    }
}
