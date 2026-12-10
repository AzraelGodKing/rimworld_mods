using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Soft-compat for Atmosphere Overhaul (acutus.AtmosphereOverhaul.release).
    //
    // Overhaul simulates oxygen, pressure, fire and life support per cell on
    // every map it runs on, and has no setting to turn that off. On those maps
    // Overhaul owns the air and Strata steps back:
    //   - Strata's own air mix (O₂, CO₂, N₂, Ar) is off there, the same as
    //     turning Natural gases off for that map. Strata's pollutant gases,
    //     vacuum between levels and the game-gas bridge keep running.
    //   - Overhaul never moves air between maps, so Strata moves its oxygen
    //     through open stairs and shafts.
    //   - Overhaul seeds rock-roofed cells with stale air (down to 8% O₂) on a
    //     new map, which is every cell of a Strata level. Strata levels start
    //     at normal air instead.
    //   - Strata's oxygen pumps, oxygen candles and the game's life support
    //     unit add oxygen to Overhaul's air while they run.
    public static class StrataAtmosphereOverhaulSoftCompat
    {
        public const string PackageId = "acutus.AtmosphereOverhaul.release";

        internal const int IntervalTicks = 60;

        // Share of the oxygen difference across a shaft cell that evens out per run.
        private const float ShaftShare = 0.3f;

        // Oxygen feeders stop topping up at normal air.
        private const float TargetOxygenPercent = 21f;

        // Strata's emitter rates are a fraction of a reference room per cycle;
        // Overhaul counts oxygen in percent per cell.
        private const float PercentCellsPerFraction = 100f * AtmosphereMapComponent.MetabolismReferenceRoomCells;

        // How long a map's "Overhaul runs here" answer is held.
        private const int OwnsAirCacheTicks = 250;

        private delegate bool HasAtmosphereFn(Map map);
        private delegate bool TryGetOxygenPercentFn(Map map, IntVec3 cell, out byte percent);
        private delegate bool AddOxygenPercentDeltaFn(Map map, IntVec3 cell, float deltaPercent);

        private static bool bound;
        private static bool active;
        private static HasAtmosphereFn hasAtmosphere;
        private static TryGetOxygenPercentFn tryGetOxygenPercent;
        private static AddOxygenPercentDeltaFn addOxygenPercentDelta;

        private static readonly Dictionary<int, int> ownsAirCheckedTick = new Dictionary<int, int>();
        private static readonly Dictionary<int, bool> ownsAirByMap = new Dictionary<int, bool>();
        private static readonly List<VanillaGasBridge.ShaftLink> links = new List<VanillaGasBridge.ShaftLink>();
        private static readonly List<IntVec3> feedCells = new List<IntVec3>(9);

        public static bool Active => active;

        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null || bound)
            {
                return;
            }
            bound = true;
            if (!ModsConfig.IsActive(PackageId)
                && ModLister.GetActiveModWithIdentifier(PackageId, ignorePostfix: true) == null)
            {
                return;
            }

            Type api = AccessTools.TypeByName("AtmosphereOverhaul.RimWorld.AtmosphereInterface");
            Type component = AccessTools.TypeByName("AtmosphereOverhaul.RimWorld.AtmosphereMapComponent");
            if (api == null || component == null)
            {
                Log.Warning("[Strata] Atmosphere Overhaul is loaded but its AtmosphereInterface was not found; Strata keeps its own air.");
                return;
            }
            try
            {
                hasAtmosphere = Bind<HasAtmosphereFn>(api, "HasAtmosphere",
                    new[] { typeof(Map) });
                tryGetOxygenPercent = Bind<TryGetOxygenPercentFn>(api, "TryGetOxygenPercent",
                    new[] { typeof(Map), typeof(IntVec3), typeof(byte).MakeByRefType() });
                addOxygenPercentDelta = Bind<AddOxygenPercentDeltaFn>(api, "AddOxygenPercentDelta",
                    new[] { typeof(Map), typeof(IntVec3), typeof(float) });
            }
            catch (Exception e)
            {
                Log.Warning("[Strata] Atmosphere Overhaul soft-compat: binding its API failed (" + e.Message + "); Strata keeps its own air.");
                return;
            }

            MethodInfo seedStaleAir = AccessTools.Method(component, "SeedStaleAir");
            if (seedStaleAir != null)
            {
                harmony.Patch(seedStaleAir, prefix: new HarmonyMethod(typeof(StrataAtmosphereOverhaulSoftCompat), nameof(SkipStaleAirOnStrataLevels)));
            }
            else
            {
                Log.Warning("[Strata] Atmosphere Overhaul soft-compat: SeedStaleAir not found; new Strata levels may start low on oxygen.");
            }

            active = true;
            Log.Message("[Strata] Atmosphere Overhaul detected: it runs the air on its maps; Strata moves its oxygen between levels.");
        }

        private static T Bind<T>(Type type, string name, Type[] args) where T : Delegate
        {
            MethodInfo method = AccessTools.Method(type, name, args);
            if (method == null)
            {
                throw new MissingMethodException(type.FullName, name);
            }
            return (T)Delegate.CreateDelegate(typeof(T), method);
        }

        // True when Overhaul simulates this map's air, so Strata's own air mix stands down.
        public static bool OwnsAir(Map map)
        {
            if (!active || map == null)
            {
                return false;
            }
            int tick = Find.TickManager?.TicksGame ?? 0;
            if (ownsAirCheckedTick.TryGetValue(map.uniqueID, out int checkedAt)
                && tick - checkedAt < OwnsAirCacheTicks && tick >= checkedAt)
            {
                return ownsAirByMap[map.uniqueID];
            }
            bool owns;
            try
            {
                owns = hasAtmosphere(map);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Strata] Atmosphere Overhaul HasAtmosphere failed: " + e.Message, 0x51A7A0);
                owns = false;
            }
            ownsAirCheckedTick[map.uniqueID] = tick;
            ownsAirByMap[map.uniqueID] = owns;
            return owns;
        }

        // Overhaul's oxygen on one cell, in percent. False when it has none there.
        internal static bool TryGetOxygen(Map map, IntVec3 cell, out float percent)
        {
            percent = 0f;
            if (!active || !cell.InBounds(map) || !tryGetOxygenPercent(map, cell, out byte value))
            {
                return false;
            }
            percent = value;
            return true;
        }

        // Adds (or takes) oxygen on one cell, in percent of the cell.
        internal static void AddOxygen(Map map, IntVec3 cell, float deltaPercent)
        {
            if (active && deltaPercent != 0f && cell.InBounds(map))
            {
                addOxygenPercentDelta(map, cell, deltaPercent);
            }
        }

        // Moves share of the oxygen difference from one cell to another.
        internal static void PullOxygen(Map map, IntVec3 from, IntVec3 to, float share)
        {
            if (!TryGetOxygen(map, from, out float source) || !TryGetOxygen(map, to, out float target))
            {
                return;
            }
            float delta = (source - target) * share;
            if (Mathf.Abs(delta) >= 1f)
            {
                AddOxygen(map, to, delta);
            }
        }

        internal static void Notify_MapRemoved(Map map)
        {
            if (map == null)
            {
                return;
            }
            ownsAirCheckedTick.Remove(map.uniqueID);
            ownsAirByMap.Remove(map.uniqueID);
        }

        internal static void ResetSession()
        {
            ownsAirCheckedTick.Clear();
            ownsAirByMap.Clear();
        }

        // Prefix on AtmosphereMapComponent.SeedStaleAir: Strata levels are dug
        // or built by the colony, not old caves, so they start with normal air.
        private static bool SkipStaleAirOnStrataLevels(MapComponent __instance, ref int caveCells, ref int sealedCells)
        {
            Map map = __instance?.map;
            if (!StrataMapUtility.IsUnderground(map) && !StrataMapUtility.IsUpperLevel(map))
            {
                return true;
            }
            caveCells = 0;
            sealedCells = 0;
            return false;
        }

        internal static void Tick(AtmosphereMapComponent atmosphere)
        {
            Map map = atmosphere.map;
            if (!active || (Find.TickManager.TicksGame + map.uniqueID) % IntervalTicks != 0 || !OwnsAir(map))
            {
                return;
            }
            ShareOxygenThroughShafts(map);
            FeedOxygen(atmosphere);
            CompStrataAirMover.RunAll(atmosphere, null);
        }

        // Each link is handled from its lower map; air flows only where both
        // ends are Overhaul maps.
        private static void ShareOxygenThroughShafts(Map lowerMap)
        {
            VanillaGasBridge.CollectOpenLinks(lowerMap, links);
            for (int i = 0; i < links.Count; i++)
            {
                VanillaGasBridge.ShaftLink link = links[i];
                if (!OwnsAir(link.upperMap))
                {
                    continue;
                }
                foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                {
                    IntVec3 lowerCell = link.lowerCell + offset;
                    IntVec3 upperCell = link.upperCell + offset;
                    if (!lowerCell.InBounds(lowerMap) || !upperCell.InBounds(link.upperMap)
                        || lowerCell.Impassable(lowerMap) || upperCell.Impassable(link.upperMap))
                    {
                        continue;
                    }
                    if (!tryGetOxygenPercent(lowerMap, lowerCell, out byte lower)
                        || !tryGetOxygenPercent(link.upperMap, upperCell, out byte upper))
                    {
                        continue;
                    }
                    float delta = (upper - lower) * ShaftShare * 0.5f;
                    if (Mathf.Abs(delta) < 0.05f)
                    {
                        continue;
                    }
                    addOxygenPercentDelta(lowerMap, lowerCell, delta);
                    addOxygenPercentDelta(link.upperMap, upperCell, -delta);
                }
            }
        }

        private static void FeedOxygen(AtmosphereMapComponent atmosphere)
        {
            Map map = atmosphere.map;
            StrataGasDef oxygen = StrataGasDefOf.Strata_Oxygen;
            foreach (CompExhaust emitter in atmosphere.Emitters)
            {
                if (emitter.parent.Spawned && emitter.Props.LifeSupport && emitter.GasDef == oxygen && emitter.Active)
                {
                    Feed(map, emitter.parent, emitter.Props.emissionPerCycle);
                }
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i] is not Building_LifeSupportUnit unit || !unit.Spawned || map.Biome.inVacuum)
                {
                    // On vacuum maps Overhaul runs the life support unit itself.
                    continue;
                }
                CompPowerTrader power = unit.GetComp<CompPowerTrader>();
                if (power == null || power.PowerOn)
                {
                    Feed(map, unit, StrataAirHooks.LifeSupportOxygenPerCycle);
                }
            }
        }

        // Spreads the feeder's oxygen over its own cell and the open cells
        // around it, topping each up to normal air at most.
        private static void Feed(Map map, Thing feeder, float fractionPerCycle)
        {
            Room room = feeder.GetRoom();
            if (room == null || room.UsesOutdoorTemperature)
            {
                return;
            }
            feedCells.Clear();
            foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
            {
                IntVec3 cell = feeder.Position + offset;
                if (cell.InBounds(map) && !cell.Impassable(map))
                {
                    feedCells.Add(cell);
                }
            }
            if (feedCells.Count == 0)
            {
                return;
            }
            float perCell = fractionPerCycle * PercentCellsPerFraction / feedCells.Count;
            for (int i = 0; i < feedCells.Count; i++)
            {
                if (!tryGetOxygenPercent(map, feedCells[i], out byte current))
                {
                    continue;
                }
                float headroom = TargetOxygenPercent - current;
                if (headroom > 0f)
                {
                    addOxygenPercentDelta(map, feedCells[i], Mathf.Min(perCell, headroom));
                }
            }
        }
    }
}
