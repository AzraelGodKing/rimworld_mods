using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // The game's own gases (tox gas, rot stink, blind smoke) live in each
    // map's per-cell GasGrid and never leave their map. This moves them
    // between linked levels through unsealed shafts and lets Strata's fans
    // and filters work on them:
    //   - Blind smoke and rot stink rise to the level above, tox gas sinks
    //     to the level below, a share of the gas around the shaft each second.
    //   - An exhaust fan pulls the gas near its intake out through its
    //     exhaust side (gone if that side is open air or a duct to it).
    //   - A filter whose def lists vanillaGases scrubs those near it.
    // Deadlife dust stays put: it raises the dead for whoever released it,
    // which only the game's own spawn call can record.
    // Runs from AtmosphereMapComponent on its own cheap timer, whether or not
    // Strata's gas simulation is on. Sealed stairs and gas airlocks block the
    // game's gas through Patch_GasCanMoveTo.
    internal static class VanillaGasBridge
    {
        internal const int IntervalTicks = 60;

        // Share of each shaft cell's gas that moves to the other level per run.
        internal const float ShaftShare = 0.3f;

        // Cells a shaft draws from: the portal and the ring around it.
        private const float ShaftRadius = 1.5f;

        // Cells a fan or filter works on around itself.
        private const float DeviceRadius = 4.9f;

        // A filter's share per run is its scrubPerCycle times this: Strata's
        // rates are fractions of a whole room, vanilla gas sits in a few cells.
        private const float FilterShareFactor = 25f;

        private static readonly GasType[] Rising = { GasType.BlindSmoke, GasType.RotStink };
        private static readonly GasType[] Sinking = { GasType.ToxGas };

        private static readonly List<IntVec3> cellScratch = new List<IntVec3>();

        internal static bool Enabled => StrataMod.Settings == null || StrataMod.Settings.vanillaGasBridge;

        internal static void Tick(AtmosphereMapComponent atmosphere)
        {
            Map map = atmosphere.map;
            if (!Enabled || (Find.TickManager.TicksGame + map.uniqueID) % IntervalTicks != 0)
            {
                return;
            }
            ProcessShafts(map);
            ProcessFans(atmosphere);
            ProcessFilters(atmosphere);
        }

        // An open shaft between two levels, seen from its lower map.
        internal readonly struct ShaftLink
        {
            internal readonly IntVec3 lowerCell;
            internal readonly Map upperMap;
            internal readonly IntVec3 upperCell;

            internal ShaftLink(IntVec3 lowerCell, Map upperMap, IntVec3 upperCell)
            {
                this.lowerCell = lowerCell;
                this.upperMap = upperMap;
                this.upperCell = upperCell;
            }
        }

        private static readonly List<ShaftLink> linkScratch = new List<ShaftLink>();

        private static void ProcessShafts(Map map)
        {
            CollectOpenLinks(map, linkScratch);
            for (int i = 0; i < linkScratch.Count; i++)
            {
                ShaftLink link = linkScratch[i];
                Exchange(map, link.lowerCell, link.upperMap, link.upperCell);
            }
        }

        // Unsealed links whose lower end is this map, so each is handled once.
        internal static void CollectOpenLinks(Map map, List<ShaftLink> into)
        {
            into.Clear();
            List<Thing> portals = map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                Thing thing = portals[i];
                if (!thing.Spawned)
                {
                    continue;
                }
                if (thing is Building_StairsBuildUp tower)
                {
                    // Tower: this map is the lower end, the pocket is above.
                    if (!tower.PocketMapExists || StrataPortalUtility.IsSealedPortal(tower))
                    {
                        continue;
                    }
                    Map upperMap = tower.PocketMap;
                    if (upperMap == null || !StrataMapUtility.IsUpperLevel(upperMap))
                    {
                        continue;
                    }
                    MapPortal landing = SmokeRiseUtility.FindLinkedLanding(tower, upperMap);
                    if (landing != null && landing.Spawned)
                    {
                        into.Add(new ShaftLink(tower.Position, upperMap, landing.Position));
                    }
                    continue;
                }
                if (thing is PocketMapExit exit && thing is not Building_StairsDown && thing is not Building_BuildUpLanding)
                {
                    // Dig landing: this map is the lower end, the entrance is above.
                    MapPortal entrance = exit.entrance;
                    if (entrance == null || !entrance.Spawned || entrance.Map == null
                        || StrataPortalUtility.IsSealedPortal(entrance))
                    {
                        continue;
                    }
                    into.Add(new ShaftLink(exit.Position, entrance.Map, entrance.Position));
                }
            }
        }

        private static void Exchange(Map lowerMap, IntVec3 lowerCell, Map upperMap, IntVec3 upperCell)
        {
            Move(lowerMap, lowerCell, upperMap, upperCell, Rising);
            Move(upperMap, upperCell, lowerMap, lowerCell, Sinking);
        }

        private static void Move(Map from, IntVec3 fromCell, Map to, IntVec3 toCell, GasType[] gases)
        {
            if (!from.gasGrid.CalculateGasEffects || !toCell.InBounds(to))
            {
                return;
            }
            CollectGasCells(from, fromCell, ShaftRadius);
            for (int g = 0; g < gases.Length; g++)
            {
                int taken = Take(from, cellScratch, gases[g], ShaftShare);
                if (taken > 0)
                {
                    to.gasGrid.AddGas(toCell, gases[g], taken, canOverflow: true);
                }
            }
        }

        private static void ProcessFans(AtmosphereMapComponent atmosphere)
        {
            Map map = atmosphere.map;
            if (atmosphere.Vents.Count == 0 || !map.gasGrid.CalculateGasEffects)
            {
                return;
            }
            foreach (CompExhaustVent vent in atmosphere.Vents)
            {
                if (!vent.parent.Spawned || !vent.Active)
                {
                    continue;
                }
                float share = Mathf.Clamp01(vent.Props.ventPower);
                IntVec3 intakeCell = vent.parent.Position - vent.parent.Rotation.FacingCell;
                IntVec3 exhaustCell = SmokeVentUtility.ExhaustCell(vent.parent);
                if (share <= 0f || !intakeCell.InBounds(map) || !exhaustCell.InBounds(map))
                {
                    continue;
                }
                // Where the gas goes: away (open air, or a duct that reaches
                // it) or into the room on the exhaust side.
                bool discard;
                if (SmokeVentUtility.ExhaustOpensIntoDuct(vent.parent, out HashSet<IntVec3> network))
                {
                    if (!SmokeVentUtility.DuctNetworkReachesOutdoor(map, network))
                    {
                        continue;
                    }
                    discard = true;
                }
                else
                {
                    discard = SmokeVentUtility.CellIsOutdoor(map, exhaustCell);
                    if (!discard && !map.gasGrid.GasCanMoveTo(exhaustCell))
                    {
                        continue;
                    }
                }
                CollectGasCells(map, intakeCell, DeviceRadius);
                for (int g = 0; g < Rising.Length + Sinking.Length; g++)
                {
                    GasType gas = g < Rising.Length ? Rising[g] : Sinking[g - Rising.Length];
                    int taken = Take(map, cellScratch, gas, share);
                    if (taken > 0 && !discard)
                    {
                        map.gasGrid.AddGas(exhaustCell, gas, taken, canOverflow: true);
                    }
                }
            }
        }

        private static void ProcessFilters(AtmosphereMapComponent atmosphere)
        {
            Map map = atmosphere.map;
            if (atmosphere.Scrubbers.Count == 0 || !map.gasGrid.CalculateGasEffects)
            {
                return;
            }
            foreach (CompGasScrubber scrubber in atmosphere.Scrubbers)
            {
                List<GasType> gases = scrubber.Props.vanillaGases;
                if (gases == null || gases.Count == 0 || !scrubber.parent.Spawned || !scrubber.Active)
                {
                    continue;
                }
                float share = Mathf.Clamp01(scrubber.Props.scrubPerCycle * FilterShareFactor);
                CollectGasCells(map, scrubber.parent.Position, DeviceRadius);
                for (int g = 0; g < gases.Count; g++)
                {
                    Take(map, cellScratch, gases[g], share);
                }
            }
        }

        // Cells around the centre that share its room (or the centre's
        // neighbours, when the centre is a wall-mounted device or a doorway).
        private static void CollectGasCells(Map map, IntVec3 center, float radius)
        {
            cellScratch.Clear();
            Room room = center.GetRoom(map);
            int count = GenRadial.NumCellsInRadius(radius);
            for (int i = 0; i < count; i++)
            {
                IntVec3 c = center + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || !map.gasGrid.AnyGasAt(c))
                {
                    continue;
                }
                if (room != null && !room.IsDoorway && c.GetRoom(map) != room)
                {
                    continue;
                }
                cellScratch.Add(c);
            }
        }

        // Removes share of one gas from the cells and returns how much.
        private static int Take(Map map, List<IntVec3> cells, GasType gas, float share)
        {
            GasGrid grid = map.gasGrid;
            int total = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                IntVec3 c = cells[i];
                byte density = grid.DensityAt(c, gas);
                if (density == 0)
                {
                    continue;
                }
                int take = Mathf.CeilToInt(density * share);
                if (take <= 0)
                {
                    continue;
                }
                SetDensity(grid, c, gas, (byte)(density - take));
                map.mapDrawer.MapMeshDirty(c, MapMeshFlagDefOf.Gas);
                total += take;
            }
            return total;
        }

        private static void SetDensity(GasGrid grid, IntVec3 cell, GasType gas, byte value)
        {
            byte smoke = grid.DensityAt(cell, GasType.BlindSmoke);
            byte tox = grid.DensityAt(cell, GasType.ToxGas);
            byte rot = grid.DensityAt(cell, GasType.RotStink);
            byte dust = grid.DensityAt(cell, GasType.DeadlifeDust);
            switch (gas)
            {
                case GasType.BlindSmoke:
                    smoke = value;
                    break;
                case GasType.ToxGas:
                    tox = value;
                    break;
                case GasType.RotStink:
                    rot = value;
                    break;
                case GasType.DeadlifeDust:
                    dust = value;
                    break;
            }
            grid.SetDirect(cell, smoke, tox, rot, dust);
        }
    }
}
