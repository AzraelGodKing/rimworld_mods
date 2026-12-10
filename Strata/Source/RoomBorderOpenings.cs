using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    // Doors, wall vents and gas airlocks on a room's border, found once per
    // room instead of re-walking every border cell several times a cycle.
    // Gas flow, the outdoor-vent cluster and the ventilation check all asked
    // the same question cell by cell; with gases on that was a border walk
    // per room per cycle, plus one per breath for unventilated rooms.
    //
    // Only which buildings sit on the border is cached. Whether a door is
    // open, a vent is flicked on or an airlock is sealed is read live, so
    // the answers are the same as the old walk.
    //
    // Room IDs change whenever the room is rebuilt (a door, wall or vent
    // going up or down rebuilds regions), so stale entries are never read
    // back. A non-edifice wall vent or an airlock can appear without a
    // region rebuild; those bump the map's epoch, which drops the cache.
    internal sealed class RoomBorderOpenings
    {
        internal readonly struct Opening
        {
            public readonly Building building;
            public readonly bool isDoor;
            // The border cell the opening was found on: where the old walk
            // checked for a sealed airlock.
            public readonly IntVec3 cell;
            public readonly CompGasAirlock seal;

            public Opening(Building building, bool isDoor, IntVec3 cell, CompGasAirlock seal)
            {
                this.building = building;
                this.isDoor = isDoor;
                this.cell = cell;
                this.seal = seal;
            }

            public bool Sealed => seal != null && seal.parent.Spawned && seal.IsSealed;

            // A door that is open right now, or a vent that is not flicked off.
            public bool IsOpenNow => building.Spawned
                && (isDoor ? ((Building_Door)building).Open : SmokeVentUtility.IsOpenVent(building));
        }

        private static readonly Opening[] None = new Opening[0];

        private readonly Map map;
        private readonly Dictionary<int, Opening[]> byRoom = new Dictionary<int, Opening[]>();
        private readonly List<Opening> scratch = new List<Opening>();
        private readonly HashSet<Building> seen = new HashSet<Building>();
        private int epoch;
        private int builtEpoch = -1;

        internal RoomBorderOpenings(Map map)
        {
            this.map = map;
        }

        internal void Invalidate()
        {
            epoch++;
        }

        internal Opening[] For(Room room)
        {
            if (room == null || map == null)
            {
                return None;
            }
            if (builtEpoch != epoch || byRoom.Count > map.regionGrid.AllRooms.Count * 2 + 64)
            {
                // Epoch moved, or old room IDs piled up after many rebuilds.
                byRoom.Clear();
                builtEpoch = epoch;
            }
            if (byRoom.TryGetValue(room.ID, out Opening[] cached))
            {
                return cached;
            }
            Opening[] found = Build(room);
            byRoom[room.ID] = found;
            return found;
        }

        // Same order and rules as the old border walk: a sealed airlock cell
        // is skipped, a door wins over a vent on the same cell, and each
        // building counts once.
        private Opening[] Build(Room room)
        {
            scratch.Clear();
            seen.Clear();
            foreach (IntVec3 cell in room.BorderCellsCached)
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }
                CompGasAirlock seal = cell.GetEdifice(map)?.GetComp<CompGasAirlock>();
                Building_Door door = cell.GetDoor(map);
                if (door != null)
                {
                    if (seen.Add(door))
                    {
                        scratch.Add(new Opening(door, isDoor: true, cell, seal));
                    }
                    continue;
                }
                Building vent = FindVentAt(cell);
                if (vent != null && seen.Add(vent))
                {
                    scratch.Add(new Opening(vent, isDoor: false, cell, seal));
                }
            }
            return scratch.Count == 0 ? None : scratch.ToArray();
        }

        // Any vent-like building on the cell, on or off: the switch is read live.
        private Building FindVentAt(IntVec3 cell)
        {
            Building edifice = cell.GetEdifice(map);
            if (SmokeVentUtility.IsVentLike(edifice))
            {
                return edifice;
            }
            List<Thing> things = map.thingGrid.ThingsListAtFast(cell);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building building && building != edifice && SmokeVentUtility.IsVentLike(building))
                {
                    return building;
                }
            }
            return null;
        }

        internal static RoomBorderOpenings Of(Map map)
        {
            return map?.GetComponent<AtmosphereMapComponent>()?.BorderOpenings;
        }

        internal static void Notify_BuildingChanged(Thing thing, Map map)
        {
            if (map == null || thing is not Building || !ChangesOpenings(thing.def))
            {
                return;
            }
            Of(map)?.Invalidate();
        }

        private static readonly Dictionary<ThingDef, bool> changesOpeningsByDef = new Dictionary<ThingDef, bool>();

        private static bool ChangesOpenings(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (!changesOpeningsByDef.TryGetValue(def, out bool result))
            {
                result = typeof(Building_Door).IsAssignableFrom(def.thingClass)
                    || typeof(Building_Vent).IsAssignableFrom(def.thingClass)
                    || SmokeVentUtility.LooksLikeWallVent(def)
                    || def.HasComp(typeof(CompGasAirlock));
                changesOpeningsByDef[def] = result;
            }
            return result;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.SpawnSetup))]
    public static class Patch_Thing_SpawnSetup_BorderOpenings
    {
        public static void Postfix(Thing __instance, Map map)
        {
            RoomBorderOpenings.Notify_BuildingChanged(__instance, map);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.DeSpawn))]
    public static class Patch_Thing_DeSpawn_BorderOpenings
    {
        public static void Prefix(Thing __instance)
        {
            RoomBorderOpenings.Notify_BuildingChanged(__instance, __instance?.Map);
        }
    }
}
