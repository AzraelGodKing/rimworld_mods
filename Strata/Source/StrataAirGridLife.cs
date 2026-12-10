using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // What uses and makes air on the per-cell grid, on its own 60-tick beat.
    // Rates follow Atmosphere Overhaul's (a cell is 5 m³ of air):
    //   - A pawn breathes in about 0.0245 m³ of O₂ an hour, scaled by how fast
    //     it gets hungry, and breathes out CO₂ at 0.85 of that.
    //   - A grown plant in light makes O₂ from CO₂; every plant respires a
    //     little, faster when warm.
    //   - A fire uses O₂ by its size and how much O₂ there is, gives off CO₂,
    //     and chokes out near 12.8%. Lit fueled heaters burn the same way.
    // Under open sky every effect is 1% as strong: the air there is endless.
    internal static class StrataAirGridLife
    {
        internal const int IntervalTicks = 60;
        private const int PlantIntervalTicks = 250;

        private const float CellCubicMetres = 5f;
        private const float GameHourTicks = 2500f;

        // O₂ per pawn per tick, as a share of one cell's air.
        private const float BreathO2PerTick = 0.0245f / CellCubicMetres / GameHourTicks;
        private const float RespiratoryQuotient = 0.85f;
        private const float HumanFoodFallPerTick = 2.6666667E-05f;

        // Per plant per tick at full growth, as a share of one cell's air.
        private const float PlantMakePerTick = 4.19e-7f;
        private const float PlantRespirePerTick = 8.07e-8f;
        // CO₂ a plant needs to grow at full speed.
        internal const float PlantFullCo2 = 0.00015f;

        // Fire: O₂ per 150 ticks at full size and factor, as a share of a cell.
        private const float FireO2Per150Ticks = 0.027f;
        private const float FireChokeDamage = 20f;

        private const float SkyFactor = 0.01f;

        private static readonly List<Thing> scratch = new List<Thing>();

        internal static void Tick(AtmosphereMapComponent atmosphere, StrataAirGrid grid)
        {
            Map map = atmosphere.map;
            int tick = Find.TickManager.TicksGame;
            if ((tick + map.uniqueID) % IntervalTicks != 0)
            {
                return;
            }
            Breathe(map, grid);
            BurnFires(map, grid);
            BurnHeaters(map, grid);
            ShareThroughLinks(map, grid);
            StrataAirDucts.Run(map, grid);
            CompStrataAirMover.RunAll(atmosphere, grid);
            StrataAirPressureHarm.Tick(map, grid, IntervalTicks);
            if ((tick + map.uniqueID) % PlantIntervalTicks < IntervalTicks)
            {
                Plants(map, grid);
            }
        }

        private static float RoofFactor(Map map, IntVec3 cell)
        {
            return cell.Roofed(map) ? 1f : SkyFactor;
        }

        internal static float Metabolism(Pawn pawn)
        {
            Need_Food food = pawn.needs?.food;
            if (food == null)
            {
                return pawn.BodySize;
            }
            return Mathf.Clamp(food.FoodFallPerTick / HumanFoodFallPerTick, 0.1f, 5f);
        }

        private static void Breathe(Map map, StrataAirGrid grid)
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.Dead || pawn.RaceProps == null || !pawn.Spawned)
                {
                    continue;
                }
                IntVec3 cell = pawn.Position;
                if (StrataPawnUtility.IsPlantBreather(pawn))
                {
                    float made = PlantMakePerTick * IntervalTicks * pawn.BodySize * RoofFactor(map, cell);
                    grid.Add(cell, StrataAirGrid.CO2, -made);
                    grid.Add(cell, StrataAirGrid.O2, made);
                    continue;
                }
                if (!pawn.RaceProps.IsFlesh || !StrataLevelPerfUtility.ShouldAffectAnimalGasHarm(pawn, map))
                {
                    continue;
                }
                float used = BreathO2PerTick * IntervalTicks * Metabolism(pawn) * RoofFactor(map, cell);
                float have = grid.At(cell, StrataAirGrid.O2);
                used = Mathf.Min(used, have);
                grid.Add(cell, StrataAirGrid.O2, -used);
                grid.Add(cell, StrataAirGrid.CO2, used * RespiratoryQuotient);
            }
        }

        // Share of normal pressure: what vacuum from the level above leaves.
        internal static float PressureRatio(Map map, IntVec3 cell)
        {
            return 1f - StrataVacuum.For(cell.GetRoom(map));
        }

        // 1 at normal air, 0 at about 12.8% O₂, negative below.
        internal static float FireFactor(float o2Fraction, float pressureRatio = 1f)
        {
            float kpa = o2Fraction * 101.325f * pressureRatio;
            return Mathf.Min((kpa - 13f) / 8.3f, 3f);
        }

        private static void BurnFires(Map map, StrataAirGrid grid)
        {
            List<Thing> fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire);
            if (fires.Count == 0)
            {
                return;
            }
            scratch.Clear();
            scratch.AddRange(fires);
            float perRun = FireO2Per150Ticks * IntervalTicks / 150f;
            for (int i = 0; i < scratch.Count; i++)
            {
                if (scratch[i] is not Fire fire || !fire.Spawned)
                {
                    continue;
                }
                IntVec3 cell = fire.Position;
                float factor = FireFactor(grid.At(cell, StrataAirGrid.O2), PressureRatio(map, cell));
                if (factor < 0f)
                {
                    float damage = FireChokeDamage * Mathf.Clamp01(-factor * 1.5f) * IntervalTicks / 150f;
                    fire.TakeDamage(new DamageInfo(DamageDefOf.Extinguish, damage));
                    continue;
                }
                float used = perRun * fire.fireSize * factor * RoofFactor(map, cell);
                grid.Add(cell, StrataAirGrid.O2, -used);
                grid.Add(cell, StrataAirGrid.CO2, used);
            }
            scratch.Clear();
        }

        private static void BurnHeaters(Map map, StrataAirGrid grid)
        {
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            float perRun = FireO2Per150Ticks * IntervalTicks / 150f;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!IsLitFueledHeater(b, out float fireSize))
                {
                    continue;
                }
                IntVec3 cell = b.Position;
                float factor = FireFactor(grid.At(cell, StrataAirGrid.O2), PressureRatio(map, cell));
                if (factor <= 0f)
                {
                    continue;
                }
                float used = perRun * fireSize * factor * RoofFactor(map, cell);
                grid.AddSpread(cell, StrataAirGrid.O2, -used);
                grid.AddSpread(cell, StrataAirGrid.CO2, used);
            }
        }

        // Campfires, torches and fueled heaters: a heat pusher that burns fuel.
        internal static bool IsLitFueledHeater(Building b, out float fireSize)
        {
            fireSize = 0f;
            if (b == null || !b.Spawned)
            {
                return false;
            }
            CompRefuelable fuel = b.GetComp<CompRefuelable>();
            CompHeatPusher heat = b.GetComp<CompHeatPusher>();
            if (fuel == null || heat == null || heat is CompHeatPusherPowered || !fuel.HasFuel)
            {
                return false;
            }
            CompFlickable flick = b.GetComp<CompFlickable>();
            if (flick != null && !flick.SwitchIsOn)
            {
                return false;
            }
            fireSize = Mathf.Clamp(heat.Props.heatPerSecond / 64f, 0.05f, 2f);
            return true;
        }

        private static void Plants(Map map, StrataAirGrid grid)
        {
            List<Thing> plants = map.listerThings.ThingsInGroup(ThingRequestGroup.Plant);
            float dayPercent = GenLocalDate.DayPercent(map);
            bool daytime = dayPercent > 0.25f && dayPercent < 0.8f;
            for (int i = 0; i < plants.Count; i++)
            {
                if (plants[i] is not Plant plant || !plant.Spawned || plant.Growth <= 0.05f)
                {
                    continue;
                }
                IntVec3 cell = plant.Position;
                if (!cell.Roofed(map))
                {
                    // Open air: too small to matter, and the sky resets it anyway.
                    continue;
                }
                float made = 0f;
                if (daytime && map.glowGrid.GroundGlowAt(cell) >= 0.3f)
                {
                    float co2 = grid.At(cell, StrataAirGrid.CO2);
                    made = PlantMakePerTick * PlantIntervalTicks * plant.Growth * Mathf.Clamp01(co2 / PlantFullCo2);
                }
                float temp = Mathf.Clamp(cell.GetTemperature(map), -10f, 45f);
                float respired = PlantRespirePerTick * PlantIntervalTicks * plant.Growth * Mathf.Pow(2f, (temp - 20f) / 10f);
                float o2Change = made - respired;
                grid.Add(cell, StrataAirGrid.O2, o2Change);
                grid.Add(cell, StrataAirGrid.CO2, -o2Change);
            }
        }

        // Each link is handled from its lower map. Both ends must run the grid.
        private static readonly List<VanillaGasBridge.ShaftLink> links = new List<VanillaGasBridge.ShaftLink>();
        private const float LinkShare = 0.3f;

        private static void ShareThroughLinks(Map lowerMap, StrataAirGrid grid)
        {
            VanillaGasBridge.CollectOpenLinks(lowerMap, links);
            for (int i = 0; i < links.Count; i++)
            {
                VanillaGasBridge.ShaftLink link = links[i];
                StrataAirGrid upper = link.upperMap.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid;
                if (upper == null)
                {
                    continue;
                }
                foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                {
                    StrataAirGrid.Exchange(grid, link.lowerCell + offset, upper, link.upperCell + offset, LinkShare);
                }
            }
        }
    }
}

namespace Strata
{
    // A plant short of CO₂ grows slower, on maps where the per-cell grid runs.
    [HarmonyLib.HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRate), HarmonyLib.MethodType.Getter)]
    public static class Patch_Plant_GrowthRate_Co2
    {
        public static void Postfix(Plant __instance, ref float __result)
        {
            if (__result <= 0f || !__instance.Spawned)
            {
                return;
            }
            StrataAirGrid grid = __instance.Map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid;
            if (grid == null)
            {
                return;
            }
            float co2 = grid.At(__instance.Position, StrataAirGrid.CO2);
            if (co2 < StrataAirGridLife.PlantFullCo2)
            {
                __result *= Mathf.Clamp01(co2 / StrataAirGridLife.PlantFullCo2);
            }
        }
    }
}
