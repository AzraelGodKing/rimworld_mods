using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Air pressure on the per-cell grid, one value per room (1 = normal air).
    // A room holds its own air mass, so:
    //   - Air flows between rooms through open doors and vents, and leaks a
    //     little through closed doors. Rooms open to the sky sit at normal.
    //   - A link to a room in vacuum (Odyssey, or a Strata level that lost its
    //     air) drains a room through open stairs; the air that leaves fills
    //     the other side.
    //   - Life support, oxygen pushers, Strata's oxygen pumps and air tanks
    //     put air back. Walls let a sealed room drift back toward normal over
    //     hours, both from vacuum and from over-pressure.
    // On a vacuum map the game runs vacuum itself and the grid reads it.
    // Each cell keeps its room's last value, so the air mass carries over
    // when walls are built or mined and rooms change shape.
    public sealed class StrataAirPressure
    {
        // Air (in cells of normal air) an open door passes per step per unit
        // of pressure difference.
        private const float FlowPerStep = 4f;
        // Walls: drift toward normal per step.
        private const float WallSeepPerStep = 0.0012f;
        // Air sources per step, in cells of normal air.
        private const float SourceAirPerStep = 2.4f;
        private const float SourceTarget = 1f;
        private const float MaxPressure = 4f;
        private const float ChangedEpsilon = 0.0005f;

        private readonly Map map;
        private readonly float[] p;
        private readonly Dictionary<int, Entry> byRoom = new Dictionary<int, Entry>();
        private readonly List<PendingAir> pending = new List<PendingAir>();
        private readonly List<VanillaGasBridge.ShaftLink> links = new List<VanillaGasBridge.ShaftLink>();
        private byte[] loaded;

        private sealed class Entry
        {
            public Room room;
            public float p;
            public float start;
            public int cells;
        }

        private struct PendingAir
        {
            public IntVec3 cell;
            public float volume;
        }

        public StrataAirPressure(Map map, int size)
        {
            this.map = map;
            p = new float[size];
        }

        private bool GameRunsVacuum => map.Biome != null && map.Biome.inVacuum;

        // ---------- reading ----------

        public float At(IntVec3 cell)
        {
            if (!cell.InBounds(map))
            {
                return 1f;
            }
            return Of(cell.GetRoom(map), cell);
        }

        public float Of(Room room, IntVec3 cell)
        {
            if (room == null)
            {
                return 1f;
            }
            if (GameRunsVacuum)
            {
                return 1f - room.Vacuum;
            }
            if (room.UsesOutdoorTemperature || room.TouchesMapEdge)
            {
                return 1f;
            }
            if (byRoom.TryGetValue(room.ID, out Entry e))
            {
                return e.p;
            }
            return cell.IsValid && cell.InBounds(map) ? p[map.cellIndices.CellToIndex(cell)] : 1f;
        }

        // ---------- writing ----------

        // Adds air (positive) or vents it (negative), in cells of normal air.
        public void AddAir(IntVec3 cell, float volume)
        {
            if (volume != 0f && cell.InBounds(map))
            {
                pending.Add(new PendingAir { cell = cell, volume = volume });
            }
        }

        internal void Seed()
        {
            if (loaded != null && loaded.Length == p.Length * 2)
            {
                for (int i = 0; i < p.Length; i++)
                {
                    ushort v = (ushort)(loaded[i * 2] | (loaded[i * 2 + 1] << 8));
                    p[i] = v / 65535f * MaxPressure;
                }
            }
            else
            {
                for (int i = 0; i < p.Length; i++)
                {
                    p[i] = 1f;
                }
            }
            loaded = null;
        }

        internal void OpenCell(int i, float neighbours)
        {
            p[i] = neighbours;
        }

        internal float CellValue(int i)
        {
            return p[i];
        }

        // ---------- stepping ----------

        internal void Step()
        {
            if (GameRunsVacuum)
            {
                pending.Clear();
                return;
            }
            Gather();
            ApplyPending();
            Sources();
            Flow();
            ShareThroughLinks();
            Seep();
            WriteBack();
        }

        private void Gather()
        {
            byRoom.Clear();
            CellIndices indices = map.cellIndices;
            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room == null || room.UsesOutdoorTemperature || room.TouchesMapEdge)
                {
                    continue;
                }
                int cells = Mathf.Max(room.CellCount, 1);
                int step = Mathf.Max(1, cells / 256);
                int i = 0;
                int n = 0;
                float sum = 0f;
                foreach (IntVec3 c in room.Cells)
                {
                    if (i++ % step != 0)
                    {
                        continue;
                    }
                    sum += p[indices.CellToIndex(c)];
                    n++;
                }
                float mean = n > 0 ? sum / n : 1f;
                byRoom[room.ID] = new Entry { room = room, p = mean, start = mean, cells = cells };
            }
        }

        private Entry EntryAt(IntVec3 cell)
        {
            Room room = cell.InBounds(map) ? cell.GetRoom(map) : null;
            return room != null && byRoom.TryGetValue(room.ID, out Entry e) ? e : null;
        }

        private void ApplyPending()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                Entry e = EntryAt(pending[i].cell);
                if (e != null)
                {
                    e.p = Mathf.Clamp(e.p + pending[i].volume / e.cells, 0f, MaxPressure);
                }
            }
            pending.Clear();
        }

        // Life support, oxygen pushers and Strata's oxygen pumps refill a room
        // that has lost air.
        private void Sources()
        {
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!StrataVacuum.IsPoweredAirSource(b))
                {
                    continue;
                }
                Entry e = EntryAt(b.Position);
                if (e == null || e.p >= SourceTarget)
                {
                    continue;
                }
                e.p = Mathf.Min(SourceTarget, e.p + SourceAirPerStep / e.cells);
            }
        }

        private void Flow()
        {
            RoomBorderOpenings openings = RoomBorderOpenings.Of(map);
            if (openings == null)
            {
                return;
            }
            foreach (Entry e in byRoom.Values)
            {
                if (e.room.IsDoorway)
                {
                    continue;
                }
                RoomBorderOpenings.Opening[] list = openings.For(e.room);
                for (int i = 0; i < list.Length; i++)
                {
                    RoomBorderOpenings.Opening o = list[i];
                    float conductance = Conductance(o);
                    if (conductance <= 0f)
                    {
                        continue;
                    }
                    Room other = OtherSide(o.building, e.room, out bool outdoors);
                    if (outdoors)
                    {
                        Move(e, null, conductance, 1f);
                        continue;
                    }
                    if (other == null || other.ID < e.room.ID || !byRoom.TryGetValue(other.ID, out Entry n))
                    {
                        continue;
                    }
                    Move(e, n, conductance, n.p);
                }
            }
        }

        private static float Conductance(RoomBorderOpenings.Opening o)
        {
            if (o.Sealed)
            {
                return 0f;
            }
            if (o.isDoor && o.building is Building_Door door)
            {
                if (door.Open)
                {
                    return 1f;
                }
                return door.DoorPowerOn ? StrataAirGrid.PoweredDoorLeak : StrataAirGrid.ClosedDoorLeak;
            }
            return o.IsOpenNow ? 1f : 0f;
        }

        // Moves air from a to b (or the open air when b is null).
        private static void Move(Entry a, Entry b, float conductance, float otherP)
        {
            float diff = a.p - otherP;
            if (Mathf.Abs(diff) < 1e-5f)
            {
                return;
            }
            float capacity = b == null ? a.cells : (float)a.cells * b.cells / (a.cells + b.cells);
            float moved = FlowPerStep * conductance * diff;
            float limit = Mathf.Abs(diff) * capacity * 0.9f;
            moved = Mathf.Clamp(moved, -limit, limit);
            a.p -= moved / a.cells;
            if (b != null)
            {
                b.p += moved / b.cells;
            }
        }

        private Room OtherSide(Building opening, Room from, out bool outdoors)
        {
            outdoors = false;
            Room found = null;
            foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(opening))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                Room r = c.GetRoom(map);
                if (r == null || r == from || r.IsDoorway)
                {
                    continue;
                }
                if (r.UsesOutdoorTemperature || r.TouchesMapEdge)
                {
                    outdoors = true;
                    return null;
                }
                found = r;
            }
            return found;
        }

        // Each unsealed link, handled from its lower map: a vacuum map's room,
        // another grid level's room, or a per-room level (normal air).
        private void ShareThroughLinks()
        {
            VanillaGasBridge.CollectOpenLinks(map, links);
            for (int i = 0; i < links.Count; i++)
            {
                VanillaGasBridge.ShaftLink link = links[i];
                Entry lower = EntryAt(link.lowerCell);
                Room upperRoom = link.upperCell.GetRoom(link.upperMap);
                if (lower == null || upperRoom == null)
                {
                    continue;
                }
                if (link.upperMap.Biome != null && link.upperMap.Biome.inVacuum)
                {
                    float above = upperRoom.ExposedToSpace ? 0f : 1f - upperRoom.Vacuum;
                    Entry space = new Entry { p = above, cells = upperRoom.ExposedToSpace ? int.MaxValue / 4 : Mathf.Max(upperRoom.CellCount, 1) };
                    Move(lower, space, 1f, above);
                    if (!upperRoom.ExposedToSpace)
                    {
                        upperRoom.Vacuum = Mathf.Clamp01(1f - space.p);
                    }
                    continue;
                }
                StrataAirPressure upperAir = link.upperMap.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid?.Pressure;
                if (upperAir != null && upperAir.byRoom.TryGetValue(upperRoom.ID, out Entry upper))
                {
                    Move(lower, upper, 1f, upper.p);
                    upperAir.MarkChanged(upper);
                    continue;
                }
                if (!upperRoom.UsesOutdoorTemperature)
                {
                    // A per-room level: treat its side as normal air.
                    Move(lower, null, 1f, 1f);
                }
            }
        }

        private void MarkChanged(Entry e)
        {
            WriteRoom(e);
        }

        private void Seep()
        {
            foreach (Entry e in byRoom.Values)
            {
                e.p += Mathf.Clamp(1f - e.p, -WallSeepPerStep, WallSeepPerStep);
            }
        }

        private void WriteBack()
        {
            bool anyVacuum = false;
            foreach (Entry e in byRoom.Values)
            {
                e.p = Mathf.Clamp(e.p, 0f, MaxPressure);
                if (e.p < 0.99f)
                {
                    anyVacuum = true;
                }
                if (Mathf.Abs(e.p - e.start) > ChangedEpsilon || e.room.IsDoorway)
                {
                    WriteRoom(e);
                }
            }
            StrataVacuum.SetGridVacuum(map, anyVacuum);
        }

        private void WriteRoom(Entry e)
        {
            CellIndices indices = map.cellIndices;
            foreach (IntVec3 c in e.room.Cells)
            {
                p[indices.CellToIndex(c)] = e.p;
            }
            e.start = e.p;
        }

        // ---------- saving ----------

        internal void ExposeData(bool seeded)
        {
            byte[] bytes = null;
            if (Scribe.mode == LoadSaveMode.Saving && seeded)
            {
                bytes = new byte[p.Length * 2];
                for (int i = 0; i < p.Length; i++)
                {
                    ushort v = (ushort)Mathf.RoundToInt(Mathf.Clamp01(p[i] / MaxPressure) * 65535f);
                    bytes[i * 2] = (byte)(v & 0xFF);
                    bytes[i * 2 + 1] = (byte)(v >> 8);
                }
            }
            DataExposeUtility.LookByteArray(ref bytes, "strataAirPressure");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                loaded = bytes;
            }
        }
    }
}
