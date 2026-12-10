using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Ties Strata's room oxygen and CO₂ to the game's own systems. All of it
    // needs Natural gases on, and only sealed levels below ground (where
    // Strata tracks breathing at all) are affected:
    //   - A fire burns the room's O₂ and gives off CO₂. Below 12% O₂ it
    //     starts to choke and goes out, like a fire in vacuum.
    //   - The game's tox gas, rot stink and blind smoke fill space: a room
    //     thick with them has that much less air to breathe.
    //   - The game's life support unit (Odyssey) pumps O₂ and takes CO₂ out
    //     like Strata's oxygen and CO₂ pumps.
    //   - Gas masks and vac suits count: ToxicEnvironmentResistance cuts
    //     harm from Strata's foul gases, VacuumResistance cuts hypoxia and
    //     CO₂ buildup.
    internal static class StrataAirHooks
    {
        // Per fire per cycle at full size, in a room of the reference size.
        internal const float FireOxygenPerCycle = 0.004f;
        internal const float FireCo2PerCycle = 0.0035f;
        internal const float FireChokeOxygen = 0.12f;
        private const float FireChokeDamage = 12f;

        // Odyssey life support unit, per cycle while powered.
        internal const float LifeSupportOxygenPerCycle = 0.008f;
        internal const float LifeSupportCo2PerCycle = 0.008f;

        // Room cells sampled to estimate how much of a room the game's gas fills.
        private const int GasSampleCells = 48;

        private static readonly Dictionary<int, float> gasFractionByRoom = new Dictionary<int, float>();
        private static int gasFractionTick = -1;

        internal static void RunCycle(AtmosphereMapComponent atmosphere, float volumeReferenceCells, bool perCellAir)
        {
            Map map = atmosphere.map;
            if (!perCellAir)
            {
                // The per-cell grid burns fires on their own cells.
                ProcessFires(atmosphere, map, volumeReferenceCells);
            }
            ProcessLifeSupport(atmosphere, map, perCellAir);
        }

        private static void ProcessFires(AtmosphereMapComponent atmosphere, Map map, float volumeReferenceCells)
        {
            List<Thing> fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire);
            if (fires.Count == 0)
            {
                return;
            }
            StrataGasDef oxygen = StrataGasDefOf.Strata_Oxygen;
            StrataGasDef co2 = StrataGasDefOf.Strata_CarbonDioxide;
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                if (fires[i] is not Fire fire || !fire.Spawned)
                {
                    continue;
                }
                Room room = fire.GetRoom();
                if (!AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room))
                {
                    continue;
                }
                float o2 = atmosphere.DensityInRoom(room, oxygen);
                if (o2 < FireChokeOxygen)
                {
                    // Too little air to burn: the same damage a fire takes in vacuum.
                    float starved = 1f - o2 / FireChokeOxygen;
                    fire.TakeDamage(new DamageInfo(DamageDefOf.Extinguish, FireChokeDamage * starved));
                    if (!fire.Spawned)
                    {
                        continue;
                    }
                }
                float scale = fire.fireSize * Mathf.Min(1f, volumeReferenceCells / Mathf.Max(room.CellCount, 1));
                atmosphere.ConsumeGasFromRoomPublic(room, oxygen, FireOxygenPerCycle * scale);
                atmosphere.AddGasToRoomPublic(room, co2, FireCo2PerCycle * scale, fire.Position, bypassCap: true);
            }
        }

        private static void ProcessLifeSupport(AtmosphereMapComponent atmosphere, Map map, bool perCellAir)
        {
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i] is not Building_LifeSupportUnit unit || !unit.Spawned)
                {
                    continue;
                }
                CompPowerTrader power = unit.GetComp<CompPowerTrader>();
                if (power != null && !power.PowerOn)
                {
                    continue;
                }
                Room room = unit.GetRoom();
                if (!perCellAir && !AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room))
                {
                    continue;
                }
                atmosphere.AddGasToRoomPublic(room, StrataGasDefOf.Strata_Oxygen, LifeSupportOxygenPerCycle,
                    unit.Position, bypassCap: true);
                atmosphere.ConsumeGasFromRoomPublic(room, StrataGasDefOf.Strata_CarbonDioxide, LifeSupportCo2PerCycle);
            }
        }

        // Share of the room (0-1) the game's gases take up, from a spread of
        // its cells. Held for the tick: AffectPawns asks per pawn.
        internal static float VanillaGasFraction(Map map, Room room)
        {
            if (map == null || room == null || !map.gasGrid.CalculateGasEffects)
            {
                return 0f;
            }
            int tick = Find.TickManager.TicksGame;
            if (gasFractionTick != tick)
            {
                gasFractionTick = tick;
                gasFractionByRoom.Clear();
            }
            if (gasFractionByRoom.TryGetValue(room.ID, out float cached))
            {
                return cached;
            }
            float fraction = SampleGasFraction(map, room);
            gasFractionByRoom[room.ID] = fraction;
            return fraction;
        }

        // The game's gases on one cell, as a share of its air (per-cell air model).
        internal static float VanillaGasFractionAt(Map map, IntVec3 cell)
        {
            if (map == null || !map.gasGrid.CalculateGasEffects || !cell.InBounds(map))
            {
                return 0f;
            }
            GasGrid grid = map.gasGrid;
            int sum = grid.DensityAt(cell, GasType.BlindSmoke)
                + grid.DensityAt(cell, GasType.ToxGas)
                + grid.DensityAt(cell, GasType.RotStink);
            return Mathf.Clamp01(Mathf.Min(sum, 255) / 255f + StrataAirModSupport.CeSmokeAt(map, cell));
        }

        private static float SampleGasFraction(Map map, Room room)
        {
            int cellCount = room.CellCount;
            if (cellCount <= 0)
            {
                return 0f;
            }
            int step = Mathf.Max(1, cellCount / GasSampleCells);
            int index = 0;
            int sampled = 0;
            float total = 0f;
            GasGrid grid = map.gasGrid;
            foreach (IntVec3 cell in room.Cells)
            {
                if (index++ % step != 0)
                {
                    continue;
                }
                sampled++;
                int sum = grid.DensityAt(cell, GasType.BlindSmoke)
                    + grid.DensityAt(cell, GasType.ToxGas)
                    + grid.DensityAt(cell, GasType.RotStink);
                total += Mathf.Min(sum, 255) / 255f;
            }
            return sampled == 0 ? 0f : total / sampled;
        }

        // 0 = fully protected, 1 = no protection.
        internal static float Exposure(Pawn pawn, StrataGasDef gas)
        {
            StatDef stat = gas.harmWhenBelow || gas == StrataGasDefOf.Strata_CarbonDioxide
                ? StatDefOf.VacuumResistance
                : StatDefOf.ToxicEnvironmentResistance;
            if (stat == null)
            {
                return 1f;
            }
            return 1f - Mathf.Clamp01(pawn.GetStatValue(stat, applyPostProcess: true, cacheStaleAfterTicks: 250));
        }
    }
}
