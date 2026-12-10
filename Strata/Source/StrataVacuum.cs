using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Odyssey vacuum down the stairs. The game only runs vacuum on maps whose
    // biome is in vacuum, so a level dug under an asteroid always had air,
    // even with its stairs opening into a breached room above. Strata keeps
    // its own vacuum per room on its levels:
    //   - An unsealed link whose upper room is in vacuum pulls the room at
    //     the bottom toward that vacuum, and the air it loses thins the
    //     vacuum above, at the game's own room exchange rate.
    //   - Vacuum spreads to neighbouring rooms through open doors and vents.
    //   - With no open link left it fades: the rock seeps air back slowly,
    //     and life support units, oxygen pushers and Strata's oxygen pumps
    //     refill a room much faster.
    // Room.Vacuum and VacuumUtility.GetVacuum report it, so the game's own
    // reactions work below too: pawns look for air, beds in vacuum go unused,
    // the low-oxygen alert fires, fires and plants suffer, sound dampens.
    // Pawns get the game's vacuum exposure here, since the game only applies
    // it on vacuum maps. Vacuum burns stay a vacuum-map thing.
    internal sealed class StrataVacuum
    {
        internal const int IntervalTicks = 250;
        // The game's ExchangeRoomVacuum rates (VacuumComponent).
        private const float DeltaFactor = 1.0416666f;
        private const float FactorPerHundredCells = 0.5f;
        // Per run with no source: the rock seeps air back over a few hours.
        private const float SeepPerRun = 0.01f;
        // Per powered pump/life support per run, per 100 room cells.
        private const float PumpPerHundredCells = 0.2f;
        private const float MinTracked = 0.005f;
        // The game's thresholds (VacuumUtility).
        internal const float HarmfulVacuum = 0.5f;
        private const float ExposurePerSecond = 0.02f;

        private sealed class Entry
        {
            public IntVec3 sample;
            public int cells;
            public float vacuum;
            // Pulled toward a vacuum above this run: no seeping back.
            public bool fed;
        }

        private readonly Map map;
        private readonly Dictionary<int, Entry> byRoom = new Dictionary<int, Entry>();
        private readonly List<int> keyScratch = new List<int>();

        // Maps holding any vacuum right now: lets the Room.Vacuum and
        // GetVacuum postfixes return at once on every other map.
        private static readonly HashSet<int> mapsWithVacuum = new HashSet<int>();

        internal StrataVacuum(Map map)
        {
            this.map = map;
        }

        internal static void ResetSession()
        {
            mapsWithVacuum.Clear();
        }

        internal static void Notify_MapRemoved(Map map)
        {
            if (map != null)
            {
                mapsWithVacuum.Remove(map.uniqueID);
            }
        }

        internal static bool Any => mapsWithVacuum.Count > 0;

        internal static bool Enabled => ModsConfig.OdysseyActive
            && (StrataMod.Settings == null || StrataMod.Settings.vacuumBetweenLevels);

        // Vacuum Strata tracks for this room, 0 when none. On the per-cell
        // grid it is what the room's pressure is short of normal.
        internal static float For(Room room)
        {
            if (room == null || mapsWithVacuum.Count == 0)
            {
                return 0f;
            }
            Map roomMap = room.Map;
            if (roomMap == null || !mapsWithVacuum.Contains(roomMap.uniqueID))
            {
                return 0f;
            }
            AtmosphereMapComponent atmosphere = roomMap.GetComponent<AtmosphereMapComponent>();
            StrataAirGrid grid = atmosphere?.ActiveAirGrid;
            if (grid != null)
            {
                return Mathf.Clamp01(1f - grid.Pressure.Of(room, IntVec3.Invalid));
            }
            StrataVacuum vacuum = atmosphere?.Vacuum;
            return vacuum != null && vacuum.byRoom.TryGetValue(room.ID, out Entry e) ? e.vacuum : 0f;
        }

        // The grid's pressure reports whether any room on the map is short of air.
        internal static void SetGridVacuum(Map map, bool any)
        {
            if (any)
            {
                mapsWithVacuum.Add(map.uniqueID);
            }
            else
            {
                mapsWithVacuum.Remove(map.uniqueID);
            }
        }

        internal void Tick()
        {
            if ((Find.TickManager.TicksGame + map.uniqueID) % IntervalTicks != 0)
            {
                return;
            }
            if (map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid != null && !map.Biome.inVacuum)
            {
                // The per-cell grid's pressure carries vacuum here.
                byRoom.Clear();
                if (mapsWithVacuum.Contains(map.uniqueID))
                {
                    ExposePawns();
                }
                return;
            }
            if (!Enabled || map.Biome.inVacuum)
            {
                // Off, or a real vacuum map where the game runs it itself.
                if (byRoom.Count > 0)
                {
                    byRoom.Clear();
                    mapsWithVacuum.Remove(map.uniqueID);
                }
                return;
            }
            Normalize();
            PullThroughLinks();
            if (byRoom.Count == 0)
            {
                mapsWithVacuum.Remove(map.uniqueID);
                return;
            }
            Spread();
            Recover();
            Cull();
            if (byRoom.Count == 0)
            {
                mapsWithVacuum.Remove(map.uniqueID);
                return;
            }
            mapsWithVacuum.Add(map.uniqueID);
            ExposePawns();
        }

        // Rooms are rebuilt when walls, doors or floors change and get new
        // IDs: follow each entry's sample cell to its room now.
        private void Normalize()
        {
            keyScratch.Clear();
            keyScratch.AddRange(byRoom.Keys);
            foreach (int id in keyScratch)
            {
                Entry e = byRoom[id];
                Room room = e.sample.InBounds(map) ? e.sample.GetRoom(map) : null;
                if (room == null || room.IsDoorway)
                {
                    byRoom.Remove(id);
                    continue;
                }
                int cells = Mathf.Max(room.CellCount, 1);
                if (cells > e.cells && e.cells > 0)
                {
                    // A wall came down: the same missing air spreads over more room.
                    e.vacuum *= (float)e.cells / cells;
                }
                e.cells = cells;
                if (room.ID == id)
                {
                    continue;
                }
                byRoom.Remove(id);
                if (byRoom.TryGetValue(room.ID, out Entry other))
                {
                    other.vacuum = Mathf.Max(other.vacuum, e.vacuum);
                }
                else
                {
                    byRoom[room.ID] = e;
                }
            }
        }

        private Entry EntryFor(Room room, IntVec3 sample)
        {
            if (!byRoom.TryGetValue(room.ID, out Entry e))
            {
                e = new Entry { sample = sample, cells = Mathf.Max(room.CellCount, 1) };
                byRoom[room.ID] = e;
            }
            return e;
        }

        // Each unsealed link from a landing on this map to a room in vacuum on
        // the other level: the vacuum map itself, or another Strata level
        // that already has vacuum (B2 under B1 under an asteroid). Tower
        // landings count too: vacuum doesn't care which way is up.
        private void PullThroughLinks()
        {
            foreach (Entry e in byRoom.Values)
            {
                e.fed = false;
            }
            List<Thing> portals = map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] is not PocketMapExit exit || !exit.Spawned)
                {
                    continue;
                }
                MapPortal entrance = exit.entrance;
                Map upperMap = entrance?.Map;
                if (upperMap == null || !entrance.Spawned || StrataPortalUtility.IsSealedPortal(entrance))
                {
                    continue;
                }
                Room upper = entrance.Position.GetRoom(upperMap);
                Room lower = exit.Position.GetRoom(map);
                if (upper == null || lower == null || lower.IsDoorway)
                {
                    continue;
                }
                float above = upper.Vacuum;
                if (above <= MinTracked || (byRoom.TryGetValue(lower.ID, out Entry known) && above <= known.vacuum))
                {
                    continue;
                }
                Entry e = EntryFor(lower, exit.Position);
                e.fed = true;
                float rate = Mathf.Min(FactorPerHundredCells / (e.cells / 100f), 1f);
                float delta = (above - e.vacuum) * DeltaFactor * rate;
                e.vacuum = Mathf.Clamp01(e.vacuum + delta);
                if (upper.CellCount > 0)
                {
                    // The air that left fills the room on the other side a little.
                    float refill = delta * e.cells / upper.CellCount;
                    if (upperMap.Biome.inVacuum)
                    {
                        if (!upper.ExposedToSpace)
                        {
                            upper.Vacuum = above - refill;
                        }
                    }
                    else
                    {
                        upperMap.GetComponent<AtmosphereMapComponent>()?.Vacuum?.Refill(upper, refill);
                    }
                }
            }
        }

        private void Refill(Room room, float amount)
        {
            if (room != null && byRoom.TryGetValue(room.ID, out Entry e))
            {
                e.vacuum = Mathf.Max(0f, e.vacuum - amount);
            }
        }

        // Equalize with the rooms across open doors and vents, like the game's
        // room exchange.
        private void Spread()
        {
            RoomBorderOpenings openings = RoomBorderOpenings.Of(map);
            if (openings == null)
            {
                return;
            }
            keyScratch.Clear();
            keyScratch.AddRange(byRoom.Keys);
            foreach (int id in keyScratch)
            {
                if (!byRoom.TryGetValue(id, out Entry e) || e.vacuum <= MinTracked)
                {
                    continue;
                }
                Room room = e.sample.GetRoom(map);
                if (room == null)
                {
                    continue;
                }
                RoomBorderOpenings.Opening[] list = openings.For(room);
                for (int i = 0; i < list.Length; i++)
                {
                    RoomBorderOpenings.Opening o = list[i];
                    if (o.Sealed || !o.IsOpenNow)
                    {
                        continue;
                    }
                    Room neighbor = NeighborThrough(o.building, room);
                    if (neighbor == null)
                    {
                        continue;
                    }
                    Entry n = EntryFor(neighbor, NeighborSample(o.building, neighbor));
                    if (n.vacuum >= e.vacuum)
                    {
                        continue;
                    }
                    float total = e.cells + n.cells;
                    float mean = (e.vacuum * e.cells + n.vacuum * n.cells) / total;
                    float rate = Mathf.Min(FactorPerHundredCells / (total / 100f), 1f);
                    e.vacuum += (mean - e.vacuum) * DeltaFactor * rate;
                    n.vacuum += (mean - n.vacuum) * DeltaFactor * rate;
                }
            }
        }

        private Room NeighborThrough(Building opening, Room from)
        {
            foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(opening))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                Room r = c.GetRoom(map);
                if (r != null && r != from && !r.IsDoorway && !r.UsesOutdoorTemperature)
                {
                    return r;
                }
            }
            return null;
        }

        private IntVec3 NeighborSample(Building opening, Room neighbor)
        {
            foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(opening))
            {
                if (c.InBounds(map) && c.GetRoom(map) == neighbor)
                {
                    return c;
                }
            }
            return neighbor.FirstRegion?.AnyCell ?? opening.Position;
        }

        private void Recover()
        {
            foreach (Entry e in byRoom.Values)
            {
                if (!e.fed)
                {
                    e.vacuum -= SeepPerRun;
                }
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!IsPoweredAirSource(b))
                {
                    continue;
                }
                Room room = b.GetRoom();
                if (room != null && byRoom.TryGetValue(room.ID, out Entry e))
                {
                    e.vacuum -= PumpPerHundredCells / (e.cells / 100f);
                }
            }
        }

        internal static bool IsPoweredAirSource(Building b)
        {
            if (b.GetComp<CompExhaust>() is CompExhaust pump
                && pump.Props.LifeSupport && pump.GasDef == StrataGasDefOf.Strata_Oxygen)
            {
                return pump.Active;
            }
            if (b is not Building_LifeSupportUnit && b.GetComp<CompOxygenPusher>() == null && !StrataAirModSupport.IsVgeOxygenPusher(b))
            {
                return false;
            }
            CompPowerTrader power = b.GetComp<CompPowerTrader>();
            return power == null || power.PowerOn;
        }

        private void Cull()
        {
            keyScratch.Clear();
            foreach (KeyValuePair<int, Entry> kv in byRoom)
            {
                kv.Value.vacuum = Mathf.Clamp01(kv.Value.vacuum);
                if (kv.Value.vacuum <= MinTracked)
                {
                    keyScratch.Add(kv.Key);
                }
            }
            foreach (int id in keyScratch)
            {
                byRoom.Remove(id);
            }
        }

        // VacuumUtility.PawnVacuumTickInterval, which only runs on vacuum maps.
        private void ExposePawns()
        {
            HediffDef exposure = HediffDefOf.VacuumExposure;
            if (exposure == null)
            {
                return;
            }
            float seconds = IntervalTicks / 60f;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!pawn.HarmedByVacuum)
                {
                    continue;
                }
                float vacuum = For(pawn.GetRoom());
                if (vacuum < HarmfulVacuum)
                {
                    continue;
                }
                float gain = ExposurePerSecond * seconds * vacuum
                    * Mathf.Max(1f - pawn.GetStatValue(StatDefOf.VacuumResistance), 0f);
                if (gain > 0f)
                {
                    HealthUtility.AdjustSeverity(pawn, exposure, gain);
                }
            }
        }

        internal void ExposeData()
        {
            List<IntVec3> cells = null;
            List<float> values = null;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (byRoom.Count == 0)
                {
                    return;
                }
                cells = new List<IntVec3>();
                values = new List<float>();
                foreach (Entry e in byRoom.Values)
                {
                    cells.Add(e.sample);
                    values.Add(e.vacuum);
                }
            }
            Scribe_Collections.Look(ref cells, "strataVacuumCells", LookMode.Value);
            Scribe_Collections.Look(ref values, "strataVacuumValues", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && cells != null && values != null)
            {
                // Rooms are not built yet: park each entry on a fake key; the
                // first Normalize re-keys it by its sample cell.
                byRoom.Clear();
                for (int i = 0; i < cells.Count && i < values.Count; i++)
                {
                    byRoom[-1 - i] = new Entry { sample = cells[i], cells = 0, vacuum = values[i] };
                }
                if (byRoom.Count > 0)
                {
                    mapsWithVacuum.Add(map.uniqueID);
                }
            }
        }
    }

    // The game's vacuum readers return 0 off vacuum maps; on a Strata level
    // they report Strata's vacuum instead.
    [HarmonyPatch(typeof(Room), nameof(Room.Vacuum), MethodType.Getter)]
    public static class Patch_Room_Vacuum_StrataLevels
    {
        public static void Postfix(Room __instance, ref float __result)
        {
            if (__result <= 0f && StrataVacuum.Any)
            {
                float strata = StrataVacuum.For(__instance);
                if (strata > __result)
                {
                    __result = strata;
                }
            }
        }
    }

    [HarmonyPatch(typeof(VacuumUtility), nameof(VacuumUtility.GetVacuum))]
    public static class Patch_VacuumUtility_GetVacuum_StrataLevels
    {
        public static void Postfix(IntVec3 cell, Map map, ref float __result)
        {
            if (__result > 0f || !StrataVacuum.Any || map == null || !cell.InBounds(map))
            {
                return;
            }
            float strata = StrataVacuum.For(cell.GetRoom(map));
            if (strata > 0f)
            {
                __result = strata;
            }
        }
    }
}
