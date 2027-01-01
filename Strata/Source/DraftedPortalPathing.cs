using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Drafted click-to-move only sees the current map, so a sealed bunker with
    // its own stair (linked underground to an outside stair) reports "no path".
    // Jobs already hop portals; this mirrors that for player-ordered Goto:
    // down exit → cross the linked level → up a return stair that can reach
    // the click cell.
    public static class DraftedPortalPathing
    {
        private const int MaxExitCandidates = 12;
        private const int MaxReturnCandidates = 12;

        private enum Stage
        {
            EnterFirst = 0,
            CrossAndReturn = 1,
        }

        private enum FinishMode
        {
            GotoCell,
            LayDownBed,
            // After bunker bypass, enter the (previously unreachable) stair to
            // the bed's map — G1 → B1 → G1 near A1 stair → A1 → bed.
            EnterPortalToBedMap,
            // After the bunker bypass, enter the stair that had no path, then
            // hand the trip to PortalRelayChain (guard post, work, follow).
            EnterPortalThenRelay,
        }

        private class Route
        {
            public Map destMap;
            public IntVec3 destCell;
            public int returnPortalId;
            public Stage stage;
            public FinishMode finish;
            public int bedId;
            public int destPortalId; // stair toward bed map (EnterPortalToBedMap)
            public int bedMapId;
            public bool requireDrafted;
            public RelayPurpose handoff;
            public int handoffMapId;
        }

        private static readonly Dictionary<int, Route> routes = new Dictionary<int, Route>();

        // EnterPortal calls ClearPrioritizedWorkAndJobQueue AFTER OnEntered, so
        // any job we start/queue in NotifyPortalArrival is wiped. Continue on
        // the next tick instead (same reason RaidPursuit defers enrollment).
        private static readonly List<int> pendingContinue = new List<int>();

        internal static void ResetSession()
        {
            routes.Clear();
            pendingContinue.Clear();
        }

        public static bool HasDetour(Pawn pawn, IntVec3 destCell)
        {
            return TryFindDetour(pawn, destCell, out _, out _);
        }

        public static bool HasActiveRoute(Pawn pawn)
        {
            return pawn != null && routes.ContainsKey(pawn.thingIDNumber);
        }

        // Bed on another floor, but the stair to that floor is sealed off on this
        // map (closed room). Detour underground to a return stair that can reach
        // the upstairs entrance, then EnterPortal + PortalRelayChain to the bed.
        public static Job TryMakeCrossMapRestDetourJob(Pawn pawn, Building_Bed bed)
        {
            if (pawn == null || bed == null || !bed.Spawned || bed.Map == pawn.Map
                || !StrataPawnUtility.CanUseLevelPortals(pawn) || pawn.Drafted)
            {
                return null;
            }

            List<MapPortal> stairs = LevelGraph.FirstStepCandidates(pawn.Map, bed.Map);
            if (stairs == null || stairs.Count == 0)
            {
                return null;
            }

            MapPortal bestStair = null;
            MapPortal bestExit = null;
            MapPortal bestReturn = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < stairs.Count; i++)
            {
                MapPortal stair = stairs[i];
                if (stair == null || !stair.Spawned || stair.Map != pawn.Map
                    || StrataPortalUtility.IsSealedPortal(stair)
                    || StairPassage.ClosedTo(stair, pawn)
                    || !stair.IsEnterable(out _))
                {
                    continue;
                }

                // Reachable stairs are handled by TryRelayToMap.
                if (pawn.CanReach(stair, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }

                if (!TryFindDetour(pawn, stair.Position, out MapPortal exit, out MapPortal ret))
                {
                    continue;
                }

                float score = pawn.Position.DistanceTo(exit.Position)
                    + ret.Position.DistanceTo(stair.Position);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestStair = stair;
                    bestExit = exit;
                    bestReturn = ret;
                }
            }

            if (bestStair == null || bestExit == null || bestReturn == null)
            {
                return null;
            }

            routes[pawn.thingIDNumber] = new Route
            {
                destMap = pawn.Map,
                destCell = bestStair.Position,
                returnPortalId = bestReturn.thingIDNumber,
                stage = Stage.EnterFirst,
                finish = FinishMode.EnterPortalToBedMap,
                bedId = bed.thingIDNumber,
                destPortalId = bestStair.thingIDNumber,
                bedMapId = bed.Map.uniqueID,
                requireDrafted = false,
            };

            return MakeForcedJob(JobDefOf.EnterPortal, bestExit, pawn);
        }

        // Same-map cell behind walls. Undrafted jobs (guard post, work) use this
        // the same way a drafted click does.
        public static Job TryMakeSameMapDetourJob(Pawn pawn, IntVec3 destCell)
        {
            if (pawn == null || !destCell.IsValid)
            {
                return null;
            }

            return TryMakeDetourJob(
                pawn,
                destCell,
                FinishMode.GotoCell,
                bedId: -1,
                requireDrafted: false);
        }

        // Clicked stair has no path on this map. Detour, then enter it.
        public static Job TryMakeEnterPortalDetourJob(Pawn pawn, MapPortal portal)
        {
            if (pawn == null || portal == null || !portal.Spawned || portal.Map != pawn.Map)
            {
                return null;
            }

            if (pawn.CanReach(portal, PathEndMode.Touch, Danger.Deadly))
            {
                return null;
            }

            if (!TryFindDetour(pawn, portal.Position, out MapPortal exit, out MapPortal ret))
            {
                return null;
            }

            routes[pawn.thingIDNumber] = new Route
            {
                destMap = pawn.Map,
                destCell = portal.Position,
                returnPortalId = ret.thingIDNumber,
                stage = Stage.EnterFirst,
                finish = FinishMode.EnterPortalThenRelay,
                destPortalId = portal.thingIDNumber,
                requireDrafted = false,
                handoffMapId = -1,
            };

            return MakeForcedJob(JobDefOf.EnterPortal, exit, pawn);
        }

        // Stair to destMap exists but this pawn cannot walk to it. Detour to
        // that stair, then continue the relay (guard, work, follow).
        public static Job TryMakeCrossMapDetourJob(
            Pawn pawn,
            Map destMap,
            IntVec3 near,
            RelayPurpose purpose)
        {
            if (pawn == null || destMap == null || destMap == pawn.Map
                || !StrataPawnUtility.CanUseLevelPortals(pawn))
            {
                return null;
            }

            List<MapPortal> stairs = LevelGraph.FirstStepCandidates(pawn.Map, destMap);
            if (stairs == null || stairs.Count == 0)
            {
                return null;
            }

            MapPortal bestStair = null;
            MapPortal bestExit = null;
            MapPortal bestReturn = null;
            float bestScore = float.MaxValue;
            IntVec3 aim = near.IsValid && near.InBounds(destMap) ? near : IntVec3.Invalid;

            for (int i = 0; i < stairs.Count; i++)
            {
                MapPortal stair = stairs[i];
                if (stair == null || !stair.Spawned || stair.Map != pawn.Map
                    || StrataPortalUtility.IsSealedPortal(stair)
                    || StairPassage.ClosedTo(stair, pawn)
                    || !stair.IsEnterable(out _))
                {
                    continue;
                }

                if (pawn.CanReach(stair, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }

                if (!TryFindDetour(pawn, stair.Position, out MapPortal exit, out MapPortal ret))
                {
                    continue;
                }

                float score = pawn.Position.DistanceTo(exit.Position)
                    + ret.Position.DistanceTo(stair.Position);
                if (aim.IsValid)
                {
                    IntVec3 land = stair.GetDestinationLocation();
                    if (land.IsValid)
                    {
                        score += land.DistanceTo(aim);
                    }
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestStair = stair;
                    bestExit = exit;
                    bestReturn = ret;
                }
            }

            if (bestStair == null || bestExit == null || bestReturn == null)
            {
                return null;
            }

            routes[pawn.thingIDNumber] = new Route
            {
                destMap = pawn.Map,
                destCell = aim.IsValid ? aim : bestStair.Position,
                returnPortalId = bestReturn.thingIDNumber,
                stage = Stage.EnterFirst,
                finish = FinishMode.EnterPortalThenRelay,
                destPortalId = bestStair.thingIDNumber,
                requireDrafted = false,
                handoff = purpose,
                handoffMapId = destMap.uniqueID,
            };

            return MakeForcedJob(JobDefOf.EnterPortal, bestExit, pawn);
        }

        // Float-menu Goto snaps unreachable clicks to the nearest walkable cell
        // (the wall). Recover a standable cell in the clicked region for detours.
        public static IntVec3 ResolveIntendedDest(Pawn pawn, IntVec3 clickCell, IntVec3 gotoLoc)
        {
            Map map = pawn?.Map;
            if (map == null)
            {
                return gotoLoc;
            }

            IntVec3 intended = clickCell.IsValid && clickCell.InBounds(map) ? clickCell : gotoLoc;
            if (!intended.Standable(map))
            {
                IntVec3 near = CellFinder.StandableCellNear(intended, map, 2.9f);
                if (near.IsValid)
                {
                    intended = near;
                }
            }

            return intended.IsValid ? intended : gotoLoc;
        }

        public static bool TryOrderDetour(Pawn pawn, IntVec3 destCell)
        {
            Job job = TryMakeDetourJob(
                pawn,
                destCell,
                FinishMode.GotoCell,
                bedId: -1,
                requireDrafted: true);
            if (job == null)
            {
                return false;
            }

            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            return true;
        }

        // Undrafted sleep: same-map bed behind walls, reachable only via linked stairs.
        public static Job TryMakeRestDetourJob(Pawn pawn, Building_Bed bed)
        {
            if (pawn == null || bed == null || !bed.Spawned || bed.Map != pawn.Map)
            {
                return null;
            }

            return TryMakeDetourJob(
                pawn,
                bed.Position,
                FinishMode.LayDownBed,
                bed.thingIDNumber,
                requireDrafted: false);
        }

        private static Job TryMakeDetourJob(
            Pawn pawn,
            IntVec3 destCell,
            FinishMode finish,
            int bedId,
            bool requireDrafted)
        {
            if (requireDrafted && !pawn.Drafted)
            {
                return null;
            }

            if (!TryFindDetour(pawn, destCell, out MapPortal exit, out MapPortal ret))
            {
                return null;
            }

            routes[pawn.thingIDNumber] = new Route
            {
                destMap = pawn.Map,
                destCell = destCell,
                returnPortalId = ret.thingIDNumber,
                stage = Stage.EnterFirst,
                finish = finish,
                bedId = bedId,
                requireDrafted = requireDrafted,
            };

            return MakeForcedJob(JobDefOf.EnterPortal, exit, pawn);
        }

        // Called from stair/elevator OnEntered — only schedules work; jobs start
        // next tick after EnterPortal finishes clearing the queue.
        public static void NotifyPortalArrival(Pawn pawn)
        {
            if (pawn == null || !routes.ContainsKey(pawn.thingIDNumber))
            {
                return;
            }

            if (!pendingContinue.Contains(pawn.thingIDNumber))
            {
                pendingContinue.Add(pawn.thingIDNumber);
            }
        }

        internal static void TickMap(Map map)
        {
            if (map == null || pendingContinue.Count == 0)
            {
                return;
            }

            for (int i = pendingContinue.Count - 1; i >= 0; i--)
            {
                int id = pendingContinue[i];
                Pawn pawn = StrataPortalUtility.FindSpawnedPawnOn(map, id);
                if (pawn == null)
                {
                    continue;
                }

                pendingContinue.RemoveAt(i);
                ContinueRoute(id);
            }
        }

        private static void ContinueRoute(int pawnId)
        {
            if (!routes.TryGetValue(pawnId, out Route route))
            {
                return;
            }

            Pawn pawn = FindPawn(pawnId);
            if (pawn?.jobs == null || !pawn.Spawned || pawn.Downed || pawn.Dead
                || (route.requireDrafted && !pawn.Drafted))
            {
                routes.Remove(pawnId);
                return;
            }

            // The pawn arrived and went straight for food, bed or joy: an
            // undrafted errand must not pull it off the meal (it starved
            // riding the stairs). Drop the route; the job giver can make a
            // fresh one later.
            if (!route.requireDrafted && route.finish != FinishMode.LayDownBed
                && route.finish != FinishMode.EnterPortalToBedMap
                && pawn.CurJobDef != null && NeedsBreak.IsNeedJob(pawn.CurJobDef))
            {
                routes.Remove(pawnId);
                return;
            }

            if (route.stage == Stage.EnterFirst)
            {
                MapPortal ret = FindPortalAnywhere(route.returnPortalId);
                if (ret == null || !ret.Spawned || !ret.IsEnterable(out _)
                    || StrataPortalUtility.IsSealedPortal(ret)
                    || StairPassage.ClosedTo(ret, pawn)
                    || LevelGraph.OtherMapSafe(ret) != route.destMap)
                {
                    routes.Remove(pawnId);
                    return;
                }

                // Return stair is further along: take the next stair toward
                // its floor and continue on arrival.
                if (ret.Map != pawn.Map)
                {
                    MapPortal step = pawn.Map == route.destMap
                        ? null
                        : LevelGraph.BestFirstStep(pawn.Map, ret.Map, pawn.Position, pawn, ret.Position);
                    if (step == null || LevelGraph.OtherMapSafe(step) == route.destMap
                        || !pawn.CanReach(step, PathEndMode.Touch, Danger.Deadly))
                    {
                        routes.Remove(pawnId);
                        return;
                    }
                    pawn.jobs.StartJob(MakeForcedJob(JobDefOf.Goto, step, pawn), JobCondition.InterruptForced);
                    pawn.jobs.jobQueue.EnqueueFirst(MakeForcedJob(JobDefOf.EnterPortal, step, pawn), JobTag.Misc);
                    return;
                }

                route.stage = Stage.CrossAndReturn;
                Job go = MakeForcedJob(JobDefOf.Goto, ret, pawn);
                Job enter = MakeForcedJob(JobDefOf.EnterPortal, ret, pawn);
                pawn.jobs.StartJob(go, JobCondition.InterruptForced);
                pawn.jobs.jobQueue.EnqueueFirst(enter, JobTag.Misc);
                return;
            }

            if (route.stage == Stage.CrossAndReturn)
            {
                routes.Remove(pawnId);
                if (pawn.Map != route.destMap)
                {
                    return;
                }

                if (route.finish == FinishMode.LayDownBed)
                {
                    Building_Bed bed = FindBedById(pawn.Map, route.bedId)
                        ?? pawn.ownership?.OwnedBed
                        ?? RestUtility.FindBedFor(pawn);
                    if (bed == null
                        || bed.Map != pawn.Map
                        || !RestUtility.CanUseBedNow(bed, pawn, checkSocialProperness: true)
                        || !pawn.CanReach(bed, PathEndMode.OnCell, Danger.Deadly))
                    {
                        return;
                    }

                    pawn.jobs.StartJob(
                        JobMaker.MakeJob(JobDefOf.LayDown, bed),
                        JobCondition.InterruptForced);
                    return;
                }

                if (route.finish == FinishMode.EnterPortalThenRelay)
                {
                    MapPortal stair = FindPortalById(pawn.Map, route.destPortalId);
                    if (stair == null || !stair.Spawned || !stair.IsEnterable(out _)
                        || StrataPortalUtility.IsSealedPortal(stair)
                        || StairPassage.ClosedTo(stair, pawn)
                        || !pawn.CanReach(stair, PathEndMode.Touch, Danger.Deadly))
                    {
                        return;
                    }

                    Map handoffMap = route.handoffMapId > 0 ? FindMapById(route.handoffMapId) : null;
                    if (handoffMap != null && handoffMap != pawn.Map)
                    {
                        PortalRelayChain.Mark(
                            pawn,
                            handoffMap,
                            route.handoff,
                            preferArrivalNear: route.destCell);
                    }

                    pawn.jobs.StartJob(
                        MakeForcedJob(JobDefOf.EnterPortal, stair, pawn),
                        JobCondition.InterruptForced);
                    return;
                }

                if (route.finish == FinishMode.EnterPortalToBedMap)
                {
                    MapPortal stair = FindPortalById(pawn.Map, route.destPortalId);
                    Map bedMap = FindMapById(route.bedMapId);
                    Building_Bed bed = bedMap != null
                        ? FindBedById(bedMap, route.bedId)
                        : null;
                    bed ??= pawn.ownership?.OwnedBed;

                    if (stair == null || !stair.Spawned || !stair.IsEnterable(out _)
                        || StrataPortalUtility.IsSealedPortal(stair)
                        || StairPassage.ClosedTo(stair, pawn)
                        || !pawn.CanReach(stair, PathEndMode.Touch, Danger.Deadly)
                        || bedMap == null || bed == null)
                    {
                        return;
                    }

                    PortalRelayChain.Mark(pawn, bedMap, RelayPurpose.Rest, bed);
                    pawn.jobs.StartJob(
                        MakeForcedJob(JobDefOf.EnterPortal, stair, pawn),
                        JobCondition.InterruptForced);
                    return;
                }

                if (!ReachabilityUtility.CanReach(pawn, route.destCell, PathEndMode.OnCell, Danger.Deadly))
                {
                    return;
                }

                Job go = MakeForcedJob(JobDefOf.Goto, route.destCell, pawn);
                pawn.jobs.StartJob(go, JobCondition.InterruptForced);
            }
        }

        private static Map FindMapById(int uniqueId)
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i].uniqueID == uniqueId)
                {
                    return maps[i];
                }
            }

            return null;
        }

        private static Building_Bed FindBedById(Map map, int thingId)
        {
            if (map == null || thingId <= 0)
            {
                return null;
            }

            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Bed))
            {
                if (thing is Building_Bed bed && bed.thingIDNumber == thingId)
                {
                    return bed;
                }
            }

            return null;
        }

        private static Job MakeForcedJob(JobDef def, LocalTargetInfo target, Pawn pawn)
        {
            Job job = JobMaker.MakeJob(def, target);
            job.playerForced = true;
            if (pawn.Drafted)
            {
                job.locomotionUrgency = LocomotionUrgency.Sprint;
            }

            return job;
        }

        private static Pawn FindPawn(int thingId)
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                IReadOnlyList<Pawn> pawns = maps[i].mapPawns.AllPawnsSpawned;
                for (int j = 0; j < pawns.Count; j++)
                {
                    if (pawns[j].thingIDNumber == thingId)
                    {
                        return pawns[j];
                    }
                }
            }

            return null;
        }

        private static bool TryFindDetour(
            Pawn pawn,
            IntVec3 destCell,
            out MapPortal bestExit,
            out MapPortal bestReturn)
        {
            bestExit = null;
            bestReturn = null;
            if (pawn?.Map == null || !pawn.Spawned || pawn.Downed
                || !destCell.IsValid || !destCell.InBounds(pawn.Map))
            {
                return false;
            }

            // Surface path already works — leave that to vanilla.
            if (ReachabilityUtility.CanReach(pawn, destCell, PathEndMode.OnCell, Danger.Deadly))
            {
                return false;
            }

            Map map = pawn.Map;
            if (!LevelGraph.AnyLinkFrom(map))
            {
                return false;
            }

            float bestScore = float.MaxValue;
            int exitsChecked = 0;
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing is not MapPortal exit || !exit.Spawned)
                {
                    continue;
                }

                if (StrataPortalUtility.IsSealedPortal(exit) || StairPassage.ClosedTo(exit, pawn) || !exit.IsEnterable(out _))
                {
                    continue;
                }

                Map mid = LevelGraph.OtherMapSafe(exit);
                if (mid == null)
                {
                    continue;
                }

                if (!pawn.CanReach(exit, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }

                IntVec3 midArrive = LevelGraph.LandingCell(exit, mid);
                if (!midArrive.IsValid || !midArrive.InBounds(mid))
                {
                    continue;
                }

                if (++exitsChecked > MaxExitCandidates)
                {
                    break;
                }

                // The return stair can be on the floor below the exit or on
                // any floor past it (drafted orders across several floors).
                // Floors past it add the cheapest route there.
                int returnsChecked = 0;
                foreach ((MapPortal ret, IntVec3 retArrive, float beyond) in ReturnCandidates(mid, midArrive, map))
                {
                    if (ret == exit)
                    {
                        continue;
                    }

                    if (StrataPortalUtility.IsSealedPortal(ret) || StairPassage.ClosedTo(ret, pawn) || !ret.IsEnterable(out _))
                    {
                        continue;
                    }

                    // Same destination map (the bunker bypass case): return
                    // stair lands somewhere that can walk to the click cell.
                    if (LevelGraph.OtherMapSafe(ret) != map)
                    {
                        continue;
                    }

                    IntVec3 backArrive = LevelGraph.LandingCell(ret, map);
                    if (!backArrive.IsValid || !backArrive.InBounds(map))
                    {
                        continue;
                    }

                    if (!map.reachability.CanReach(
                            backArrive,
                            destCell,
                            PathEndMode.OnCell,
                            TraverseParms.For(TraverseMode.PassDoors)))
                    {
                        continue;
                    }

                    if (!ret.Map.reachability.CanReach(
                            retArrive,
                            ret,
                            PathEndMode.Touch,
                            TraverseParms.For(TraverseMode.PassDoors)))
                    {
                        continue;
                    }

                    if (++returnsChecked > MaxReturnCandidates)
                    {
                        break;
                    }

                    float score = pawn.Position.DistanceTo(exit.Position)
                        + beyond
                        + retArrive.DistanceTo(ret.Position)
                        + backArrive.DistanceTo(destCell);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestExit = exit;
                        bestReturn = ret;
                    }
                }
            }

            return bestExit != null && bestReturn != null;
        }

        // Portals that could take the pawn back to 'home': first on the floor
        // the exit lands on, then on floors further along (never 'home'
        // itself), each with where the pawn arrives on that floor and the
        // route cost to get there from the exit's landing.
        private static IEnumerable<(MapPortal ret, IntVec3 arrive, float beyond)> ReturnCandidates(
            Map mid, IntVec3 midArrive, Map home)
        {
            foreach (Thing thing in mid.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing is MapPortal ret && ret.Spawned)
                {
                    yield return (ret, midArrive, 0f);
                }
            }
            List<LevelGraph.LevelLink> links = LevelGraph.ReachableLevels(mid);
            for (int i = 0; i < links.Count; i++)
            {
                LevelGraph.LevelLink link = links[i];
                if (link.map == null || link.map == home || link.map == mid
                    || LevelGraph.OtherMapSafe(link.firstStep) == home
                    || !mid.reachability.CanReach(midArrive, link.firstStep, PathEndMode.Touch,
                        TraverseParms.For(TraverseMode.PassDoors)))
                {
                    continue;
                }
                IntVec3 arrive = link.arrivalCell.IsValid ? link.arrivalCell : midArrive;
                float beyond = midArrive.DistanceTo(link.firstStep.Position) + link.travelCost;
                foreach (Thing thing in link.map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
                {
                    if (thing is MapPortal ret && ret.Spawned)
                    {
                        yield return (ret, arrive, beyond);
                    }
                }
            }
        }

        private static MapPortal FindPortalById(Map map, int thingId)
        {
            if (map == null)
            {
                return null;
            }

            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing is MapPortal portal && portal.thingIDNumber == thingId)
                {
                    return portal;
                }
            }

            return null;
        }

        internal static List<CrossFloorRouteRecord> CaptureRoutes()
        {
            var saved = new List<CrossFloorRouteRecord>(routes.Count);
            foreach (KeyValuePair<int, Route> pair in routes)
            {
                Route route = pair.Value;
                saved.Add(new CrossFloorRouteRecord
                {
                    pawnId = pair.Key,
                    destMapId = route.destMap?.uniqueID ?? -1,
                    destCell = route.destCell,
                    returnPortalId = route.returnPortalId,
                    stage = (int)route.stage,
                    finish = (int)route.finish,
                    bedId = route.bedId,
                    destPortalId = route.destPortalId,
                    bedMapId = route.bedMapId,
                    requireDrafted = route.requireDrafted,
                    handoff = route.handoff,
                    handoffMapId = route.handoffMapId,
                });
            }
            return saved;
        }

        // Called from LoadedGame, after session reset has cleared this dictionary.
        internal static void RestoreRoutes(List<CrossFloorRouteRecord> saved)
        {
            if (saved == null || saved.Count == 0)
            {
                return;
            }

            for (int i = 0; i < saved.Count; i++)
            {
                CrossFloorRouteRecord record = saved[i];
                if (record == null)
                {
                    continue;
                }
                Pawn pawn = FindPawn(record.pawnId);
                Map dest = FindMapById(record.destMapId);
                if (pawn == null || pawn.Dead || dest == null)
                {
                    continue;
                }
                if (record.returnPortalId > 0 && FindPortalAnywhere(record.returnPortalId) == null)
                {
                    continue;
                }
                if (record.destPortalId > 0 && FindPortalAnywhere(record.destPortalId) == null)
                {
                    continue;
                }
                if (record.bedId > 0 && !BedStillExists(record))
                {
                    continue;
                }
                if (!System.Enum.IsDefined(typeof(Stage), record.stage)
                    || !System.Enum.IsDefined(typeof(FinishMode), record.finish))
                {
                    continue;
                }

                var stage = (Stage)record.stage;
                routes[pawn.thingIDNumber] = new Route
                {
                    destMap = dest,
                    destCell = record.destCell,
                    returnPortalId = record.returnPortalId,
                    stage = stage,
                    finish = (FinishMode)record.finish,
                    bedId = record.bedId,
                    destPortalId = record.destPortalId,
                    bedMapId = record.bedMapId,
                    requireDrafted = record.requireDrafted,
                    handoff = record.handoff,
                    handoffMapId = record.handoffMapId,
                };

                // EnterFirst on the middle floor, or back on the destination
                // waiting for the finish job. Jobs still in the pawn's queue
                // (walking to the first stair) are left to vanilla.
                bool resume = (stage == Stage.EnterFirst && pawn.Map != dest)
                    || (stage == Stage.CrossAndReturn && pawn.Map == dest);
                if (resume && !pendingContinue.Contains(pawn.thingIDNumber))
                {
                    pendingContinue.Add(pawn.thingIDNumber);
                }
            }
        }

        private static bool BedStillExists(CrossFloorRouteRecord record)
        {
            Map bedMap = record.bedMapId > 0 ? FindMapById(record.bedMapId) : null;
            if (bedMap != null && FindBedById(bedMap, record.bedId) != null)
            {
                return true;
            }
            Map dest = FindMapById(record.destMapId);
            return FindBedById(dest, record.bedId) != null;
        }

        private static MapPortal FindPortalAnywhere(int thingId)
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                MapPortal portal = FindPortalById(maps[i], thingId);
                if (portal != null)
                {
                    return portal;
                }
            }
            return null;
        }
    }
}
