using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Air temperature per cell inside rooms, on maps where the per-cell grid
    // runs. The game still decides each room's average: walls, roofs, vents,
    // open doors and the outdoors work as before, and every change it makes
    // to a room is spread over the room's cells. What the grid adds is where
    // the heat sits:
    //   - Heaters, coolers, fires and anything else that pushes heat put half
    //     of it into the cells around them and take that much back evenly
    //     from the room, so the average stays the game's.
    //   - Heat then spreads cell to cell within the room.
    // Every cell-temperature read (pawn comfort, plants, food, the readout)
    // gets the cell's own value. Outdoors and doorways use the game's.
    public sealed class StrataAirTemperature
    {
        private const float LocalShare = 0.5f;
        private const float DiffusionRate = 0.2f;
        private const int DiffusionPasses = 2;
        private const int MaxPending = 4096;

        private static StrataAirTemperature[] byMapIndex = new StrataAirTemperature[8];

        private readonly Map map;
        private readonly int width;
        private readonly int height;
        private readonly float[] temp;
        private readonly float[] scratch;
        // Room ID per cell for the last step; -1 outside any indoor room.
        private readonly int[] roomOf;
        private readonly List<Pending> pending = new List<Pending>();
        private readonly List<Room> rooms = new List<Room>();
        private bool seeded;

        private struct Pending
        {
            public IntVec3 cell;
            public float energy;
        }

        public StrataAirTemperature(Map map, int size)
        {
            this.map = map;
            width = map.Size.x;
            height = map.Size.z;
            temp = new float[size];
            scratch = new float[size];
            roomOf = new int[size];
            for (int i = 0; i < size; i++)
            {
                roomOf[i] = -1;
            }
        }

        // ---------- fast lookup for the game's temperature reads ----------

        internal static void SetActive(Map map, StrataAirTemperature t)
        {
            int index = map.Index;
            if (index < 0)
            {
                return;
            }
            if (index >= byMapIndex.Length)
            {
                System.Array.Resize(ref byMapIndex, index + 8);
            }
            byMapIndex[index] = t;
        }

        // Map indices shift when a map goes: drop everything, the next step
        // of each grid map puts itself back.
        internal static void ResetLookup()
        {
            System.Array.Clear(byMapIndex, 0, byMapIndex.Length);
        }

        internal static bool TryGet(Map map, IntVec3 c, out float celsius)
        {
            celsius = 0f;
            if (map == null)
            {
                return false;
            }
            int index = map.Index;
            if (index < 0 || index >= byMapIndex.Length)
            {
                return false;
            }
            StrataAirTemperature t = byMapIndex[index];
            if (t == null || t.map != map || !t.seeded || !c.InBounds(map))
            {
                return false;
            }
            int i = map.cellIndices.CellToIndex(c);
            if (t.roomOf[i] < 0)
            {
                return false;
            }
            celsius = t.temp[i];
            return true;
        }

        // ---------- heat sources ----------

        internal void QueueHeat(IntVec3 cell, float energy)
        {
            if (pending.Count < MaxPending && energy != 0f)
            {
                pending.Add(new Pending { cell = cell, energy = energy });
            }
        }

        // Evens out the air of a set of cells by share (a fan stirring a room).
        internal void Blend(List<IntVec3> cells, float share)
        {
            if (!seeded || cells.Count < 2)
            {
                return;
            }
            CellIndices indices = map.cellIndices;
            float sum = 0f;
            for (int i = 0; i < cells.Count; i++)
            {
                sum += temp[indices.CellToIndex(cells[i])];
            }
            float mean = sum / cells.Count;
            for (int i = 0; i < cells.Count; i++)
            {
                int idx = indices.CellToIndex(cells[i]);
                temp[idx] += (mean - temp[idx]) * share;
            }
        }

        // Moves one cell's air toward another's (a fan blowing from one to the other).
        internal void Pull(IntVec3 from, IntVec3 to, float share)
        {
            if (!seeded || !from.InBounds(map) || !to.InBounds(map))
            {
                return;
            }
            CellIndices indices = map.cellIndices;
            int a = indices.CellToIndex(from);
            int b = indices.CellToIndex(to);
            temp[b] += (temp[a] - temp[b]) * share;
        }

        // ---------- stepping ----------

        internal void Step(StrataAirGrid grid)
        {
            CollectRooms();
            MatchRoomAverages();
            ApplyPending();
            for (int p = 0; p < DiffusionPasses; p++)
            {
                Diffuse(grid);
            }
            seeded = true;
        }

        private void CollectRooms()
        {
            rooms.Clear();
            for (int i = 0; i < roomOf.Length; i++)
            {
                roomOf[i] = -1;
            }
            CellIndices indices = map.cellIndices;
            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room == null || room.UsesOutdoorTemperature || room.IsDoorway)
                {
                    continue;
                }
                rooms.Add(room);
                foreach (IntVec3 c in room.Cells)
                {
                    roomOf[indices.CellToIndex(c)] = room.ID;
                }
            }
        }

        // Shift each room's cells so their average is the game's room
        // temperature: whatever the game did to the room since last step.
        private void MatchRoomAverages()
        {
            CellIndices indices = map.cellIndices;
            for (int r = 0; r < rooms.Count; r++)
            {
                Room room = rooms[r];
                float target = room.Temperature;
                float sum = 0f;
                int n = 0;
                bool fresh = false;
                foreach (IntVec3 c in room.Cells)
                {
                    int i = indices.CellToIndex(c);
                    float v = temp[i];
                    if (!seeded || float.IsNaN(v) || v < -300f || v > 2000f)
                    {
                        fresh = true;
                    }
                    sum += v;
                    n++;
                }
                if (n == 0)
                {
                    continue;
                }
                float shift = fresh ? 0f : target - sum / n;
                foreach (IntVec3 c in room.Cells)
                {
                    int i = indices.CellToIndex(c);
                    temp[i] = fresh ? target : temp[i] + shift;
                }
            }
        }

        private void ApplyPending()
        {
            CellIndices indices = map.cellIndices;
            for (int k = 0; k < pending.Count; k++)
            {
                IntVec3 center = pending[k].cell;
                if (!center.InBounds(map))
                {
                    continue;
                }
                Room room = center.GetRoom(map);
                if (room == null || room.UsesOutdoorTemperature || room.IsDoorway || room.CellCount <= 1)
                {
                    continue;
                }
                // The game raised the whole room by energy / cells; move half
                // of that rise to the cells around the source.
                float total = pending[k].energy * LocalShare / room.CellCount;
                int local = 0;
                foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                {
                    IntVec3 c = center + offset;
                    if (c.InBounds(map) && roomOf[indices.CellToIndex(c)] == room.ID)
                    {
                        local++;
                    }
                }
                if (local == 0)
                {
                    continue;
                }
                float evenly = total * room.CellCount;
                float perLocal = evenly / local;
                float perCell = evenly / room.CellCount;
                foreach (IntVec3 c in room.Cells)
                {
                    temp[indices.CellToIndex(c)] -= perCell;
                }
                foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                {
                    IntVec3 c = center + offset;
                    if (c.InBounds(map))
                    {
                        int i = indices.CellToIndex(c);
                        if (roomOf[i] == room.ID)
                        {
                            temp[i] += perLocal;
                        }
                    }
                }
            }
            pending.Clear();
        }

        // Spreads heat between neighbouring cells of the same room.
        private void Diffuse(StrataAirGrid grid)
        {
            System.Array.Copy(temp, scratch, temp.Length);
            for (int z = 0; z < height; z++)
            {
                int row = z * width;
                for (int x = 0; x < width; x++)
                {
                    int i = row + x;
                    int id = roomOf[i];
                    if (id < 0)
                    {
                        continue;
                    }
                    float v = scratch[i];
                    float sum = 0f;
                    if (x > 0 && roomOf[i - 1] == id)
                    {
                        sum += scratch[i - 1] - v;
                    }
                    if (x < width - 1 && roomOf[i + 1] == id)
                    {
                        sum += scratch[i + 1] - v;
                    }
                    if (z > 0 && roomOf[i - width] == id)
                    {
                        sum += scratch[i - width] - v;
                    }
                    if (z < height - 1 && roomOf[i + width] == id)
                    {
                        sum += scratch[i + width] - v;
                    }
                    temp[i] = v + DiffusionRate * sum;
                }
            }
        }
    }

    // Every cell-temperature read gets the cell's own value indoors.
    [HarmonyPatch(typeof(GenTemperature), nameof(GenTemperature.GetTemperatureForCell))]
    public static class Patch_GenTemperature_GetTemperatureForCell_Air
    {
        public static void Postfix(IntVec3 c, Map map, ref float __result)
        {
            if (StrataAirTemperature.TryGet(map, c, out float celsius))
            {
                __result = celsius;
            }
        }
    }

    // Heat pushed into a room lands near its source first.
    [HarmonyPatch(typeof(GenTemperature), nameof(GenTemperature.PushHeat), new[] { typeof(IntVec3), typeof(Map), typeof(float) })]
    public static class Patch_GenTemperature_PushHeat_Air
    {
        public static void Postfix(IntVec3 c, Map map, float energy, bool __result)
        {
            if (!__result || map == null)
            {
                return;
            }
            StrataAirGrid grid = map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid;
            grid?.Temperature.QueueHeat(c, energy);
        }
    }
}
