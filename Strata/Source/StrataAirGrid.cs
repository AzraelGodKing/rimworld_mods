using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Per-cell oxygen and CO₂ (Strata 5). One value per cell instead of one
    // per room, so air spreads out from whatever makes or uses it:
    //   - Air moves between neighbouring cells through open faces. Walls and
    //     rock block it, a closed door leaks a little, an open door lets it all.
    //   - Cells open to the sky drift toward the outdoor mix; passable map
    //     edges are held at it; below ground, open cells seep toward the
    //     level's depth mix.
    //   - Pawns breathe O₂ in and CO₂ out on their own cell, plants do the
    //     reverse by day, fires and burning heaters use O₂.
    //   - Natural caves start stale on a new map: thinner the farther they are
    //     from open sky, like Atmosphere Overhaul's seed.
    // The 8x8 blocks that are quiet (no change, no source) are skipped.
    // N₂ and argon are not stored: they are what is left of the depth mix.
    public sealed class StrataAirGrid
    {
        public const int StepTicks = 30;
        private const int BlockShift = 3;
        private const int BlockSize = 1 << BlockShift;

        private const float DiffusionRate = 0.2f;
        private const int DiffusionPasses = 2;
        private const float SkyRelax = 0.1f;
        private const float SleepThreshold = 1e-6f;

        // A closed door's share of an open face.
        internal const float ClosedDoorLeak = 0.02f;
        internal const float PoweredDoorLeak = 0.01f;

        // Stale-air seed (Atmosphere Overhaul's shape): full air within
        // FreshCells of open sky, falling to DeepOxygen at DeepCells.
        private const int StaleFreshCells = 6;
        private const int StaleDeepCells = 30;
        private const float StaleDeepOxygen = 0.08f;
        private const float StaleSealedOxygen = 0.06f;

        public const int O2 = 0;
        public const int CO2 = 1;

        private readonly Map map;
        private readonly int width;
        private readonly int height;
        private readonly int size;
        private readonly int blocksX;
        private readonly int blocksZ;

        private float[][] air = new float[2][];
        private float[] scratch;
        private float[] pass;
        private bool[] blockAwake;
        private bool[] blockProcess;
        private float[] blockChange;

        private bool seeded;

        public readonly StrataAirPressure Pressure;
        public readonly StrataAirTemperature Temperature;
        private bool staleSeedPending;
        private int lastMaskRebuildTick = -99999;
        private const int FullMaskRebuildTicks = 250;

        // Loaded arrays waiting for FinalizeInit sizes to be checked.
        private byte[] loadedO2;
        private byte[] loadedCo2;

        private readonly Dictionary<int, RoomAir> roomAirCache = new Dictionary<int, RoomAir>();
        private int roomAirCacheTick = -1;

        private struct RoomAir
        {
            public float o2;
            public float co2;
        }

        public StrataAirGrid(Map map)
        {
            this.map = map;
            width = map.Size.x;
            height = map.Size.z;
            size = width * height;
            blocksX = (width + BlockSize - 1) >> BlockShift;
            blocksZ = (height + BlockSize - 1) >> BlockShift;
            air[O2] = new float[size];
            air[CO2] = new float[size];
            scratch = new float[size];
            pass = new float[size];
            int blocks = blocksX * blocksZ;
            blockAwake = new bool[blocks];
            blockProcess = new bool[blocks];
            blockChange = new float[blocks];
            Pressure = new StrataAirPressure(map, size);
            Temperature = new StrataAirTemperature(map, size);
        }

        public bool Seeded => seeded;

        // Strata levels and the colony's surface maps.
        public static bool MapEligible(Map map)
        {
            if (map == null)
            {
                return false;
            }
            return StrataMapUtility.IsUnderground(map) || StrataMapUtility.IsUpperLevel(map) || map.IsPlayerHome;
        }

        public static bool ActiveOn(Map map)
        {
            return StrataMod.Settings != null && StrataMod.Settings.perCellAir
                && AtmosphereMapComponent.NaturalAirActive(map) && MapEligible(map);
        }

        internal void Notify_MapGenerated()
        {
            staleSeedPending = true;
        }

        // ---------- reading ----------

        public float At(IntVec3 cell, int gas)
        {
            if (!seeded || !cell.InBounds(map))
            {
                return gas == O2 ? AtmosphericMix.TargetForMap(map).oxygen : AtmosphericMix.TargetForMap(map).carbonDioxide;
            }
            return air[gas][map.cellIndices.CellToIndex(cell)];
        }

        public float At(int index, int gas)
        {
            return air[gas][index];
        }

        public float PassAt(int index)
        {
            return pass[index];
        }

        // Room average from up to 256 sampled cells, held for the tick.
        public float RoomAverage(Room room, int gas)
        {
            if (room == null || !seeded)
            {
                return gas == O2 ? AtmosphericMix.TargetForMap(map).oxygen : AtmosphericMix.TargetForMap(map).carbonDioxide;
            }
            int tick = Find.TickManager.TicksGame;
            if (roomAirCacheTick != tick)
            {
                roomAirCacheTick = tick;
                roomAirCache.Clear();
            }
            if (!roomAirCache.TryGetValue(room.ID, out RoomAir cached))
            {
                cached = SampleRoom(room);
                roomAirCache[room.ID] = cached;
            }
            return gas == O2 ? cached.o2 : cached.co2;
        }

        private RoomAir SampleRoom(Room room)
        {
            int cells = Mathf.Max(room.CellCount, 1);
            int step = Mathf.Max(1, cells / 256);
            int i = 0;
            int n = 0;
            float o2 = 0f;
            float co2 = 0f;
            CellIndices indices = map.cellIndices;
            foreach (IntVec3 c in room.Cells)
            {
                if (i++ % step != 0)
                {
                    continue;
                }
                int idx = indices.CellToIndex(c);
                o2 += air[O2][idx];
                co2 += air[CO2][idx];
                n++;
            }
            if (n == 0)
            {
                AtmosphericMix.TargetMix target = AtmosphericMix.TargetForMap(map);
                return new RoomAir { o2 = target.oxygen, co2 = target.carbonDioxide };
            }
            return new RoomAir { o2 = o2 / n, co2 = co2 / n };
        }

        // ---------- writing (main thread) ----------

        // Adds (or with a negative amount removes) gas on one cell. amount is
        // in cell units: 1 = a whole cell's air.
        public void Add(IntVec3 cell, int gas, float amount)
        {
            if (!seeded || amount == 0f || !cell.InBounds(map))
            {
                return;
            }
            int idx = map.cellIndices.CellToIndex(cell);
            if (pass[idx] <= 0f)
            {
                return;
            }
            float[] field = air[gas];
            field[idx] = Mathf.Clamp01(field[idx] + amount);
            Wake(idx);
        }

        // Spreads a total over a cell and the open cells around it.
        public void AddSpread(IntVec3 center, int gas, float total)
        {
            if (!seeded || total == 0f)
            {
                return;
            }
            int open = 0;
            foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
            {
                IntVec3 c = center + offset;
                if (c.InBounds(map) && pass[map.cellIndices.CellToIndex(c)] > 0f)
                {
                    open++;
                }
            }
            if (open == 0)
            {
                return;
            }
            float each = total / open;
            foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
            {
                Add(center + offset, gas, each);
            }
        }

        // Shifts every cell of a room by amount (room-wide sinks and sources).
        public void AddRoom(Room room, int gas, float amount)
        {
            if (!seeded || room == null || amount == 0f)
            {
                return;
            }
            float[] field = air[gas];
            CellIndices indices = map.cellIndices;
            foreach (IntVec3 c in room.Cells)
            {
                int idx = indices.CellToIndex(c);
                if (pass[idx] > 0f)
                {
                    field[idx] = Mathf.Clamp01(field[idx] + amount);
                    Wake(idx);
                }
            }
        }

        // Moves share of the difference between two cells on two grids.
        internal static void Exchange(StrataAirGrid a, IntVec3 cellA, StrataAirGrid b, IntVec3 cellB, float share)
        {
            if (a == null || b == null || !a.seeded || !b.seeded || !cellA.InBounds(a.map) || !cellB.InBounds(b.map))
            {
                return;
            }
            int ia = a.map.cellIndices.CellToIndex(cellA);
            int ib = b.map.cellIndices.CellToIndex(cellB);
            if (a.pass[ia] <= 0f || b.pass[ib] <= 0f)
            {
                return;
            }
            for (int g = 0; g < 2; g++)
            {
                float delta = (b.air[g][ib] - a.air[g][ia]) * share * 0.5f;
                if (Mathf.Abs(delta) < SleepThreshold)
                {
                    continue;
                }
                a.air[g][ia] += delta;
                b.air[g][ib] -= delta;
                a.Wake(ia);
                b.Wake(ib);
            }
        }

        private void Wake(int idx)
        {
            int x = idx % width;
            int z = idx / width;
            blockAwake[(z >> BlockShift) * blocksX + (x >> BlockShift)] = true;
        }

        // ---------- stepping ----------

        public void Tick(AtmosphereMapComponent atmosphere)
        {
            int tick = Find.TickManager.TicksGame;
            if ((tick + map.uniqueID) % StepTicks != 0)
            {
                return;
            }
            if (!seeded)
            {
                RebuildMask(force: true);
                Seed(atmosphere);
                return;
            }
            RebuildMask(force: tick - lastMaskRebuildTick >= FullMaskRebuildTicks);
            Step();
            atmosphere.MarkCellDensityDirty();
        }

        private void Step()
        {
            AtmosphericMix.TargetMix target = AtmosphericMix.TargetForMap(map);
            PickBlocksToProcess();
            Array.Clear(blockChange, 0, blockChange.Length);
            for (int g = 0; g < 2; g++)
            {
                for (int p = 0; p < DiffusionPasses; p++)
                {
                    Diffuse(air[g]);
                }
            }
            Refresh(target);
            SettleBlocks();
            Pressure.Step();
            Temperature.Step(this);
            StrataAirTemperature.SetActive(map, Temperature);
        }

        private void PickBlocksToProcess()
        {
            for (int bz = 0; bz < blocksZ; bz++)
            {
                for (int bx = 0; bx < blocksX; bx++)
                {
                    int b = bz * blocksX + bx;
                    bool process = blockAwake[b];
                    if (!process)
                    {
                        process = (bx > 0 && blockAwake[b - 1]) || (bx < blocksX - 1 && blockAwake[b + 1])
                            || (bz > 0 && blockAwake[b - blocksX]) || (bz < blocksZ - 1 && blockAwake[b + blocksX]);
                    }
                    blockProcess[b] = process;
                }
            }
        }

        private void Diffuse(float[] field)
        {
            Array.Copy(field, scratch, size);
            for (int bz = 0; bz < blocksZ; bz++)
            {
                for (int bx = 0; bx < blocksX; bx++)
                {
                    int b = bz * blocksX + bx;
                    if (!blockProcess[b])
                    {
                        continue;
                    }
                    int x0 = bx << BlockShift;
                    int z0 = bz << BlockShift;
                    int x1 = Mathf.Min(x0 + BlockSize, width);
                    int z1 = Mathf.Min(z0 + BlockSize, height);
                    float maxChange = blockChange[b];
                    for (int z = z0; z < z1; z++)
                    {
                        int row = z * width;
                        for (int x = x0; x < x1; x++)
                        {
                            int i = row + x;
                            float pi = pass[i];
                            if (pi <= 0f)
                            {
                                continue;
                            }
                            float v = scratch[i];
                            float sum = 0f;
                            if (x > 0)
                            {
                                sum += Face(pi, pass[i - 1]) * (scratch[i - 1] - v);
                            }
                            if (x < width - 1)
                            {
                                sum += Face(pi, pass[i + 1]) * (scratch[i + 1] - v);
                            }
                            if (z > 0)
                            {
                                sum += Face(pi, pass[i - width]) * (scratch[i - width] - v);
                            }
                            if (z < height - 1)
                            {
                                sum += Face(pi, pass[i + width]) * (scratch[i + width] - v);
                            }
                            float change = DiffusionRate * sum;
                            field[i] = v + change;
                            float abs = change < 0f ? -change : change;
                            if (abs > maxChange)
                            {
                                maxChange = abs;
                            }
                        }
                    }
                    blockChange[b] = maxChange;
                }
            }
        }

        private static float Face(float a, float b)
        {
            return a < b ? a : b;
        }

        // Sky, map edge and depth seep pull cells toward the level's mix.
        private void Refresh(AtmosphericMix.TargetMix target)
        {
            bool underground = StrataMapUtility.IsUnderground(map);
            float seep = underground ? Mathf.Clamp01(AtmosphericMix.NaturalReplenishRate(map)) : 0f;
            RoofGrid roofs = map.roofGrid;
            float[] o2 = air[O2];
            float[] co2 = air[CO2];
            for (int bz = 0; bz < blocksZ; bz++)
            {
                for (int bx = 0; bx < blocksX; bx++)
                {
                    int b = bz * blocksX + bx;
                    if (!blockProcess[b])
                    {
                        continue;
                    }
                    int x0 = bx << BlockShift;
                    int z0 = bz << BlockShift;
                    int x1 = Mathf.Min(x0 + BlockSize, width);
                    int z1 = Mathf.Min(z0 + BlockSize, height);
                    float maxChange = blockChange[b];
                    for (int z = z0; z < z1; z++)
                    {
                        for (int x = x0; x < x1; x++)
                        {
                            int i = z * width + x;
                            if (pass[i] <= 0f)
                            {
                                continue;
                            }
                            float rate;
                            bool edge = x == 0 || z == 0 || x == width - 1 || z == height - 1;
                            bool sky = roofs.RoofAt(i) == null;
                            if (edge && sky)
                            {
                                rate = 1f;
                            }
                            else if (sky)
                            {
                                rate = SkyRelax;
                            }
                            else
                            {
                                rate = seep;
                            }
                            if (rate <= 0f)
                            {
                                continue;
                            }
                            float d1 = (target.oxygen - o2[i]) * rate;
                            float d2 = (target.carbonDioxide - co2[i]) * rate;
                            o2[i] += d1;
                            co2[i] += d2;
                            float abs = Mathf.Max(Mathf.Abs(d1), Mathf.Abs(d2));
                            if (abs > maxChange)
                            {
                                maxChange = abs;
                            }
                        }
                    }
                    blockChange[b] = maxChange;
                }
            }
        }

        private void SettleBlocks()
        {
            for (int b = 0; b < blockAwake.Length; b++)
            {
                if (blockProcess[b])
                {
                    blockAwake[b] = blockChange[b] > SleepThreshold;
                }
            }
        }

        // ---------- what passes air ----------

        private void RebuildMask(bool force)
        {
            if (force)
            {
                lastMaskRebuildTick = Find.TickManager.TicksGame;
            }
            Building[] edifices = map.edificeGrid.InnerArray;
            for (int b = 0; b < blockAwake.Length; b++)
            {
                if (!force && !blockAwake[b])
                {
                    continue;
                }
                int bx = b % blocksX;
                int bz = b / blocksX;
                int x0 = bx << BlockShift;
                int z0 = bz << BlockShift;
                int x1 = Mathf.Min(x0 + BlockSize, width);
                int z1 = Mathf.Min(z0 + BlockSize, height);
                for (int z = z0; z < z1; z++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        int i = z * width + x;
                        float now = PassFor(edifices[i], x, z);
                        float was = pass[i];
                        if (now == was)
                        {
                            continue;
                        }
                        pass[i] = now;
                        if (was <= 0f && now > 0f && seeded)
                        {
                            OpenCell(i, x, z);
                        }
                        blockAwake[b] = true;
                    }
                }
            }
            // Doors open and close all the time: check them every step.
            List<Building> doors = map.listerBuildings.allBuildingsColonist;
            for (int d = 0; d < doors.Count; d++)
            {
                if (doors[d] is Building_Door door && door.Spawned)
                {
                    UpdateDoor(door);
                }
            }
        }

        private void UpdateDoor(Building_Door door)
        {
            foreach (IntVec3 c in door.OccupiedRect())
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                int i = map.cellIndices.CellToIndex(c);
                float now = PassFor(door, c.x, c.z);
                if (pass[i] != now)
                {
                    pass[i] = now;
                    Wake(i);
                }
            }
        }

        private float PassFor(Building edifice, int x, int z)
        {
            if (edifice == null)
            {
                return 1f;
            }
            IntVec3 cell = new IntVec3(x, 0, z);
            if (SealedPortalCells.Contains(map, cell))
            {
                return 0f;
            }
            if (edifice is Building_Door door)
            {
                if (door.Open)
                {
                    return 1f;
                }
                return door.DoorPowerOn ? PoweredDoorLeak : ClosedDoorLeak;
            }
            if (SmokeVentUtility.IsVentLike(edifice))
            {
                return SmokeVentUtility.IsOpenVent(edifice) ? 1f : 0f;
            }
            if (edifice.def.Fillage == FillCategory.Full)
            {
                return 0f;
            }
            return 1f;
        }

        // A newly dug or opened cell takes its open neighbours' air.
        private void OpenCell(int i, int x, int z)
        {
            for (int g = 0; g < 2; g++)
            {
                float[] field = air[g];
                float sum = 0f;
                int n = 0;
                if (x > 0 && pass[i - 1] > 0f) { sum += field[i - 1]; n++; }
                if (x < width - 1 && pass[i + 1] > 0f) { sum += field[i + 1]; n++; }
                if (z > 0 && pass[i - width] > 0f) { sum += field[i - width]; n++; }
                if (z < height - 1 && pass[i + width] > 0f) { sum += field[i + width]; n++; }
                if (n > 0)
                {
                    field[i] = sum / n;
                }
            }
            float pSum = 0f;
            int pN = 0;
            if (x > 0 && pass[i - 1] > 0f) { pSum += Pressure.CellValue(i - 1); pN++; }
            if (x < width - 1 && pass[i + 1] > 0f) { pSum += Pressure.CellValue(i + 1); pN++; }
            if (z > 0 && pass[i - width] > 0f) { pSum += Pressure.CellValue(i - width); pN++; }
            if (z < height - 1 && pass[i + width] > 0f) { pSum += Pressure.CellValue(i + width); pN++; }
            Pressure.OpenCell(i, pN > 0 ? pSum / pN : 1f);
        }

        // ---------- seeding ----------

        private void Seed(AtmosphereMapComponent atmosphere)
        {
            AtmosphericMix.TargetMix target = AtmosphericMix.TargetForMap(map);
            if (loadedO2 != null && loadedCo2 != null
                && loadedO2.Length == size * 2 && loadedCo2.Length == size * 2)
            {
                Unpack(loadedO2, air[O2]);
                Unpack(loadedCo2, air[CO2]);
            }
            else
            {
                for (int i = 0; i < size; i++)
                {
                    air[O2][i] = target.oxygen;
                    air[CO2][i] = target.carbonDioxide;
                }
                // Carry over each room's air from the per-room model.
                foreach (Room room in map.regionGrid.AllRooms)
                {
                    if (room == null || room.UsesOutdoorTemperature
                        || !atmosphere.TryGetRoomDensity(room, out float[] density))
                    {
                        continue;
                    }
                    float o2 = density[StrataGasDefOf.Strata_Oxygen.index];
                    float co2 = density[StrataGasDefOf.Strata_CarbonDioxide.index];
                    if (o2 <= 0f)
                    {
                        continue;
                    }
                    foreach (IntVec3 c in room.Cells)
                    {
                        int idx = map.cellIndices.CellToIndex(c);
                        air[O2][idx] = o2;
                        air[CO2][idx] = co2;
                    }
                }
                if (staleSeedPending)
                {
                    SeedStaleAir(target);
                }
            }
            Pressure.Seed();
            staleSeedPending = false;
            loadedO2 = null;
            loadedCo2 = null;
            for (int b = 0; b < blockAwake.Length; b++)
            {
                blockAwake[b] = true;
            }
            seeded = true;
        }

        // Natural caves under rock start thin: full air within 6 cells of open
        // sky, down to 8% at 30. A sealed natural pocket with nothing of the
        // colony's in it starts at 6%. A Strata level's landing area is the
        // colony's way in and keeps normal air.
        private void SeedStaleAir(AtmosphericMix.TargetMix target)
        {
            int[] dist = new int[size];
            Queue<int> queue = new Queue<int>();
            for (int i = 0; i < size; i++)
            {
                dist[i] = int.MaxValue;
                if (pass[i] > 0f && map.roofGrid.RoofAt(i) == null)
                {
                    dist[i] = 0;
                    queue.Enqueue(i);
                }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % width;
                int z = i / width;
                TryVisit(i, x > 0 ? i - 1 : -1);
                TryVisit(i, x < width - 1 ? i + 1 : -1);
                TryVisit(i, z > 0 ? i - width : -1);
                TryVisit(i, z < height - 1 ? i + width : -1);
            }

            void TryVisit(int from, int to)
            {
                if (to < 0 || pass[to] <= 0f || dist[to] != int.MaxValue)
                {
                    return;
                }
                dist[to] = dist[from] + 1;
                queue.Enqueue(to);
            }

            HashSet<Room> landingRooms = new HashSet<Room>();
            foreach (Thing portal in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(portal))
                {
                    Room room = c.InBounds(map) ? c.GetRoom(map) : null;
                    if (room != null)
                    {
                        landingRooms.Add(room);
                    }
                }
            }

            for (int i = 0; i < size; i++)
            {
                if (pass[i] <= 0f)
                {
                    continue;
                }
                RoofDef roof = map.roofGrid.RoofAt(i);
                if (roof == null || !roof.isNatural)
                {
                    continue;
                }
                IntVec3 cell = map.cellIndices.IndexToCell(i);
                Room room = cell.GetRoom(map);
                if (room != null && landingRooms.Contains(room))
                {
                    continue;
                }
                float t = dist[i] == int.MaxValue ? 1f : Mathf.Clamp01((dist[i] - StaleFreshCells) / (float)(StaleDeepCells - StaleFreshCells));
                t = t * t * (3f - 2f * t);
                float o2 = Mathf.Lerp(target.oxygen, StaleDeepOxygen, t);
                if (dist[i] == int.MaxValue && room != null && !room.TouchesMapEdge && SealedNaturalPocket(room))
                {
                    o2 = StaleSealedOxygen;
                }
                if (o2 < air[O2][i])
                {
                    // Lost O₂ went to CO₂ over the ages.
                    air[CO2][i] += (air[O2][i] - o2) * 0.5f;
                    air[O2][i] = o2;
                }
            }
        }

        private static bool SealedNaturalPocket(Room room)
        {
            foreach (Thing thing in room.ContainedAndAdjacentThings)
            {
                if (thing.Faction != null && thing.Faction.def.humanlikeFaction)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------- saving ----------

        public void ExposeData()
        {
            byte[] o2 = null;
            byte[] co2 = null;
            if (Scribe.mode == LoadSaveMode.Saving && seeded)
            {
                o2 = Pack(air[O2]);
                co2 = Pack(air[CO2]);
            }
            DataExposeUtility.LookByteArray(ref o2, "strataAirO2");
            DataExposeUtility.LookByteArray(ref co2, "strataAirCO2");
            Scribe_Values.Look(ref staleSeedPending, "strataAirStaleSeedPending", defaultValue: false);
            Pressure.ExposeData(seeded);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                loadedO2 = o2;
                loadedCo2 = co2;
            }
        }

        private static byte[] Pack(float[] field)
        {
            byte[] bytes = new byte[field.Length * 2];
            for (int i = 0; i < field.Length; i++)
            {
                ushort v = (ushort)Mathf.RoundToInt(Mathf.Clamp01(field[i]) * 65535f);
                bytes[i * 2] = (byte)(v & 0xFF);
                bytes[i * 2 + 1] = (byte)(v >> 8);
            }
            return bytes;
        }

        private static void Unpack(byte[] bytes, float[] field)
        {
            for (int i = 0; i < field.Length; i++)
            {
                ushort v = (ushort)(bytes[i * 2] | (bytes[i * 2 + 1] << 8));
                field[i] = v / 65535f;
            }
        }
    }

    [DefOf]
    public static class StrataHediffDefOf
    {
        public static HediffDef Strata_ShortOfBreath;

        static StrataHediffDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(StrataHediffDefOf));
        }
    }
}
