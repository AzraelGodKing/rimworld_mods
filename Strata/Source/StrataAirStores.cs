using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    public enum StrataAirStoreMode
    {
        // Lets air (or oxygen) out when the room runs thin.
        Auto,
        // Keeps everything in.
        Hold,
        // Empties into the room.
        Release
    }

    public class CompProperties_StrataAirStore : CompProperties
    {
        // Cubic metres at normal pressure.
        public float capacity = 100f;
        // True: pure oxygen. False: ordinary air.
        public bool oxygen;
        // Cubic metres let out per 250 ticks.
        public float releasePerRun = 5f;

        public CompProperties_StrataAirStore()
        {
            compClass = typeof(CompStrataAirStore);
        }
    }

    // Air and oxygen tanks. They join a power net to be filled by a compressor
    // or an oxygen separator on it, and let their contents out by themselves.
    public class CompStrataAirStore : ThingComp
    {
        internal const int IntervalTicks = 250;
        internal const float CellCubicMetres = 5f;
        private const float AutoPressure = 0.95f;
        private const float AutoOxygen = 0.19f;
        private const float AutoOverhaulOxygenPercent = 19f;

        private float stored;
        private StrataAirStoreMode mode = StrataAirStoreMode.Auto;

        public CompProperties_StrataAirStore Props => (CompProperties_StrataAirStore)props;

        public float Stored => stored;
        public float Space => Mathf.Max(0f, Props.capacity - stored);

        public void Fill(float cubicMetres)
        {
            stored = Mathf.Clamp(stored + cubicMetres, 0f, Props.capacity);
        }

        public float Take(float cubicMetres)
        {
            float taken = Mathf.Min(stored, Mathf.Max(0f, cubicMetres));
            stored -= taken;
            return taken;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref stored, "strataAirStored", 0f);
            Scribe_Values.Look(ref mode, "strataAirStoreMode", StrataAirStoreMode.Auto);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned || !parent.IsHashIntervalTick(IntervalTicks) || stored <= 0f || mode == StrataAirStoreMode.Hold)
            {
                return;
            }
            Map map = parent.Map;
            AtmosphereMapComponent atmosphere = map.GetComponent<AtmosphereMapComponent>();
            Room room = parent.GetRoom();
            if (atmosphere == null || room == null || room.UsesOutdoorTemperature)
            {
                return;
            }
            IntVec3 cell = parent.Position;
            StrataAirGrid grid = atmosphere.ActiveAirGrid;
            if (grid != null)
            {
                ReleaseOnGrid(map, grid, cell);
            }
            else if (StrataAtmosphereOverhaulSoftCompat.OwnsAir(map))
            {
                ReleaseOnOverhaul(map, cell);
            }
            else if (Props.oxygen && AtmosphereMapComponent.NaturalAirActive(map))
            {
                ReleaseOnRooms(atmosphere, room, cell);
            }
        }

        private void ReleaseOnGrid(Map map, StrataAirGrid grid, IntVec3 cell)
        {
            float pressure = grid.Pressure.At(cell);
            if (mode == StrataAirStoreMode.Auto)
            {
                bool thin = Props.oxygen ? grid.At(cell, StrataAirGrid.O2) * pressure < AutoOxygen : pressure < AutoPressure;
                if (!thin)
                {
                    return;
                }
            }
            float cellsOut = Take(Props.releasePerRun) / CellCubicMetres;
            if (cellsOut <= 0f)
            {
                return;
            }
            grid.Pressure.AddAir(cell, cellsOut);
            if (Props.oxygen)
            {
                grid.AddSpread(cell, StrataAirGrid.O2, cellsOut);
                return;
            }
            AtmosphericMix.TargetMix fresh = AtmosphericMix.TargetForMap(map);
            float weight = Mathf.Min(1f, cellsOut);
            grid.AddSpread(cell, StrataAirGrid.O2, (fresh.oxygen - grid.At(cell, StrataAirGrid.O2)) * weight);
            grid.AddSpread(cell, StrataAirGrid.CO2, (fresh.carbonDioxide - grid.At(cell, StrataAirGrid.CO2)) * weight);
        }

        private void ReleaseOnOverhaul(Map map, IntVec3 cell)
        {
            // Overhaul keeps its own air volume; only oxygen is handed over.
            if (!Props.oxygen || !StrataAtmosphereOverhaulSoftCompat.TryGetOxygen(map, cell, out float percent))
            {
                return;
            }
            if (mode == StrataAirStoreMode.Auto && percent >= AutoOverhaulOxygenPercent)
            {
                return;
            }
            float cellsOut = Take(Props.releasePerRun) / CellCubicMetres;
            StrataAtmosphereOverhaulSoftCompat.AddOxygen(map, cell, cellsOut * 100f);
        }

        private void ReleaseOnRooms(AtmosphereMapComponent atmosphere, Room room, IntVec3 cell)
        {
            if (mode == StrataAirStoreMode.Auto && atmosphere.DensityInRoom(room, StrataGasDefOf.Strata_Oxygen) >= AutoOxygen)
            {
                return;
            }
            float cellsOut = Take(Props.releasePerRun) / CellCubicMetres;
            atmosphere.AddGasToRoomPublic(room, StrataGasDefOf.Strata_Oxygen,
                cellsOut / AtmosphereMapComponent.MetabolismReferenceRoomCells, cell);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            if (parent.Faction != Faction.OfPlayer)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = ("Strata_AirStoreMode_" + mode).Translate(),
                defaultDesc = "Strata_AirStoreModeDesc".Translate(),
                icon = TexCommand.ForbidOff,
                action = () => mode = mode == StrataAirStoreMode.Release ? StrataAirStoreMode.Auto : mode + 1
            };
        }

        public override string CompInspectStringExtra()
        {
            return "Strata_AirStoreContents".Translate(stored.ToString("0.0"), Props.capacity.ToString("0"),
                ("Strata_AirStoreMode_" + mode).Translate());
        }
    }

    public class CompProperties_StrataAirMaker : CompProperties
    {
        // True: oxygen separator. False: air compressor.
        public bool oxygen;
        // Cubic metres stored per game hour while powered.
        public float perHour = 2f;

        public CompProperties_StrataAirMaker()
        {
            compClass = typeof(CompStrataAirMaker);
        }
    }

    // The air compressor and the oxygen separator. Each draws from the room
    // it stands in and fills tanks of its kind on the same power net.
    public class CompStrataAirMaker : ThingComp
    {
        private const float GameHourTicks = 2500f;
        private const float MinPressure = 0.3f;
        private const float MinOxygen = 0.15f;

        private static readonly List<CompStrataAirStore> stores = new List<CompStrataAirStore>();

        private bool idleNoTank;

        public CompProperties_StrataAirMaker Props => (CompProperties_StrataAirMaker)props;

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned || !parent.IsHashIntervalTick(CompStrataAirStore.IntervalTicks))
            {
                return;
            }
            CompPowerTrader power = parent.GetComp<CompPowerTrader>();
            if (power == null || !power.PowerOn)
            {
                return;
            }
            CollectStores(power.PowerNet);
            idleNoTank = stores.Count == 0;
            if (idleNoTank)
            {
                return;
            }
            float amount = Props.perHour * CompStrataAirStore.IntervalTicks / GameHourTicks;
            if (!DrawFromRoom(amount))
            {
                return;
            }
            for (int i = 0; i < stores.Count && amount > 0f; i++)
            {
                float put = Mathf.Min(amount, stores[i].Space);
                stores[i].Fill(put);
                amount -= put;
            }
        }

        private void CollectStores(PowerNet net)
        {
            stores.Clear();
            if (net == null)
            {
                return;
            }
            List<CompPowerTrader> comps = net.powerComps;
            for (int i = 0; i < comps.Count; i++)
            {
                CompStrataAirStore store = comps[i].parent.GetComp<CompStrataAirStore>();
                if (store != null && store.Props.oxygen == Props.oxygen && store.Space > 0f)
                {
                    stores.Add(store);
                }
            }
        }

        // Takes what is stored out of the room's air. False when the room
        // has too little to give.
        private bool DrawFromRoom(float cubicMetres)
        {
            Map map = parent.Map;
            IntVec3 cell = parent.Position;
            float cells = cubicMetres / CompStrataAirStore.CellCubicMetres;
            StrataAirGrid grid = map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid;
            if (grid != null)
            {
                if (grid.Pressure.At(cell) < MinPressure)
                {
                    return false;
                }
                if (Props.oxygen)
                {
                    if (grid.At(cell, StrataAirGrid.O2) < MinOxygen)
                    {
                        return false;
                    }
                    grid.AddSpread(cell, StrataAirGrid.O2, -cells);
                }
                grid.Pressure.AddAir(cell, -cells);
                return true;
            }
            if (Props.oxygen && StrataAtmosphereOverhaulSoftCompat.TryGetOxygen(map, cell, out float percent))
            {
                if (percent < MinOxygen * 100f)
                {
                    return false;
                }
                StrataAtmosphereOverhaulSoftCompat.AddOxygen(map, cell, -cells * 100f);
            }
            return true;
        }

        public override string CompInspectStringExtra()
        {
            return idleNoTank ? (Props.oxygen ? "Strata_AirMakerNoOxygenTank" : "Strata_AirMakerNoAirTank").Translate().ToString() : null;
        }
    }
}
