using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    public static class SmokeVentUtility
    {
        // High enough that one open exterior door genuinely clears a worked
        // bench's smoke - "open the door" must be a real answer.
        public const float DoorVentPerOpenExterior = 0.2f;
        public const float MaxDoorVentBonus = 0.5f;

        // Soft-compat: Vanilla Temperature Expanded wall-mounted vent (and
        // similarly named wall vents). No hard dependency on VTE.
        public const string VteWallMountedVentDefName = "VTE_WallMountedVent";

        public static Room IntakeRoom(Thing thing)
        {
            IntVec3 cell = thing.Position - thing.Rotation.FacingCell;
            return cell.InBounds(thing.Map) ? cell.GetRoom(thing.Map) : null;
        }

        public static Room ExhaustRoom(Thing thing)
        {
            IntVec3 cell = thing.Position + thing.Rotation.FacingCell;
            return cell.InBounds(thing.Map) ? cell.GetRoom(thing.Map) : null;
        }

        public static IntVec3 ExhaustCell(Thing thing) => thing.Position + thing.Rotation.FacingCell;

        public static bool CellIsOutdoor(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map))
            {
                return false;
            }
            Room room = cell.GetRoom(map);
            return room == null || room.UsesOutdoorTemperature;
        }

        public static bool RoomHasOpenExteriorDoor(Room room)
        {
            return DoorVentBonus(room) > 0f;
        }

        // A room that directly touches open air: open roof, an open exterior
        // door, or a wall vent facing outdoors. Seeds the outdoor-vent cluster.
        public static bool RoomHasDirectOutdoorOpening(Room room)
        {
            if (room == null || room.PsychologicallyOutdoors || room.UsesOutdoorTemperature)
            {
                return false;
            }
            if (room.OpenRoofCount > 0 || DoorVentBonus(room) > 0f)
            {
                return true;
            }
            return HasOutdoorWallVent(room);
        }

        // An open wall vent on the room's border whose far side is open air.
        public static bool HasOutdoorWallVent(Room room)
        {
            RoomBorderOpenings.Opening[] openings = RoomBorderOpenings.Of(room.Map)?.For(room);
            if (openings == null)
            {
                return false;
            }
            for (int i = 0; i < openings.Length; i++)
            {
                RoomBorderOpenings.Opening o = openings[i];
                if (!o.isDoor && o.building.Spawned && VentLeadsOutdoors(o.building, room))
                {
                    return true;
                }
            }
            return false;
        }

        // Rooms reachable through open doors from any direct outdoor opening.
        // One open exterior door vents the whole connected building.
        public static void CollectOutdoorVentCluster(Map map, HashSet<int> roomIds, Func<IntVec3, bool> borderIsSealed = null)
        {
            roomIds.Clear();
            if (map == null)
            {
                return;
            }
            var queue = new Queue<Room>();
            var visited = new HashSet<int>();
            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room == null || room.IsDoorway || room.PsychologicallyOutdoors
                    || room.UsesOutdoorTemperature || !RoomHasDirectOutdoorOpening(room))
                {
                    continue;
                }
                if (visited.Add(room.ID))
                {
                    queue.Enqueue(room);
                }
            }
            while (queue.Count > 0)
            {
                Room room = queue.Dequeue();
                roomIds.Add(room.ID);
                foreach (Room neighbor in OpenDoorNeighbors(room, map, borderIsSealed))
                {
                    if (neighbor != null && visited.Add(neighbor.ID))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
                foreach (Room neighbor in OpenVentInteriorNeighbors(room, map, borderIsSealed))
                {
                    if (neighbor != null && visited.Add(neighbor.ID))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }
        }

        // Interior rooms reachable through open wall vents (kitchen → corridor
        // → outdoor vent chains count as ventilated even without a door path).
        public static IEnumerable<Room> OpenVentInteriorNeighbors(
            Room room,
            Map map,
            Func<IntVec3, bool> borderIsSealed = null)
        {
            if (room == null || map == null)
            {
                yield break;
            }
            RoomBorderOpenings.Opening[] openings = RoomBorderOpenings.Of(map)?.For(room);
            if (openings == null)
            {
                yield break;
            }
            for (int i = 0; i < openings.Length; i++)
            {
                RoomBorderOpenings.Opening o = openings[i];
                if (o.isDoor || !o.IsOpenNow || borderIsSealed?.Invoke(o.cell) == true
                    || VentLeadsOutdoors(o.building, room))
                {
                    continue;
                }
                Room exhaustRoom = ExhaustRoom(o.building);
                if (exhaustRoom != null && exhaustRoom != room && !exhaustRoom.IsDoorway
                    && !exhaustRoom.UsesOutdoorTemperature && exhaustRoom.CellCount > 0)
                {
                    yield return exhaustRoom;
                }
            }
        }

        // Interior rooms in the cluster (connected to outdoors but no direct opening).
        public static IEnumerable<Room> OpenDoorNeighbors(Room room, Map map, Func<IntVec3, bool> borderIsSealed = null)
        {
            if (room == null || map == null)
            {
                yield break;
            }
            RoomBorderOpenings.Opening[] openings = RoomBorderOpenings.Of(map)?.For(room);
            if (openings == null)
            {
                yield break;
            }
            for (int i = 0; i < openings.Length; i++)
            {
                RoomBorderOpenings.Opening o = openings[i];
                if (!o.isDoor || !o.IsOpenNow || borderIsSealed?.Invoke(o.cell) == true)
                {
                    continue;
                }
                Building door = o.building;
                Room neighbor = null;
                bool exterior = false;
                foreach (IntVec3 dir in GenAdj.CardinalDirections)
                {
                    IntVec3 beyond = door.Position + dir;
                    if (!beyond.InBounds(map))
                    {
                        continue;
                    }
                    Room other = beyond.GetRoom(map);
                    if (other == null || other == room || other.IsDoorway)
                    {
                        continue;
                    }
                    if (other.PsychologicallyOutdoors || other.UsesOutdoorTemperature)
                    {
                        exterior = true;
                    }
                    else
                    {
                        neighbor = other;
                    }
                }
                if (!exterior && neighbor != null)
                {
                    yield return neighbor;
                }
            }
        }

        // Doors form their own one-cell "doorway room" in RimWorld, so they
        // never appear in a room's own Regions - find them by scanning the
        // room's border cells instead.
        public static float DoorVentBonus(Room room)
        {
            if (room == null || room.PsychologicallyOutdoors)
            {
                return 0f;
            }
            Map map = room.Map;
            int doors = 0;
            RoomBorderOpenings.Opening[] openings = RoomBorderOpenings.Of(map)?.For(room);
            if (openings == null)
            {
                return 0f;
            }
            for (int i = 0; i < openings.Length; i++)
            {
                RoomBorderOpenings.Opening o = openings[i];
                if (o.isDoor && o.IsOpenNow && OpeningLeadsOutdoors(o.building, room))
                {
                    doors++;
                }
            }
            return Mathf.Min(doors * DoorVentPerOpenExterior, MaxDoorVentBonus);
        }

        // Whether the far side of a wall opening (door or vent) is open air.
        public static bool OpeningLeadsOutdoors(Building opening, Room from)
        {
            Map map = opening.Map;
            foreach (IntVec3 dir in GenAdj.CardinalDirections)
            {
                IntVec3 cell = opening.Position + dir;
                if (!cell.InBounds(map))
                {
                    continue;
                }
                if (CellIsOutdoor(map, cell))
                {
                    return true;
                }
                Room other = cell.GetRoom(map);
                if (other == null || other == from || other.IsDoorway)
                {
                    continue;
                }
                if (other.PsychologicallyOutdoors || other.UsesOutdoorTemperature)
                {
                    return true;
                }
            }
            return false;
        }

        // Wall vents bridge through the wall: the exhaust side (+FacingCell) may
        // be open air even when the room footprint only touches the intake cell.
        public static bool VentLeadsOutdoors(Building vent, Room from)
        {
            if (!IsOpenVent(vent))
            {
                return false;
            }
            Map map = vent.Map;
            if (CellIsOutdoor(map, ExhaustCell(vent)))
            {
                return true;
            }
            Room exhaustRoom = ExhaustRoom(vent);
            return exhaustRoom != null && exhaustRoom != from && !exhaustRoom.IsDoorway
                && (exhaustRoom.PsychologicallyOutdoors || exhaustRoom.UsesOutdoorTemperature);
        }

        // A vanilla wall vent, VTE-style wall-mounted vent, or similarly named
        // outdoor-facing wall vent that isn't flicked off. Smoke follows the
        // same path temperature does.
        public static bool IsOpenVent(Building building)
        {
            return IsVentLike(building) && building.TryGetComp<CompFlickable>()?.SwitchIsOn != false;
        }

        private static readonly Dictionary<ThingDef, bool> ventLikeByDef = new Dictionary<ThingDef, bool>();

        // A vanilla wall vent or a wall-mounted vent from another mod, on or
        // off. Cached per def: the name match used to run for every wall on
        // every room border, every cycle.
        public static bool IsVentLike(Building building)
        {
            if (building == null)
            {
                return false;
            }
            if (building is Building_Vent)
            {
                return true;
            }
            ThingDef def = building.def;
            if (def == null)
            {
                return false;
            }
            if (!ventLikeByDef.TryGetValue(def, out bool result))
            {
                result = LooksLikeWallVent(def);
                ventLikeByDef[def] = result;
            }
            return result;
        }

        public static bool LooksLikeWallVent(ThingDef def)
        {
            if (def?.defName == null)
            {
                return false;
            }
            string name = def.defName;
            if (name == VteWallMountedVentDefName)
            {
                return true;
            }
            // Soft patterns for VTE / Simple Utilities: Wall / similar mounts.
            // Avoid matching heaters, coolers, or valves.
            if (name.IndexOf("Heater", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Cooler", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Valve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return name.IndexOf("WallMountedVent", StringComparison.OrdinalIgnoreCase) >= 0
                || name.EndsWith("WallVent", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("_WallVent", StringComparison.OrdinalIgnoreCase);
        }

        public static bool DuctNetworkReachesOutdoor(Map map, HashSet<IntVec3> network)
        {
            return GasPipeUtility.NetworkReachesOutdoor(map, network);
        }

        public static bool ExhaustOpensIntoDuct(Thing vent, out HashSet<IntVec3> network)
        {
            return GasPipeUtility.ExhaustOpensIntoPipe(vent, out network);
        }
    }
}
