using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    public enum StrataAirMoverMode
    {
        // Stirs the air of its own room within radius (a ceiling or floor fan).
        Circulate,
        // Pushes the air behind it out in front, up to radius cells (a blower).
        Blow,
        // Mounted in a wall: moves air from the back cell to the front cell.
        Through,
        // Drilled to the surface: pulls the cells around it toward fresh air.
        Shaft
    }

    public class CompProperties_StrataAirMover : CompProperties
    {
        public StrataAirMoverMode mode = StrataAirMoverMode.Circulate;
        public float radius = 4f;
        // Share of the difference that moves each run (60 ticks).
        public float strength = 0.3f;
        // Through and Shaft: cells of air moved each run at full push.
        public float airPerRun = 0.5f;

        public CompProperties_StrataAirMover()
        {
            compClass = typeof(CompStrataAirMover);
        }
    }

    // Fans, blowers, wall fans and ventilation shafts. On the per-cell grid
    // they move oxygen, CO₂, pressure and heat; on maps where Atmosphere
    // Overhaul runs the air they move Overhaul's oxygen instead.
    public class CompStrataAirMover : ThingComp
    {
        private const float ThroughHeatRate = 4f;

        private static readonly List<IntVec3> cells = new List<IntVec3>();

        public CompProperties_StrataAirMover Props => (CompProperties_StrataAirMover)props;

        public bool Running
        {
            get
            {
                CompPowerTrader power = parent.GetComp<CompPowerTrader>();
                if (power != null && !power.PowerOn)
                {
                    return false;
                }
                CompFlickable flick = parent.GetComp<CompFlickable>();
                return flick == null || flick.SwitchIsOn;
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            parent.Map.GetComponent<AtmosphereMapComponent>()?.AirMovers.Add(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            map.GetComponent<AtmosphereMapComponent>()?.AirMovers.Remove(this);
            base.PostDeSpawn(map, mode);
        }

        // Run by the map every 60 ticks, so a building whose own tick skips
        // its comps (another mod's fan) still moves air.
        internal static void RunAll(AtmosphereMapComponent atmosphere, StrataAirGrid grid)
        {
            foreach (CompStrataAirMover mover in atmosphere.AirMovers)
            {
                if (!mover.parent.Spawned || !mover.Running)
                {
                    continue;
                }
                if (grid != null)
                {
                    mover.RunOnGrid(atmosphere.map, grid);
                }
                else
                {
                    mover.RunOnOverhaul(atmosphere.map);
                }
            }
        }

        private IntVec3 Back => parent.Position - parent.Rotation.FacingCell;
        private IntVec3 Front => parent.Position + parent.Rotation.FacingCell;

        private void RunOnGrid(Map map, StrataAirGrid grid)
        {
            switch (Props.mode)
            {
                case StrataAirMoverMode.Circulate:
                    Circulate(map, grid);
                    break;
                case StrataAirMoverMode.Blow:
                    Blow(map, grid);
                    break;
                case StrataAirMoverMode.Through:
                    Through(map, grid);
                    break;
                case StrataAirMoverMode.Shaft:
                    Shaft(map, grid);
                    break;
            }
        }

        private void Circulate(Map map, StrataAirGrid grid)
        {
            Room room = parent.GetRoom();
            if (room == null || room.UsesOutdoorTemperature)
            {
                return;
            }
            CollectRoomCells(map, grid, room);
            if (cells.Count < 2)
            {
                return;
            }
            for (int gas = 0; gas < 2; gas++)
            {
                float sum = 0f;
                for (int i = 0; i < cells.Count; i++)
                {
                    sum += grid.At(cells[i], gas);
                }
                float mean = sum / cells.Count;
                for (int i = 0; i < cells.Count; i++)
                {
                    Toward(grid, cells[i], gas, mean, Props.strength);
                }
            }
            grid.Temperature.Blend(cells, Props.strength);
        }

        private void Blow(Map map, StrataAirGrid grid)
        {
            IntVec3 source = Back;
            if (!Open(map, grid, source))
            {
                source = parent.Position;
            }
            IntVec3 step = parent.Rotation.FacingCell;
            int range = Mathf.Max(1, Mathf.RoundToInt(Props.radius));
            IntVec3 cell = parent.Position;
            for (int k = 1; k <= range; k++)
            {
                cell += step;
                if (!Open(map, grid, cell))
                {
                    break;
                }
                float share = Props.strength * (1f - (k - 1f) / range);
                for (int gas = 0; gas < 2; gas++)
                {
                    Toward(grid, cell, gas, grid.At(source, gas), share);
                }
                grid.Temperature.Pull(source, cell, share);
            }
        }

        private void Through(Map map, StrataAirGrid grid)
        {
            IntVec3 back = Back;
            IntVec3 front = Front;
            if (!Open(map, grid, back))
            {
                return;
            }
            float pBack = grid.Pressure.At(back);
            if (SmokeVentUtility.ExhaustOpensIntoDuct(parent, out HashSet<IntVec3> duct)
                && SmokeVentUtility.DuctNetworkReachesOutdoor(map, duct))
            {
                // Out through the duct: the room only loses air.
                grid.Pressure.AddAir(back, -Props.airPerRun * Mathf.Clamp01(pBack * 1.25f - 1f));
                return;
            }
            if (!Open(map, grid, front))
            {
                return;
            }
            float pFront = grid.Pressure.At(front);
            // A fan only builds a small pressure difference.
            float push = Props.airPerRun * Mathf.Clamp01(pBack * 1.25f - pFront);
            if (push > 0f)
            {
                grid.Pressure.AddAir(back, -push);
                grid.Pressure.AddAir(front, push);
            }
            for (int gas = 0; gas < 2; gas++)
            {
                Toward(grid, front, gas, grid.At(back, gas), Props.strength);
            }
            if (parent is Building building)
            {
                GenTemperature.EqualizeTemperaturesThroughBuilding(building, ThroughHeatRate * Props.strength, twoWay: true);
            }
        }

        private void Shaft(Map map, StrataAirGrid grid)
        {
            AtmosphericMix.TargetMix fresh = AtmosphericMix.TargetForMap(map);
            foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
            {
                IntVec3 cell = parent.Position + offset;
                if (!Open(map, grid, cell))
                {
                    continue;
                }
                Toward(grid, cell, StrataAirGrid.O2, fresh.oxygen, Props.strength);
                Toward(grid, cell, StrataAirGrid.CO2, fresh.carbonDioxide, Props.strength);
            }
            float p = grid.Pressure.At(parent.Position);
            grid.Pressure.AddAir(parent.Position, (1f - p) * Props.airPerRun);
        }

        private void RunOnOverhaul(Map map)
        {
            switch (Props.mode)
            {
                case StrataAirMoverMode.Circulate:
                {
                    Room room = parent.GetRoom();
                    if (room == null || room.UsesOutdoorTemperature)
                    {
                        return;
                    }
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(parent.Position, Props.radius, false))
                    {
                        if (cell.InBounds(map) && cell.GetRoom(map) == room)
                        {
                            StrataAtmosphereOverhaulSoftCompat.PullOxygen(map, parent.Position, cell, Props.strength * 0.5f);
                        }
                    }
                    break;
                }
                case StrataAirMoverMode.Blow:
                {
                    IntVec3 cell = parent.Position;
                    int range = Mathf.Max(1, Mathf.RoundToInt(Props.radius));
                    for (int k = 1; k <= range; k++)
                    {
                        cell += parent.Rotation.FacingCell;
                        if (!cell.InBounds(map) || cell.Impassable(map))
                        {
                            break;
                        }
                        StrataAtmosphereOverhaulSoftCompat.PullOxygen(map, Back, cell, Props.strength * (1f - (k - 1f) / range));
                    }
                    break;
                }
                case StrataAirMoverMode.Through:
                    StrataAtmosphereOverhaulSoftCompat.PullOxygen(map, Back, Front, Props.strength);
                    break;
                case StrataAirMoverMode.Shaft:
                    foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                    {
                        IntVec3 cell = parent.Position + offset;
                        if (StrataAtmosphereOverhaulSoftCompat.TryGetOxygen(map, cell, out float percent))
                        {
                            float delta = (21f - percent) * Props.strength;
                            if (Mathf.Abs(delta) >= 1f)
                            {
                                StrataAtmosphereOverhaulSoftCompat.AddOxygen(map, cell, delta);
                            }
                        }
                    }
                    break;
            }
        }

        private void CollectRoomCells(Map map, StrataAirGrid grid, Room room)
        {
            cells.Clear();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(parent.Position, Props.radius, true))
            {
                if (Open(map, grid, cell) && cell.GetRoom(map) == room)
                {
                    cells.Add(cell);
                }
            }
        }

        private static bool Open(Map map, StrataAirGrid grid, IntVec3 cell)
        {
            return cell.InBounds(map) && grid.PassAt(map.cellIndices.CellToIndex(cell)) > 0f;
        }

        private static void Toward(StrataAirGrid grid, IntVec3 cell, int gas, float target, float share)
        {
            float delta = (target - grid.At(cell, gas)) * share;
            if (delta != 0f)
            {
                grid.Add(cell, gas, delta);
            }
        }

        public override string CompInspectStringExtra()
        {
            Map map = parent.Map;
            if (map == null || parent.GetComp<CompExhaustVent>() != null)
            {
                // The exhaust fan still clears Strata's gases off the grid.
                return null;
            }
            if (map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid == null
                && !StrataAtmosphereOverhaulSoftCompat.OwnsAir(map))
            {
                return "Strata_AirMoverIdle".Translate();
            }
            return null;
        }
    }

    // Gas pipes on the per-cell grid: rooms on one network even out their
    // O₂ and CO₂, and a network open to the outside pulls them toward fresh air.
    internal static class StrataAirDucts
    {
        private const float MinShift = 0.0005f;

        private static readonly List<Room> rooms = new List<Room>();
        private static readonly float[] shifts = new float[64];

        internal static void Run(Map map, StrataAirGrid grid)
        {
            GasPipeUtility.ForEachNetwork(map, network =>
            {
                HashSet<Room> onNetwork = GasPipeUtility.RoomsOnNetwork(map, network);
                rooms.Clear();
                foreach (Room room in onNetwork)
                {
                    if (!room.UsesOutdoorTemperature && rooms.Count < shifts.Length)
                    {
                        rooms.Add(room);
                    }
                }
                if (rooms.Count == 0)
                {
                    return;
                }
                bool outdoor = GasPipeUtility.NetworkReachesOutdoor(map, network);
                AtmosphericMix.TargetMix fresh = AtmosphericMix.TargetForMap(map);
                for (int gas = 0; gas < 2; gas++)
                {
                    float sum = 0f;
                    for (int i = 0; i < rooms.Count; i++)
                    {
                        sum += grid.RoomAverage(rooms[i], gas);
                    }
                    float mean = sum / rooms.Count;
                    float freshValue = gas == StrataAirGrid.O2 ? fresh.oxygen : fresh.carbonDioxide;
                    for (int i = 0; i < rooms.Count; i++)
                    {
                        float current = grid.RoomAverage(rooms[i], gas);
                        float shift = rooms.Count > 1 ? (mean - current) * GasPipeUtility.PipeInteriorFlow : 0f;
                        if (outdoor)
                        {
                            shift += (freshValue - current) * GasPipeUtility.PipeOutdoorDrain;
                        }
                        shifts[i] = shift;
                    }
                    for (int i = 0; i < rooms.Count; i++)
                    {
                        if (Mathf.Abs(shifts[i]) >= MinShift)
                        {
                            grid.AddRoom(rooms[i], gas, shifts[i]);
                        }
                    }
                }
            });
        }
    }
}
