using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Treats portal-linked maps as a graph of base levels. Stateless: rebuilt on
    // demand from spawned portals, so there is nothing extra to save or load.
    public static class LevelGraph
    {
        // Reusable buffers; game logic is single-threaded.
        private static readonly Queue<Map> openQueue = new Queue<Map>();
        private static readonly HashSet<Map> reachesVisited = new HashSet<Map>();
        private static readonly Queue<Map> reachesQueue = new Queue<Map>();

        // ComponentPortals scratch. Each map keeps its own result list so a
        // nested call for a different floor cannot clear the list being walked.
        private static readonly HashSet<Map> bfsVisited = new HashSet<Map>();

        // Cached first-step portal lists per (from, target). Pawn position still
        // picks the nearest candidate at call time; topology is shared by all bots.
        private static int graphEpoch;
        private static readonly Dictionary<long, RouteCacheEntry> routeCache = new Dictionary<long, RouteCacheEntry>();

        // One cached BFS result per map, reused until portal topology changes.
        // Callers must not add, remove, or sort the returned list. Sort a copy.
        // Walk costs come from the pathfinder, and walls change without the
        // portal topology changing, so both caches also expire after
        // LevelWalkCost.RefreshTicks.
        private static int reachableEpoch = -1;
        private static int reachableTick;
        private static readonly Dictionary<int, List<LevelLink>> reachableByMapId =
            new Dictionary<int, List<LevelLink>>();
        private static readonly List<LevelLink> emptyLinks = new List<LevelLink>();

        // CostAfter per (portal, target), valid until the topology changes.
        private static int costAfterEpoch = -1;
        private static int costAfterTick;
        private static readonly Dictionary<long, float> costAfter = new Dictionary<long, float>();

        // AnyLinkFrom is hit from many Harmony postfixes; cache per map until
        // InvalidateCache (portal spawn/despawn) bumps graphEpoch.
        private static int anyLinkEpoch = -1;
        private static readonly Dictionary<int, bool> anyLinkByMapId = new Dictionary<int, bool>();

        private struct RouteCacheEntry
        {
            public int epoch;
            public int fromPortalHash;
            public List<MapPortal> portals;
        }

        public struct LevelLink
        {
            public Map map;          // a level reachable from the start map
            public MapPortal firstStep; // the portal to take first from the start map
            public int depth;        // number of stairwells between here and there
            public IntVec3 arrivalCell; // where a pawn lands on that level (last leg's exit)
            public float travelCost; // walk between portals on the floors in between plus each ride
        }

        // Bumped whenever portal topology changes; callers key their own caches on it.
        internal static int Epoch => graphEpoch;

        internal static void InvalidateCache()
        {
            graphEpoch++;
            routeCache.Clear();
            reachableEpoch = -1;
            reachableByMapId.Clear();
            costAfterEpoch = -1;
            LevelWalkCost.Clear();
            anyLinkByMapId.Clear();
            anyLinkEpoch = graphEpoch;
        }

        // Only Strata shafts and VQE vault ramps under a player home
        // (VqeVaultLinks) count as level links by default. Foreign portals
        // (Anomaly undercaves, Deep And Deeper caves, other pocket-map mods)
        // would otherwise pull relays/alerts into maps that are not base floors
        // — opt back in via mod settings for cross-mod relay coverage.
        public static bool IsLevelPortal(MapPortal portal)
        {
            if (portal == null)
            {
                return false;
            }
            if (CompStrataShaftLinkInjector.IsStrataPortalDef(portal.def))
            {
                return true;
            }
            if (VqeVaultLinks.IsVaultPortal(portal))
            {
                // Vaults follow their own setting, not the foreign-portal one.
                return VqeVaultLinks.CountsAsLevel(portal);
            }
            return StrataMod.Settings != null && StrataMod.Settings.foreignPortalLevelsEnabled;
        }

        public static bool AnyLinkFrom(Map map)
        {
            if (map == null)
            {
                return false;
            }
            if (anyLinkEpoch != graphEpoch)
            {
                anyLinkByMapId.Clear();
                anyLinkEpoch = graphEpoch;
            }
            if (anyLinkByMapId.TryGetValue(map.uniqueID, out bool cached))
            {
                return cached;
            }
            bool result = ComputeAnyLinkFrom(map);
            anyLinkByMapId[map.uniqueID] = result;
            return result;
        }

        private static bool ComputeAnyLinkFrom(Map map)
        {
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing is MapPortal portal && IsLevelPortal(portal) && OtherMapSafe(portal) != null)
                {
                    return true;
                }
            }
            return false;
        }

        // All levels reachable from 'from', cheapest first, each paired with the
        // first portal to walk into. Cost is the walk between portals on the
        // floors in between plus each ride (LevelPathSearch); the walk to the
        // first portal is left out because it depends on the pawn. Cached per
        // map until InvalidateCache. Do not mutate it; LevelRoleUtility sorts a copy.
        public static List<LevelLink> ReachableLevels(Map from)
        {
            if (from == null)
            {
                return emptyLinks;
            }
            int now = LevelWalkCost.Now;
            if (reachableEpoch != graphEpoch || now - reachableTick >= LevelWalkCost.RefreshTicks)
            {
                reachableByMapId.Clear();
                reachableEpoch = graphEpoch;
                reachableTick = now;
            }
            if (reachableByMapId.TryGetValue(from.uniqueID, out List<LevelLink> cached))
            {
                return cached;
            }

            List<MapPortal> component = ComponentPortals(from);
            var built = new List<LevelLink>();
            if (component.Count > 0)
            {
                LevelPathSearch.Portal[] nav = ToNav(component);
                List<LevelPathSearch.Route> routes = LevelPathSearch.FromMap(nav, from.uniqueID,
                    (u, v) => LevelWalkCost.Between(component[u], component[v]));
                for (int i = 0; i < routes.Count; i++)
                {
                    LevelPathSearch.Route route = routes[i];
                    MapPortal last = component[route.lastPortal];
                    built.Add(new LevelLink
                    {
                        map = OtherMapSafe(last),
                        firstStep = component[route.firstPortal],
                        depth = route.hops,
                        arrivalCell = LandingCell(last, OtherMapSafe(last)),
                        travelCost = route.cost,
                    });
                }
            }

            reachableByMapId[from.uniqueID] = built;
            return built;
        }

        // Walking cost from a portal's landing to 'target' along the cheapest
        // route, 0 when the portal lands on 'target', -1 when it cannot get there.
        public static float CostAfter(MapPortal portal, Map target)
        {
            Map other = OtherMapSafe(portal);
            if (other == null || target == null)
            {
                return -1f;
            }
            if (other == target)
            {
                return 0f;
            }
            long key = ((long)portal.thingIDNumber << 32) | (uint)target.uniqueID;
            int now = LevelWalkCost.Now;
            if (costAfterEpoch != graphEpoch || now - costAfterTick >= LevelWalkCost.RefreshTicks)
            {
                costAfter.Clear();
                costAfterEpoch = graphEpoch;
                costAfterTick = now;
            }
            if (costAfter.TryGetValue(key, out float cachedCost))
            {
                return cachedCost;
            }

            float result = -1f;
            List<MapPortal> component = ComponentPortals(other);
            IntVec3 arrival = LandingCell(portal, other);
            if (component.Count > 0 && arrival.IsValid)
            {
                List<LevelPathSearch.Route> routes = LevelPathSearch.FromCell(
                    ToNav(component), other.uniqueID, arrival.x, arrival.z,
                    (u, v) => LevelWalkCost.Between(component[u], component[v]));
                for (int i = 0; i < routes.Count; i++)
                {
                    if (routes[i].map == target.uniqueID)
                    {
                        result = routes[i].cost;
                        break;
                    }
                }
            }
            costAfter[key] = result;
            return result;
        }

        // Every level portal on maps linked to 'start', in a stable order.
        private static List<MapPortal> ComponentPortals(Map start)
        {
            var portals = new List<MapPortal>();
            bfsVisited.Clear();
            bfsVisited.Add(start);
            openQueue.Clear();
            openQueue.Enqueue(start);
            while (openQueue.Count > 0)
            {
                Map current = openQueue.Dequeue();
                foreach (Thing thing in current.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
                {
                    if (!(thing is MapPortal portal) || !IsLevelPortal(portal))
                    {
                        continue;
                    }
                    Map other = OtherMapSafe(portal);
                    if (other == null)
                    {
                        continue;
                    }
                    portals.Add(portal);
                    if (bfsVisited.Add(other))
                    {
                        openQueue.Enqueue(other);
                    }
                }
            }
            return portals;
        }

        private static LevelPathSearch.Portal[] ToNav(List<MapPortal> portals)
        {
            var nav = new LevelPathSearch.Portal[portals.Count];
            for (int i = 0; i < portals.Count; i++)
            {
                MapPortal portal = portals[i];
                IntVec3 arrival = portal.GetDestinationLocation();
                nav[i] = new LevelPathSearch.Portal
                {
                    id = portal.thingIDNumber,
                    map = portal.Map.uniqueID,
                    x = portal.Position.x,
                    z = portal.Position.z,
                    otherMap = OtherMapSafe(portal).uniqueID,
                    arrivalX = arrival.IsValid ? arrival.x : portal.Position.x,
                    arrivalZ = arrival.IsValid ? arrival.z : portal.Position.z,
                    rideCost = IsElevator(portal) ? LevelPathSearch.ElevatorRideCost : LevelPathSearch.StairRideCost,
                };
            }
            return nav;
        }

        // By type, not power, so the cached graph does not depend on the grid.
        // BestFirstStep still favours a powered elevator for the first leg.
        private static bool IsElevator(MapPortal portal)
        {
            return portal is Building_ElevatorDown || portal is Building_ElevatorUp
                || portal is Building_ElevatorBuildUp || portal is Building_ElevatorBuildUpLanding;
        }

        // A list the caller may sort. The cached ReachableLevels list must stay
        // in BFS order for every other reader.
        public static List<LevelLink> CopyLinks(IReadOnlyList<LevelLink> links)
        {
            if (links == null || links.Count == 0)
            {
                return emptyLinks;
            }
            var copy = new List<LevelLink>(links.Count);
            for (int i = 0; i < links.Count; i++)
            {
                copy.Add(links[i]);
            }
            return copy;
        }

        // The best portal on 'from' for a pawn heading toward 'target': among
        // first steps whose subtree actually reaches the target, prefer the
        // shortest walk for that pawn, with a bonus for powered elevators so
        // haulers ride instead of taking the long stairs.
        // When 'pawn' is set, only portals that pawn can reach are returned
        // (sealed-off A1 stairs behind a closed room are skipped).
        // When preferArrivalNear is set on 'target', prefer stairs whose landing
        // can actually walk to that cell — otherwise a nearer entrance can dump
        // the pawn into a disconnected dig (empty "new" shaft vs the real room).
        // Falls back to any enterable shaft if none can reach the preferred cell.
        public static MapPortal BestFirstStep(
            Map from,
            Map target,
            IntVec3 pawnPos,
            Pawn pawn = null,
            IntVec3 preferArrivalNear = default)
        {
            if (from == null || target == null)
            {
                return null;
            }
            List<MapPortal> candidates = GetRouteCandidates(from, target);
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            bool prefer = preferArrivalNear.IsValid && preferArrivalNear.InBounds(target);
            if (prefer)
            {
                MapPortal reachableLanding = PickBestFirstStep(
                    candidates, from, target, pawnPos, pawn, preferArrivalNear, requireArrivalReach: true);
                if (reachableLanding != null)
                {
                    return reachableLanding;
                }
            }

            return PickBestFirstStep(
                candidates, from, target, pawnPos, pawn, preferArrivalNear, requireArrivalReach: false);
        }

        // Like BestFirstStep, but never falls back to a shaft whose landing cannot
        // walk to preferArrivalNear (haul / force-build must not pick open ancient
        // stairs into a sealed rock bubble while the real stockpile is elsewhere).
        public static MapPortal BestFirstStepRequiringArrival(
            Map from,
            Map target,
            IntVec3 pawnPos,
            Pawn pawn,
            IntVec3 preferArrivalNear)
        {
            if (from == null || target == null
                || !preferArrivalNear.IsValid || !preferArrivalNear.InBounds(target))
            {
                return null;
            }
            List<MapPortal> candidates = GetRouteCandidates(from, target);
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }
            return PickBestFirstStep(
                candidates, from, target, pawnPos, pawn, preferArrivalNear, requireArrivalReach: true);
        }

        private static MapPortal PickBestFirstStep(
            List<MapPortal> candidates,
            Map from,
            Map target,
            IntVec3 pawnPos,
            Pawn pawn,
            IntVec3 preferArrivalNear,
            bool requireArrivalReach)
        {
            bool prefer = preferArrivalNear.IsValid && preferArrivalNear.InBounds(target);
            MapPortal best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                MapPortal portal = candidates[i];
                if (portal == null || !portal.Spawned || portal.Map != from)
                {
                    continue;
                }
                if (pawn != null && !pawn.CanReach(portal, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }
                if (pawn != null && !StrataPawnUtility.PortalInAllowedArea(pawn, portal))
                {
                    continue;
                }

                CompElevatorControls controls = CompElevatorControls.On(portal);
                if (controls != null && controls.HoldAtLevel)
                {
                    Map heldOther = OtherMapSafe(portal);
                    if (heldOther != target)
                    {
                        continue;
                    }
                }

                float walk = pawnPos.IsValid ? pawnPos.DistanceTo(portal.Position) : 1f;
                if (IsPoweredElevator(portal))
                {
                    walk *= 0.6f;
                }
                if (controls != null)
                {
                    walk *= 1f - 0.08f * controls.FloorPriority;
                }

                float score = walk;
                Map other = OtherMapSafe(portal);
                if (other != target)
                {
                    // Through another floor: count the walk and rides still ahead,
                    // so a near stair with a long way round loses to the right shaft.
                    float after = CostAfter(portal, target);
                    if (after < 0f)
                    {
                        continue;
                    }
                    score += after;
                }
                if (prefer && other == target)
                {
                    IntVec3 arrival = LandingCell(portal, target);
                    if (!arrival.IsValid || !arrival.InBounds(target))
                    {
                        continue;
                    }

                    bool landsWithPath = target.reachability.CanReach(
                        arrival,
                        preferArrivalNear,
                        PathEndMode.OnCell,
                        TraverseParms.For(TraverseMode.PassDoors, Danger.Deadly, canBashDoors: false));
                    if (requireArrivalReach && !landsWithPath)
                    {
                        continue;
                    }

                    // Landing next to the real job site beats a short walk to the wrong shaft.
                    score = preferArrivalNear.DistanceTo(arrival) + walk * 0.25f;
                    if (!landsWithPath)
                    {
                        score += 10000f;
                    }
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = portal;
                }
            }
            return best;
        }

        // All first-step portals toward target (reachable or not). Used when a
        // sealed room blocks the A1 stair and we need a B1 detour to reach it.
        public static List<MapPortal> FirstStepCandidates(Map from, Map target)
        {
            return GetRouteCandidates(from, target) ?? new List<MapPortal>();
        }

        private static List<MapPortal> GetRouteCandidates(Map from, Map target)
        {
            long key = RouteKey(from, target);
            int portalHash = PortalTopologyHash(from);
            if (routeCache.TryGetValue(key, out RouteCacheEntry entry)
                && entry.epoch == graphEpoch
                && entry.fromPortalHash == portalHash
                && entry.portals != null)
            {
                return entry.portals;
            }

            var candidates = new List<MapPortal>();
            foreach (Thing thing in from.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (!(thing is MapPortal portal) || !portal.Spawned || !IsLevelPortal(portal))
                {
                    continue;
                }
                Map other = OtherMapSafe(portal);
                if (other == null || (other != target && !Reaches(other, target, from)))
                {
                    continue;
                }
                candidates.Add(portal);
            }

            routeCache[key] = new RouteCacheEntry
            {
                epoch = graphEpoch,
                fromPortalHash = portalHash,
                portals = candidates,
            };
            return candidates;
        }

        private static long RouteKey(Map from, Map target)
        {
            return ((long)from.uniqueID << 32) | (uint)target.uniqueID;
        }

        private static int PortalTopologyHash(Map map)
        {
            int hash = map.uniqueID;
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing is MapPortal portal && portal.Spawned && IsLevelPortal(portal))
                {
                    hash = Gen.HashCombineInt(hash, portal.thingIDNumber);
                }
            }
            return hash;
        }

        private static bool IsPoweredElevator(MapPortal portal)
        {
            // Return landings are always free (nobody gets trapped).
            if (portal is Building_ElevatorUp || portal is Building_ElevatorBuildUpLanding)
            {
                return true;
            }
            // Powered checks the grid's real energy state; the shaft transmitter's
            // PowerOn is forced true whenever wired.
            if (portal is Building_ElevatorDown elevator && elevator.Powered)
            {
                return true;
            }
            return portal is Building_ElevatorBuildUp tower && tower.Powered;
        }

        // Whether 'target' is reachable from 'start' without passing back
        // through 'exclude'. Small graphs; plain BFS.
        private static bool Reaches(Map start, Map target, Map exclude)
        {
            if (start == target)
            {
                return true;
            }
            reachesVisited.Clear();
            reachesVisited.Add(start);
            reachesVisited.Add(exclude);
            reachesQueue.Clear();
            reachesQueue.Enqueue(start);
            while (reachesQueue.Count > 0)
            {
                Map current = reachesQueue.Dequeue();
                foreach (Thing thing in current.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
                {
                    Map other = thing is MapPortal portal && IsLevelPortal(portal)
                        ? OtherMapSafe(portal) : null;
                    if (other == null || !reachesVisited.Add(other))
                    {
                        continue;
                    }
                    if (other == target)
                    {
                        return true;
                    }
                    reachesQueue.Enqueue(other);
                }
            }
            return false;
        }

        // The linked map on the far side of a portal, without ever triggering
        // pocket map generation.
        // Where a pawn stands after taking 'portal' onto 'other'. Vanilla moves
        // the pawn to the nearest standable cell when the landing itself is
        // solid (VQE's 7x5 vault ramps), so reach checks must start there too.
        internal static IntVec3 LandingCell(MapPortal portal, Map other)
        {
            IntVec3 cell = portal.GetDestinationLocation();
            if (other == null || !cell.IsValid || !cell.InBounds(other) || cell.Walkable(other)
                || Current.ProgramState != ProgramState.Playing)
            {
                return cell;
            }
            IntVec3 near = CellFinder.StandableCellNear(cell, other, 5f);
            return near.IsValid ? near : cell;
        }

        public static Map OtherMapSafe(MapPortal portal)
        {
            if (portal == null || !portal.Spawned)
            {
                return null;
            }
            // VQE keeps its vault link in its own fields, and its GetOtherMap
            // can create or delete a vault.
            if (VqeVaultLinks.IsVaultPortal(portal))
            {
                return VqeVaultLinks.OtherMap(portal);
            }
            if (portal is PocketMapExit exit)
            {
                Map other = exit.GetOtherMap();
                return other != null && Find.Maps.Contains(other) ? other : null;
            }

            if (portal.PocketMapExists)
            {
                Map pocket = portal.PocketMap;
                if (pocket != null && Find.Maps.Contains(pocket))
                {
                    return pocket;
                }
            }

            // Fallback when pocket bookkeeping lags but the landing still exists
            // (common on A+ towers after join-to-existing-upper-level).
            if (portal.exit != null && portal.exit.Spawned && portal.exit.Map != null
                && Find.Maps.Contains(portal.exit.Map))
            {
                return portal.exit.Map;
            }

            return null;
        }
    }
}
