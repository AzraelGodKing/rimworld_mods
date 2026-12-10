using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    public class AtmosphereMapComponent : MapComponent, ICellBoolGiver
    {
        private const int CycleTicks = 60;
        private const float OpenRoofVent = 0.35f;  // per open-roof cell (capped) — pollutants flush fast to sky
        private const float OutdoorDisperse = 0.95f; // fraction cleared per cycle in open air
        private const float ExteriorDoorDrain = 0.99f; // direct outdoor opening - near-clear each cycle
        private const float InteriorOutdoorDrain = 0.95f; // rooms linked by open doors/vents to an exterior opening
        private const float InteriorDoorFlow = 0.25f; // fraction of the density gap that crosses an open interior door
        private const float VentExteriorDrain = 0.55f; // extra flush per outdoor-facing wall vent (stacks with cluster drain)
        private const float VentInteriorFlow = 0.15f; // room-to-room equalization through a vanilla wall vent
        // Burners and inflows can never push a properly ventilated room past
        // this light haze, safely under harm thresholds - ventilation is a
        // guarantee, not a race between the emission rate and the vent rate.
        // Pre-existing thick gas still drains through the outlets visibly
        // instead of vanishing to the cap.
        private const float VentilatedCap = 0.025f;
        private const float CullThreshold = 0.01f;
        // Per-gas ceiling; composable fractions normally sum to 1.0. Deep gas
        // alone may exceed 1.0 in pressurized pockets (up to 3.0).
        private const float MaxNormalDensity = 1f;
        private const float MaxDeepGasDensity = 3f;

        // Roughly atmospheric O₂ fraction — see AtmosphericMix for full baseline.
        public const float AmbientOxygen = AtmosphericMix.AmbientOxygen;

        // Per pawn per atmosphere cycle (~1 second at 1× speed).
        internal const float OxygenPerBreath = 0.0025f;
        internal const float CarbonDioxidePerBreath = 0.0022f;
        internal const float PlantCo2PerCycle = 0.00018f;
        internal const float PlantO2PerCycle = 0.00014f;
        internal const float MinPlantGrowth = 0.12f;
        internal const float MethanePerAnimalCycle = 0.00075f;
        internal const float CowMethaneMultiplier = 3.5f;
        // Per-body rates above are tuned for a room about this size. Larger
        // rooms dilute each breath so a cavern-sized room full of wildlife
        // does not drain the whole layer like a sealed closet.
        internal const float MetabolismReferenceRoomCells = 64f;

        public readonly HashSet<CompExhaust> Emitters = new HashSet<CompExhaust>();
        public readonly HashSet<CompExhaustVent> Vents = new HashSet<CompExhaustVent>();
        public readonly HashSet<CompStrataAirMover> AirMovers = new HashSet<CompStrataAirMover>();
        public readonly HashSet<CompSmokeUpdraft> Updrafts = new HashSet<CompSmokeUpdraft>();
        public readonly HashSet<CompGasExchanger> GasExchangers = new HashSet<CompGasExchanger>();
        public readonly HashSet<CompGasScrubber> Scrubbers = new HashSet<CompGasScrubber>();
        public readonly HashSet<CompGasAirlock> GasSeals = new HashSet<CompGasAirlock>();

        // Rooms holding flammable gas AND an open flame - refreshed each cycle
        // for the alert (imminent-ignition warning).
        public readonly List<IntVec3> FlammableRiskCells = new List<IntVec3>();

        private class Cloud
        {
            // Density per gas, indexed by StrataGasDef.index.
            public float[] density;

            // A cell INSIDE the room; how the cloud resolves its room each
            // cycle and where the overlay paints from.
            public IntVec3 sample;

            // Room size at last normalize - lets a breach dilute mass-
            // conservingly when a pocket chamber merges into a larger room.
            public int cells;

            public float Total()
            {
                float t = 0f;
                for (int i = 0; i < density.Length; i++)
                {
                    t += density[i];
                }
                return t;
            }
        }

        private readonly Dictionary<int, Cloud> clouds = new Dictionary<int, Cloud>();

        // AZR-473: one hash lookup for get-or-add on .NET 10 instead of a
        // TryGetValue miss followed by an insert.
        private Cloud CloudFor(Room room, IntVec3 sample)
        {
#if NET5_0_OR_GREATER
            ref Cloud slot = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(
                clouds, room.ID, out _);
            return slot ??= NewCloud(room, sample);
#else
            if (!clouds.TryGetValue(room.ID, out Cloud c))
            {
                c = NewCloud(room, sample);
                clouds[room.ID] = c;
            }
            return c;
#endif
        }

        private static Cloud NewCloud(Room room, IntVec3 sample)
        {
            return new Cloud
            {
                density = new float[DefDatabase<StrataGasDef>.DefCount],
                cells = Mathf.Max(room.CellCount, 1),
                sample = sample,
            };
        }
        private readonly List<int> cloudKeyScratch = new List<int>();

        // Gas injected before rooms exist (map generation seeds pressurized
        // pockets; incidents can queue too) - drained on the next cycle.
        private struct PendingSeed
        {
            public IntVec3 cell;
            public StrataGasDef gas;
            public float density;
        }

        private static readonly Dictionary<int, List<PendingSeed>> pendingSeedsByMap =
            new Dictionary<int, List<PendingSeed>>();

        // Loaded clouds waiting for rooms to be rebuilt after a load.
        private List<CloudSaveData> loadedClouds;

        // One-time O₂ seed for a freshly finalized underground map.
        private bool breathableAirSeeded;
        private int breathableSeedRetryTick = -1;
        private int breathableSeedRoomCursor;
        private const int BreathableSeedRoomsPerTick = 16;
        private bool wasBreathingActive;

        // Skip heavy O₂ grid work briefly after a level is created.
        private int atmosphereWarmupTick = -1;
        private const int AtmosphereWarmupTicks = 120;

        // PostSpawnSetup can run before Patch_MapComponents adds us; rescan once.
        private bool buildingCompsRegistered;

        // Per-cell density mirror for the drawn overlay (lazy-allocated),
        // one plane per gas.
        private float[][] cellDensity;
        // Color32: 4 bytes a cell instead of 16 for Color.
        private Color32[] overlayColorCache;
        private CellBoolDrawer drawer;
#if RIMWORLD_1_7
        // 1.7: smooth, drifting gas overlay drawn by the Strata_GasOverlay shader.
        private StrataMapTexture gasTexture;
        private bool gasTextureDirty = true;
#endif
        private int atmosphereCyclePhase = -1;
        // Latched when a cycle starts. Lite/full and the phase count depend on
        // the viewed map; re-reading them mid-cycle after a floor switch could
        // skip FinishAtmosphereCycle or run emitters twice in one cycle.
        private bool cycleLite;
        private int cyclePhaseCount;

        // Bumped when an atmosphere cycle finishes so gas labels rebuild once,
        // not on every OnGUI pass.
        public int ReadoutGeneration { get; private set; }
        private int animalMethaneCursor;
        private int plantBatchCursor;
        private int pawnAffectCooldown;
        private bool cellDensityDirty = true;
        // Gas moved since the overlay planes were last filled.
        private bool overlayStale = true;
        private int outdoorVentCacheCycle = -1;
        private readonly HashSet<int> outdoorVentRoomIds = new HashSet<int>();
        private readonly HashSet<int> outdoorVentDirectRoomIds = new HashSet<int>();
        private int ventilatedRoomCycle = -1;
        private readonly Dictionary<int, bool> ventilatedByRoom = new Dictionary<int, bool>();

        private static List<StrataGasDef> gasesCached;

        public static List<StrataGasDef> Gases =>
            gasesCached ??= DefDatabase<StrataGasDef>.AllDefsListForReading;

        internal readonly RoomBorderOpenings BorderOpenings;
        internal readonly StrataVacuum Vacuum;

        public AtmosphereMapComponent(Map map) : base(map)
        {
            BorderOpenings = new RoomBorderOpenings(map);
            Vacuum = new StrataVacuum(map);
            AirGrid = new StrataAirGrid(map);
        }

        // Strata 5 per-cell O₂ and CO₂.
        public readonly StrataAirGrid AirGrid;

        // The grid when it runs this map's O₂ and CO₂, else null (per-room air).
        public StrataAirGrid ActiveAirGrid => AirGrid.Seeded && StrataAirGrid.ActiveOn(map) ? AirGrid : null;

        private static int GridGasIndex(StrataGasDef gas)
        {
            if (gas == StrataGasDefOf.Strata_Oxygen)
            {
                return StrataAirGrid.O2;
            }
            return gas == StrataGasDefOf.Strata_CarbonDioxide ? StrataAirGrid.CO2 : -1;
        }

        // The O₂ or CO₂ a pawn breathes on its own cell, with foul gases and
        // vacuum taking their share; other gases come from the room.
        public float BreathDensityFor(Pawn pawn, Room room, StrataGasDef gas)
        {
            float d = AmbientBreathDensityFor(pawn, room, gas);
            return gas == StrataGasDefOf.Strata_Oxygen ? StrataAirGear.Breath(pawn, d) : d;
        }

        // The air at the pawn before its mask or bottled oxygen is counted.
        private float AmbientBreathDensityFor(Pawn pawn, Room room, StrataGasDef gas)
        {
            StrataAirGrid grid = ActiveAirGrid;
            int idx = GridGasIndex(gas);
            if (grid == null || idx < 0)
            {
                return EffectiveBreathDensity(room, gas);
            }
            float d = grid.At(pawn.Position, idx);
            if (idx == StrataAirGrid.O2)
            {
                d *= 1f - StrataAirHooks.VanillaGasFractionAt(map, pawn.Position);
                d *= 1f - FoulGasShare(room);
                d *= 1f - StrataVacuum.For(room);
            }
            return d;
        }

        // On the per-cell grid, harm follows Atmosphere Overhaul's lines:
        // hypoxia below 100 hPa of O₂ (about 10%), CO₂ trouble from 4%.
        internal const float GridHypoxiaOxygen = 0.10f;
        internal const float GridCo2Harm = 0.04f;

        // Mild breathlessness below about 190 hPa of O₂ (about 19%).
        internal const float ShortOfBreathOxygen = 0.19f;
        private const float ShortOfBreathRange = 0.09f;
        private const float ShortOfBreathStep = 0.12f;

        private float HarmThreshold(StrataGasDef gas)
        {
            if (ActiveAirGrid == null)
            {
                return gas.harmThreshold;
            }
            if (gas == StrataGasDefOf.Strata_Oxygen)
            {
                return GridHypoxiaOxygen;
            }
            return gas == StrataGasDefOf.Strata_CarbonDioxide ? GridCo2Harm : gas.harmThreshold;
        }

        // Alert lines: just above the harm lines of whichever air model runs.
        public float OxygenWorryThreshold => ActiveAirGrid != null ? 0.12f : AtmosphereVolumeUtility.OxygenWorryThreshold;
        public float CarbonDioxideWorryThreshold => ActiveAirGrid != null ? 0.03f : AtmosphereVolumeUtility.CarbonDioxideWorryThreshold;

        // Eases toward (19% − O₂) / 9%, only on the per-cell grid.
        private void UpdateShortOfBreath(Pawn pawn, float oxygen)
        {
            HediffDef def = StrataHediffDefOf.Strata_ShortOfBreath;
            if (def == null)
            {
                return;
            }
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            float target = ActiveAirGrid == null ? 0f
                : Mathf.Clamp01((ShortOfBreathOxygen - oxygen) / ShortOfBreathRange)
                    * StrataAirHooks.Exposure(pawn, StrataGasDefOf.Strata_Oxygen);
            if (hediff == null)
            {
                if (target >= 0.05f)
                {
                    hediff = pawn.health.AddHediff(def);
                    hediff.Severity = Mathf.Min(target, ShortOfBreathStep);
                }
                return;
            }
            float next = Mathf.MoveTowards(hediff.Severity, target, ShortOfBreathStep);
            if (next <= 0.01f)
            {
                pawn.health.RemoveHediff(hediff);
                return;
            }
            hediff.Severity = next;
        }

        // Share of the room Strata's pollutant gases fill.
        private float FoulGasShare(Room room)
        {
            if (room == null || !clouds.TryGetValue(room.ID, out Cloud c))
            {
                return 0f;
            }
            return Mathf.Clamp01(AtmosphericMix.PollutantFraction(c.density, map));
        }

        public override void MapGenerated()
        {
            base.MapGenerated();
            AirGrid.Notify_MapGenerated();
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            atmosphereWarmupTick = Find.TickManager.TicksGame;
            AtmosphereSimulator.MaybeSendFirstDescentLetter(map);
        }

        private bool AtmosphereWarmingUp()
        {
            if (atmosphereWarmupTick < 0)
            {
                return false;
            }
            if (clouds.Count > 0 || StrataLevelPerfUtility.ColonyPresenceCount(map) > 0)
            {
                atmosphereWarmupTick = -1;
                return false;
            }
            return Find.TickManager.TicksGame - atmosphereWarmupTick < AtmosphereWarmupTicks;
        }

        private int AtmosphereCycleInterval()
        {
            return CycleTicks * StrataLevelPerfUtility.AtmosphereCycleMultiplier(map);
        }

        private bool ShouldSkipOverlayRebuild()
        {
            // Non-viewed maps: never rebuild the cell overlay (FPS+-style local skip).
            return Find.CurrentMap != map;
        }

        public Color Color => Color.white;

        // Queue gas into a cell's room before the map is ready for room
        // lookups (during generation) or from another map. Applied without the
        // ventilated cap: seeds are pressurized pockets, not steady inflows.
        public static void QueueSeed(Map map, IntVec3 cell, StrataGasDef gas, float density)
        {
            if (map == null || gas == null || density <= 0f)
            {
                return;
            }
            if (!pendingSeedsByMap.TryGetValue(map.uniqueID, out List<PendingSeed> list))
            {
                pendingSeedsByMap[map.uniqueID] = list = new List<PendingSeed>();
            }
            list.Add(new PendingSeed { cell = cell, gas = gas, density = density });
        }

        // Called from Patch_DeinitAndRemoveMap_CleanupAtmosphere when a pocket map
        // is removed. Prevents dead map IDs from accumulating in the static dictionary
        // across the session.
        public static void RemovePendingSeeds(int mapUniqueId)
        {
            pendingSeedsByMap.Remove(mapUniqueId);
        }

        // Map IDs restart with each game, so seeds left from the last game
        // must not land on a new map that reuses the ID.
        public static void ResetSession()
        {
            pendingSeedsByMap.Clear();
        }

        public bool GetCellBool(int index)
        {
            if (overlayColorCache != null && index >= 0 && index < overlayColorCache.Length)
            {
                return overlayColorCache[index].a > 0;
            }
            return GasOverlayUtility.CellHasOverlayGas(cellDensity, index, map);
        }

        public Color GetCellExtraColor(int index)
        {
            if (overlayColorCache != null && index >= 0 && index < overlayColorCache.Length)
            {
                return overlayColorCache[index];
            }
            return GasOverlayUtility.GetCellOverlayColor(cellDensity, index, map);
        }

        public float DensityInRoom(Room room, StrataGasDef gas)
        {
            StrataAirGrid grid = ActiveAirGrid;
            int idx = GridGasIndex(gas);
            if (grid != null && idx >= 0 && room != null)
            {
                return grid.RoomAverage(room, idx);
            }
            return room != null && gas != null && clouds.TryGetValue(room.ID, out Cloud c)
                ? c.density[gas.index]
                : 0f;
        }

        // Breath/harm/UI density: missing cloud on a sealed room that should have
        // air is treated as ambient — never as vacuum (0 → instant hypoxia).
        public float EffectiveBreathDensity(Room room, StrataGasDef gas)
        {
            if (room == null || gas == null)
            {
                return 0f;
            }
            StrataAirGrid grid = ActiveAirGrid;
            int gridIdx = GridGasIndex(gas);
            if (grid != null && gridIdx >= 0)
            {
                float avg = grid.RoomAverage(room, gridIdx);
                if (gridIdx == StrataAirGrid.O2)
                {
                    avg *= 1f - StrataAirHooks.VanillaGasFraction(map, room);
                    avg *= 1f - FoulGasShare(room);
                    avg *= 1f - StrataVacuum.For(room);
                }
                return avg;
            }
            if (clouds.TryGetValue(room.ID, out Cloud c))
            {
                float d = c.density[gas.index];
                if (gas == StrataGasDefOf.Strata_Oxygen && BreathingActive()
                    && AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room))
                {
                    // The game's tox gas, rot stink and smoke take up room the
                    // air would fill: a room thick with them is short of O₂.
                    d *= 1f - StrataAirHooks.VanillaGasFraction(map, room);
                    // Vacuum from the level above: that much of the air is gone.
                    d *= 1f - StrataVacuum.For(room);
                }
                return d;
            }
            if (!BreathingActive() || !AtmosphericMix.IsAtmosphericComponent(gas)
                || room.UsesOutdoorTemperature)
            {
                return 0f;
            }
            bool needsAmbientFallback = AtmosphericMix.ForcesAmbientInEnclosedRooms(map)
                || AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room);
            if (!needsAmbientFallback)
            {
                return 0f;
            }
            AtmosphericMix.TargetMix target = AtmosphericMix.TargetForMap(map);
            if (gas == StrataGasDefOf.Strata_Oxygen)
            {
                return target.oxygen;
            }
            if (gas == StrataGasDefOf.Strata_CarbonDioxide)
            {
                return target.carbonDioxide;
            }
            if (gas == StrataGasDefOf.Strata_Nitrogen)
            {
                return target.nitrogen;
            }
            if (gas == StrataGasDefOf.Strata_Argon)
            {
                return target.argon;
            }
            return 0f;
        }

        public float DensityAtCell(IntVec3 cell, StrataGasDef gas)
        {
            Room room = cell.IsValid && cell.InBounds(map) ? cell.GetRoom(map) : null;
            return DensityInRoom(room, gas);
        }

        // Smoke density, kept for the original callers.
        public float DensityInRoom(Room room)
        {
            return DensityInRoom(room, StrataGasDefOf.Strata_Smoke);
        }

        // The densest cloud of a gas on this map, for alerts and dev tools.
        public bool TryGetWorstCloud(StrataGasDef gas, out IntVec3 cell, out float density)
        {
            cell = IntVec3.Invalid;
            density = 0f;
            foreach (Cloud c in clouds.Values)
            {
                if (c.density[gas.index] > density && c.sample.IsValid)
                {
                    density = c.density[gas.index];
                    cell = c.sample;
                }
            }
            return density > 0f;
        }

        // The densest cloud of any pawn-harming gas on this map.
        public bool TryGetWorstHarmfulCloud(out IntVec3 cell, out float density)
        {
            cell = IntVec3.Invalid;
            density = 0f;
            List<StrataGasDef> gases = Gases;
            for (int g = 0; g < gases.Count; g++)
            {
                StrataGasDef gas = gases[g];
                if (gas.harmHediff == null)
                {
                    continue;
                }
                if (TryGetWorstCloud(gas, out IntVec3 gasCell, out float gasDensity))
                {
                    float worry = gas.harmWhenBelow
                        ? Mathf.Max(0f, gas.harmThreshold - gasDensity)
                        : gasDensity;
                    if (worry > density)
                    {
                        density = worry;
                        cell = gasCell;
                    }
                }
            }
            return density > 0f;
        }

        // Dev helpers.
        public string DebugSummary()
        {
            if (clouds.Count == 0)
            {
                return "  (no active gas)";
            }
            var sb = new System.Text.StringBuilder();
            foreach (KeyValuePair<int, Cloud> kv in clouds)
            {
                var parts = new List<string>();
                foreach (StrataGasDef gas in Gases)
                {
                    if (kv.Value.density[gas.index] > 0f)
                    {
                        parts.Add($"{gas.label} {kv.Value.density[gas.index]:F2}");
                    }
                }
                sb.AppendLine($"  room {kv.Key} ({kv.Value.cells} cells): {string.Join(", ", parts)} @ {kv.Value.sample}");
            }
            return sb.ToString().TrimEnd();
        }

        public void ClearAll()
        {
            clouds.Clear();
            FlammableRiskCells.Clear();
            ClearCellDensity();
            drawer?.SetDirty();
#if RIMWORLD_1_7
            gasTextureDirty = true;
#endif
        }

        // Dev: instantly fill the room containing a cell with a gas.
        public void DebugSaturate(IntVec3 cell, StrataGasDef gas = null, float density = 1f)
        {
            DebugSetGas(cell, gas ?? StrataGasDefOf.Strata_Smoke, density);
        }

        // Dev: set one gas channel in a room to an exact density.
        public void DebugSetGas(IntVec3 cell, StrataGasDef gas, float density)
        {
            if (gas == null || !cell.InBounds(map))
            {
                return;
            }
            Room room = cell.GetRoom(map);
            if (room == null)
            {
                return;
            }
            Cloud c = CloudFor(room, cell);
            c.density[gas.index] = ClampGasDensity(gas, Mathf.Max(0f, density));
            AtmosphericMix.FinalizeMix(c.density, map);
            c.sample = cell;
            CullOrStore(room.ID, c);
            MarkCellDensityDirty();
            RebuildCellDensity();
        }

        // A pressurized burst - a breached pocket or an incident - that
        // ignores the ventilated cap. It still drains through outlets over the
        // following cycles.
        public void AddGasBurst(Room room, StrataGasDef gas, float density, IntVec3 sample)
        {
            if (room == null || gas == null || density <= 0f)
            {
                return;
            }
            AddGasToRoom(room, gas, density, sample, bypassCap: true);
            if (clouds.TryGetValue(room.ID, out Cloud c))
            {
                // Pressurized pocket: reach at least this density, not just add a trickle.
                c.density[gas.index] = ClampGasDensity(gas, Mathf.Max(c.density[gas.index], density));
                AtmosphericMix.FinalizeMix(c.density, map);
                c.sample = sample.IsValid && sample.InBounds(map) && sample.GetRoom(map) == room
                    ? sample
                    : c.sample;
                CullOrStore(room.ID, c);
            }
            RebuildCellDensity();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            List<CloudSaveData> saved = null;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                saved = new List<CloudSaveData>();
                foreach (Cloud c in clouds.Values)
                {
                    if (c.sample.IsValid && c.Total() > 0f)
                    {
                        saved.Add(CloudSaveData.From(c));
                    }
                }
            }
            Scribe_Collections.Look(ref saved, "strataClouds", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && saved != null)
            {
                // Rooms are not rebuilt yet; re-anchor on the first cycle.
                loadedClouds = saved;
            }
            Scribe_Values.Look(ref breathableAirSeeded, "strataBreathableAirSeeded", defaultValue: false);
            Vacuum.ExposeData();
            AirGrid.ExposeData();
        }

        public override void MapComponentTick()
        {
            // Dig/tower LongEvent: don't pay atmosphere while a pocket is generating.
            if (StrataPocketMapOpen.AnyGenerating)
            {
                return;
            }
            // Tripped: hold every room's gas as it is. Never zero it, so a
            // re-arm (or restart) resumes from the same atmosphere.
            if (StrataFaultGuard.IsTripped(StrataFaultGuard.System.Atmosphere))
            {
                return;
            }
            try
            {
                MapComponentTickInner();
            }
            catch (System.Exception e)
            {
                StrataFaultGuard.Report(StrataFaultGuard.System.Atmosphere, "atmosphere tick", e);
            }
        }

        private void MapComponentTickInner()
        {
            VanillaGasBridge.Tick(this);
            StrataAtmosphereOverhaulSoftCompat.Tick(this);
            Vacuum.Tick();
            if (StrataAirGrid.ActiveOn(map))
            {
                AirGrid.Tick(this);
                if (AirGrid.Seeded)
                {
                    StrataAirGridLife.Tick(this, AirGrid);
                }
            }
            else if (Find.TickManager.TicksGame % StrataAirGrid.StepTicks == 0)
            {
                StrataAirTemperature.SetActive(map, null);
            }

            bool breathing = BreathingActive();
            if (breathing && !wasBreathingActive)
            {
                // Opt-in just enabled — force a fresh ambient seed pass.
                breathableAirSeeded = false;
                breathableSeedRetryTick = -1;
                breathableSeedRoomCursor = 0;
            }
            wasBreathingActive = breathing;

            // Gases off + no clouds: zero work (do not keep sim alive for registered
            // emitters/vents — those comps idle when toggles are off).
            if (IsAtmosphereSimulationIdle())
            {
                // Do NOT mark breathableAirSeeded while gases are off — that
                // permanently skipped seeding when the player later opts in.
                return;
            }

            EnsureBuildingCompsRegistered();

            if (pendingSeedsByMap.ContainsKey(map.uniqueID))
            {
                DrainPendingSeeds();
            }

            if (!breathableAirSeeded && StrataMapUtility.IsUnderground(map))
            {
                TrySeedBreathableAir();
            }

            if (ShouldSkipHeavyAtmosphereCycle())
            {
                return;
            }

            if (atmosphereCyclePhase >= 0)
            {
                RunAtmospherePhase(atmosphereCyclePhase);
                atmosphereCyclePhase++;
                if (atmosphereCyclePhase >= cyclePhaseCount)
                {
                    atmosphereCyclePhase = -1;
                    ReadoutGeneration++;
                }
                return;
            }

            if ((Find.TickManager.TicksGame + map.uniqueID) % AtmosphereCycleInterval() != 0)
            {
                return;
            }

            cycleLite = StrataLevelPerfUtility.LiteAtmosphereOnMap(map);
            cyclePhaseCount = StrataLevelPerfUtility.AtmospherePhaseCount(map);
            atmosphereCyclePhase = 1;
            RunAtmospherePhase(0);
        }

        private void RunAtmospherePhase(int phase)
        {
            if (cycleLite)
            {
                RunLiteAtmospherePhase(phase);
                return;
            }

            switch (phase)
            {
                case 0:
                    RunAtmospherePrep();
                    break;
                case 1:
                    RunAtmosphereTransport();
                    break;
                case 2:
                    RunAtmosphereSources();
                    break;
                case 3:
                    // V3.5: room-volume sim only — no per-cell breath grid phases.
                    if (cyclePhaseCount <= 4)
                    {
                        FinishAtmosphereCycle();
                    }
                    break;
                case 4:
                    FinishAtmosphereCycle();
                    break;
            }
        }

        private void RunLiteAtmospherePhase(int phase)
        {
            switch (phase)
            {
                case 0:
                    RunAtmospherePrep();
                    RefreshOutdoorVentCache();
                    ProcessDirectionalVents();
                    ProcessGasPipeNetworks();
                    break;
                case 1:
                    if (PollutantGasesActive())
                    {
                        SmokeRiseUtility.ProcessMap(this);
                        SmokeRiseUtility.ProcessGasSink(this);
                        SmokeRiseUtility.ProcessTowerShafts(this);
                    }
                    ProcessDoorFlow();
                    RunDisperseClouds();
                    // RunEmittersAndHazards already runs breathing + methane.
                    RunEmittersAndHazards(skipReplenishOxygen: StrataLevelPerfUtility.IsHibernating(map));
                    break;
                case 2:
                    FinishAtmosphereCycle();
                    break;
            }
        }

        private void RunAtmospherePrep()
        {
            DrainLoadedClouds();
            DrainPendingSeeds();
            NormalizeClouds();
            MigrateLoadedMixes();
            ApplyGasToggleZeros();
            cellDensityDirty = clouds.Count > 0
                || (BreathingActive() && StrataMapUtility.IsUnderground(map));
        }

        private void ApplyGasToggleZeros()
        {
            if (!NaturalGasesActive())
            {
                ZeroGasEverywhere(StrataGasDefOf.Strata_Oxygen);
                ZeroGasEverywhere(StrataGasDefOf.Strata_CarbonDioxide);
                ZeroGasEverywhere(StrataGasDefOf.Strata_Nitrogen);
                ZeroGasEverywhere(StrataGasDefOf.Strata_Argon);
            }
            if (StrataMod.Settings != null && !StrataMod.Settings.PollutantGasesActive)
            {
                ZeroPollutantGasesEverywhere();
            }
        }

        private void ZeroPollutantGasesEverywhere()
        {
            List<StrataGasDef> gases = Gases;
            for (int i = 0; i < gases.Count; i++)
            {
                StrataGasDef gas = gases[i];
                if (AtmosphericMix.IsPollutantGas(gas))
                {
                    ZeroGasEverywhere(gas);
                }
            }
        }

        private void RunAtmosphereTransport()
        {
            RefreshOutdoorVentCache();
            ProcessDirectionalVents();
            ProcessGasPipeNetworks();
            if (PollutantGasesActive())
            {
                SmokeRiseUtility.ProcessMap(this);
                SmokeRiseUtility.ProcessGasSink(this);
                SmokeRiseUtility.ProcessTowerShafts(this);
            }
            ReplenishAmbientAtmosphere();
            ProcessDoorFlow();
            RunDisperseClouds();
        }

        private void RunAtmosphereSources()
        {
            // Transport already replenished once this cycle.
            RunEmittersAndHazards(skipReplenishOxygen: true);
        }

        private void RunEmittersAndHazards(bool skipReplenishOxygen)
        {
            if (!skipReplenishOxygen)
            {
                ReplenishAmbientAtmosphere();
            }
            RunEmitters();
            ProcessRoomBreathingAndPlants();
            if (BreathingActive())
            {
                StrataAirHooks.RunCycle(this, MetabolismReferenceRoomCells, ActiveAirGrid != null);
            }
            ProcessAnimalMethane();
            CheckIgnition();
            ProcessOxygenDisplacement();
            ProcessGeyserSteam();
            ProcessScrubbers();
        }

        private List<int> SnapshotCloudKeys()
        {
            cloudKeyScratch.Clear();
            if (clouds.Count > 0)
            {
                cloudKeyScratch.AddRange(clouds.Keys);
            }
            return cloudKeyScratch;
        }

        private void MigrateLoadedMixes()
        {
            foreach (int id in SnapshotCloudKeys())
            {
                if (!clouds.TryGetValue(id, out Cloud c))
                {
                    continue;
                }
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null)
                {
                    continue;
                }
                AtmosphericMix.MigrateLegacyRoomMix(this, room, c.sample, map);
            }
        }

        private void RunDisperseClouds()
        {
            foreach (int id in SnapshotCloudKeys())
            {
                Cloud c = clouds[id];
                Room r = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                // Door/region rebuild can orphan a sample for a tick — do not
                // treat that as open sky or smoke resets on every door swing (AZR-353).
                if (r == null)
                {
                    if (TryReanchorCloudSample(c) && c.sample.IsValid && c.sample.InBounds(map))
                    {
                        r = c.sample.GetRoom(map);
                    }
                    if (r == null)
                    {
                        foreach (StrataGasDef gas in Gases)
                        {
                            c.density[gas.index] *= 1f - Mathf.Clamp01(gas.passiveLeak);
                        }
                        CullOrStore(id, c);
                        continue;
                    }
                }
                if (r.UsesOutdoorTemperature)
                {
                    AtmosphericMix.ApplyOutdoorVentDrain(c.density, map, OutdoorDisperse);
                }
                else if (r.OpenRoofCount > 0)
                {
                    float roofDrain = Mathf.Clamp01(OpenRoofVent * Mathf.Min(r.OpenRoofCount, 5));
                    AtmosphericMix.ApplyOutdoorVentDrain(c.density, map, roofDrain);
                }
                else
                {
                    foreach (StrataGasDef gas in Gases)
                    {
                        c.density[gas.index] *= 1f - Mathf.Clamp01(gas.passiveLeak);
                    }
                }
                CullOrStore(id, c);
            }
        }

        private bool TryReanchorCloudSample(Cloud cloud)
        {
            if (cloud == null || !cloud.sample.IsValid || !cloud.sample.InBounds(map))
            {
                return false;
            }
            foreach (IntVec3 dir in GenAdj.CardinalDirections)
            {
                IntVec3 n = cloud.sample + dir;
                if (!n.InBounds(map))
                {
                    continue;
                }
                Room room = n.GetRoom(map);
                if (room != null && !room.IsDoorway)
                {
                    cloud.sample = n;
                    return true;
                }
            }
            return false;
        }

        private void RunEmitters()
        {
            bool pollutantOff = StrataMod.Settings != null && !StrataMod.Settings.PollutantGasesActive;
            foreach (CompExhaust emitter in Emitters)
            {
                if (!emitter.parent.Spawned || !emitter.Active)
                {
                    continue;
                }
                StrataGasDef gas = emitter.GasDef;
                if (pollutantOff && AtmosphericMix.IsPollutantGas(gas))
                {
                    continue;
                }
                Room r = emitter.parent.GetRoom();
                if (r == null || r.UsesOutdoorTemperature)
                {
                    continue;
                }
                if (BreathingActive() && gas == StrataGasDefOf.Strata_Oxygen && emitter.Props.LifeSupport)
                {
                    // V3.5: oxygen pumps inject into the room volume (no cell grid).
                    AddGasToRoom(r, gas, emitter.Props.emissionPerCycle, emitter.parent.Position, bypassCap: true);
                    continue;
                }
                float add = emitter.Props.LifeSupport
                    ? emitter.Props.emissionPerCycle
                    : emitter.Props.emissionPerCycle / Mathf.Max(r.CellCount, 1);
                bool bypassCap = emitter.Props.LifeSupport
                    || gas == StrataGasDefOf.Strata_Oxygen || gas == StrataGasDefOf.Strata_CarbonDioxide;
                AddGasToRoom(r, gas, add, emitter.parent.Position, bypassCap: bypassCap);
            }
        }

        private void FinishAtmosphereCycle()
        {
            if (NeedsCellDensityRebuild() && cellDensityDirty)
            {
                // The per-cell planes only feed the gas overlay. Filling them
                // walks every room cell and bakes a colour for every map cell,
                // so it waits until the overlay is on screen for this map.
                if (Patch_GasOverlay.ShowGasOverlay && !ShouldSkipOverlayRebuild())
                {
                    RebuildCellDensity();
                    overlayStale = false;
                }
                else
                {
                    overlayStale = true;
                }
                cellDensityDirty = false;
            }
            MaybeAffectPawns();
            MaybeThrowMotes();
        }

        private void MaybeAffectPawns()
        {
            int interval = StrataLevelPerfUtility.PawnGasAffectInterval(map);
            pawnAffectCooldown++;
            if (pawnAffectCooldown < interval)
            {
                return;
            }
            pawnAffectCooldown = 0;
            AffectPawns();
        }

        internal void MarkCellDensityDirty()
        {
            cellDensityDirty = true;
        }

        private void MaybeThrowMotes()
        {
            if (!StrataLevelPerfUtility.ShouldThrowGasMotes(map))
            {
                return;
            }
            ThrowMotes();
        }

        internal bool TryGetRoomDensity(Room room, out float[] density)
        {
            density = null;
            if (room == null || !clouds.TryGetValue(room.ID, out Cloud c))
            {
                return false;
            }
            density = c.density;
            return true;
        }

        // Ambient replenishment must seed enclosed rooms that never received
        // smoke or other gas — TryGetRoomDensity alone skips empty rooms.
        internal bool EnsureRoomDensity(Room room, IntVec3 sample, out float[] density)
        {
            density = null;
            if (room == null)
            {
                return false;
            }
            if (!TryGetOrCreateCloud(room, sample, out Cloud c))
            {
                return false;
            }
            density = c.density;
            return true;
        }

        internal void WriteRoomDensity(Room room, float[] density, IntVec3 sample)
        {
            if (room == null || density == null)
            {
                return;
            }
            if (!TryGetOrCreateCloud(room, sample, out Cloud c))
            {
                return;
            }
            System.Array.Copy(density, c.density, density.Length);
            ClampCloudDensities(c);
            c.sample = sample.IsValid ? sample : c.sample;
            c.cells = Mathf.Max(room.CellCount, 1);
            CullOrStore(room.ID, c);
        }

        private bool TryGetOrCreateCloud(Room room, IntVec3 sample, out Cloud c)
        {
            c = null;
            if (room == null)
            {
                return false;
            }
            c = CloudFor(room, default);
            if (!sample.IsValid || !sample.InBounds(map) || sample.GetRoom(map) != room)
            {
                TryGetSampleCell(room, out sample);
            }
            c.sample = sample.IsValid ? sample : c.sample;
            return true;
        }

        // True when gas systems are off and nothing remains to simulate.
        // Emitters/vents stay registered while gases are off — they must not
        // keep the multi-phase cycle alive.
        private bool IsAtmosphereSimulationIdle()
        {
            if (NaturalGasesActive() || PollutantGasesActive())
            {
                return false;
            }
            return clouds.Count == 0
                && loadedClouds == null
                && !pendingSeedsByMap.ContainsKey(map.uniqueID);
        }

        private bool ShouldSkipHeavyAtmosphereCycle()
        {
            if (IsAtmosphereSimulationIdle())
            {
                return true;
            }
            if (!StrataLevelPerfUtility.IsHibernating(map))
            {
                return false;
            }
            if (clouds.Count > 0 || loadedClouds != null || pendingSeedsByMap.ContainsKey(map.uniqueID))
            {
                return false;
            }
            return Emitters.Count == 0 && Vents.Count == 0 && Updrafts.Count == 0
                && GasExchangers.Count == 0 && Scrubbers.Count == 0;
        }

        private void EnsureBuildingCompsRegistered()
        {
            if (buildingCompsRegistered)
            {
                return;
            }
            buildingCompsRegistered = true;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing is not ThingWithComps twc || !thing.Spawned)
                {
                    continue;
                }
                twc.GetComp<CompExhaust>()?.RegisterWithAtmosphere(this);
            }
        }

        private void DrainLoadedClouds()
        {
            if (loadedClouds == null)
            {
                return;
            }
            foreach (CloudSaveData data in loadedClouds)
            {
                data.Restore(this);
            }
            loadedClouds = null;
        }

        private void DrainPendingSeeds()
        {
            if (!pendingSeedsByMap.TryGetValue(map.uniqueID, out List<PendingSeed> seeds))
            {
                return;
            }

            var remaining = new List<PendingSeed>();
            foreach (PendingSeed seed in seeds)
            {
                Room room = seed.cell.InBounds(map) ? seed.cell.GetRoom(map) : null;
                if (room == null)
                {
                    remaining.Add(seed);
                    continue;
                }
                AddGasToRoom(room, seed.gas, seed.density, seed.cell, bypassCap: true);
            }

            if (remaining.Count > 0)
            {
                pendingSeedsByMap[map.uniqueID] = remaining;
            }
            else
            {
                pendingSeedsByMap.Remove(map.uniqueID);
            }
        }

        // Re-key every cloud to the room its sample currently resolves to.
        // Mining and construction change room identity: a breached pocket
        // chamber merges into the corridor that broke it open, and this is
        // where its pressurized gas dilutes (mass-conservingly) into the
        // larger combined room.
        private void NormalizeClouds()
        {
            if (clouds.Count == 0)
            {
                return;
            }
            List<int> keys = SnapshotCloudKeys();
            foreach (int id in keys)
            {
                if (!clouds.TryGetValue(id, out Cloud c))
                {
                    continue;
                }
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null)
                {
                    continue; // orphaned; the disperse step decays it like open air
                }
                int newCells = Mathf.Max(room.CellCount, 1);
                if (newCells > c.cells && c.cells > 0)
                {
                    // The room grew (a wall came down): the same gas mass now
                    // fills more space. On a shrink the gas split evenly with
                    // the space, so density is already right.
                    float scale = (float)c.cells / newCells;
                    for (int g = 0; g < c.density.Length; g++)
                    {
                        c.density[g] *= scale;
                    }
                }
                c.cells = newCells;
                if (room.ID == id)
                {
                    continue;
                }
                clouds.Remove(id);
                if (clouds.TryGetValue(room.ID, out Cloud other))
                {
                    // Two clouds merged: volume-weighted mix, not stacked channels.
                    AtmosphericMix.MergeRoomMix(other.density, c.density, other.cells, c.cells);
                    other.cells = newCells;
                    ClampCloudDensities(other);
                }
                else
                {
                    clouds[room.ID] = c;
                }
            }
        }

        private void ZeroGasEverywhere(StrataGasDef gas)
        {
            foreach (int id in SnapshotCloudKeys())
            {
                Cloud c = clouds[id];
                if (c.density[gas.index] <= 0f)
                {
                    continue;
                }
                c.density[gas.index] = 0f;
                CullOrStore(id, c);
            }
        }

        // Move gas through open doors. Runs on a snapshot of the gassy
        // rooms; gas pushed into a fresh room joins the simulation next
        // cycle.
        private void ProcessDoorFlow()
        {
            if (clouds.Count == 0)
            {
                return;
            }
            RefreshOutdoorVentCache();
            bool ambientLocked = AtmosphericMix.ForcesAmbientInEnclosedRooms(map);
            foreach (int id in SnapshotCloudKeys())
            {
                if (!clouds.TryGetValue(id, out Cloud c))
                {
                    continue;
                }
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                // Surface and upper decks reset every room's air to the
                // outdoor mix each cycle, so a room with no pollutants has
                // nothing to push: whatever it sent would be overwritten.
                // Gassy neighbours still push into it from their own turn.
                if (ambientLocked && !HasPollutant(c))
                {
                    continue;
                }
                bool changed = false;
                bool hasOutdoorWallVent = false;
                // Doors are their own one-cell "doorway room" and never show
                // up in the room's Regions: the room's border openings list
                // them. Vanilla wall vents flow gas the same way they flow heat.
                RoomBorderOpenings.Opening[] openings = BorderOpenings.For(room);
                for (int i = 0; i < openings.Length; i++)
                {
                    RoomBorderOpenings.Opening o = openings[i];
                    if (o.Sealed || !o.IsOpenNow)
                    {
                        continue;
                    }
                    Building opening = o.building;
                    bool isVent = !o.isDoor;
                    Room neighbor = null;
                    bool exterior = false;
                    if (isVent)
                    {
                        if (SmokeVentUtility.VentLeadsOutdoors(opening, room))
                        {
                            exterior = true;
                            hasOutdoorWallVent = true;
                        }
                        else
                        {
                            Room exhaustRoom = SmokeVentUtility.ExhaustRoom(opening);
                            if (exhaustRoom != null && exhaustRoom != room && !exhaustRoom.IsDoorway
                                && !exhaustRoom.UsesOutdoorTemperature && exhaustRoom.CellCount > 0)
                            {
                                neighbor = exhaustRoom;
                            }
                        }
                    }
                    else
                    {
                        foreach (IntVec3 dir in GenAdj.CardinalDirections)
                        {
                            IntVec3 beyond = opening.Position + dir;
                            if (!beyond.InBounds(map))
                            {
                                continue;
                            }
                            if (SmokeVentUtility.CellIsOutdoor(map, beyond))
                            {
                                exterior = true;
                                continue;
                            }
                            Room other = beyond.GetRoom(map);
                            if (other == null || other == room || other.IsDoorway)
                            {
                                continue;
                            }
                            if (other.PsychologicallyOutdoors || other.UsesOutdoorTemperature)
                            {
                                exterior = true;
                            }
                            else
                            {
                                neighbor = other;
                            }
                        }
                    }
                    if (exterior)
                    {
                        // Outdoor drain runs once per room below via the vent cluster.
                        continue;
                    }
                    if (neighbor != null && neighbor.CellCount > 0)
                    {
                        // Equalize toward the volume-weighted mix of the two
                        // rooms, conserving gas mass: what a small room
                        // loses in density, a big hall gains as a thin haze.
                        float cellsHere = Mathf.Max(room.CellCount, 1);
                        float cellsThere = neighbor.CellCount;
                        float flowRate = isVent ? VentInteriorFlow : InteriorDoorFlow;
                        foreach (StrataGasDef gas in Gases)
                        {
                            float density = c.density[gas.index];
                            float there = DensityInRoom(neighbor, gas);
                            float equilibrium = (density * cellsHere + there * cellsThere) / (cellsHere + cellsThere);
                            float drop = (density - equilibrium) * flowRate;
                            if (drop > 0.005f)
                            {
                                c.density[gas.index] = density - drop;
                                AddGasToRoom(neighbor, gas, drop * cellsHere / cellsThere, opening.Position);
                                changed = true;
                            }
                        }
                    }
                }
                float outdoorDrain = 0f;
                if (outdoorVentDirectRoomIds.Contains(id))
                {
                    outdoorDrain = ExteriorDoorDrain;
                }
                else if (outdoorVentRoomIds.Contains(id))
                {
                    outdoorDrain = InteriorOutdoorDrain;
                }
                if (outdoorDrain > 0f || hasOutdoorWallVent)
                {
                    float drain = outdoorDrain;
                    if (hasOutdoorWallVent)
                    {
                        drain = 1f - (1f - drain) * (1f - VentExteriorDrain);
                    }
                    AtmosphericMix.ApplyOutdoorVentDrain(c.density, map, drain);
                    changed = true;
                }
                if (changed)
                {
                    CullOrStore(id, c);
                }
            }
        }

        private static bool HasPollutant(Cloud c)
        {
            List<StrataGasDef> gases = Gases;
            for (int i = 0; i < gases.Count; i++)
            {
                StrataGasDef gas = gases[i];
                if (c.density[gas.index] > 0f && AtmosphericMix.IsPollutantGas(gas))
                {
                    return true;
                }
            }
            return false;
        }

        private void RefreshOutdoorVentCache()
        {
            int cycle = Find.TickManager.TicksGame / Mathf.Max(AtmosphereCycleInterval(), 1);
            if (outdoorVentCacheCycle == cycle)
            {
                return;
            }
            outdoorVentCacheCycle = cycle;
            outdoorVentRoomIds.Clear();
            outdoorVentDirectRoomIds.Clear();
            SmokeVentUtility.CollectOutdoorVentCluster(map, outdoorVentRoomIds, CellHasSealedGasAirlock);
            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room == null || room.IsDoorway || !outdoorVentRoomIds.Contains(room.ID))
                {
                    continue;
                }
                if (SmokeVentUtility.RoomHasDirectOutdoorOpening(room))
                {
                    outdoorVentDirectRoomIds.Add(room.ID);
                }
            }
        }

        // A working gas outlet: open sky, an open exterior door, a vanilla
        // wall vent facing open air, a fan or louver whose exhaust side (or
        // duct run) reaches outdoors, or a powered updraft filter beside an
        // unsealed shaft.
        public bool RoomIsProperlyVentilated(Room room)
        {
            if (room == null)
            {
                return false;
            }
            RefreshOutdoorVentCache();
            if (outdoorVentRoomIds.Contains(room.ID))
            {
                return true;
            }
            // Asked for every breath and inflow; the answer only moves when
            // doors, vents or fans change, so hold it for the cycle like the
            // outdoor-vent cluster above.
            if (ventilatedRoomCycle != outdoorVentCacheCycle)
            {
                ventilatedRoomCycle = outdoorVentCacheCycle;
                ventilatedByRoom.Clear();
            }
            if (!ventilatedByRoom.TryGetValue(room.ID, out bool ventilated))
            {
                ventilated = RoomIsProperlyVentilatedUncached(room);
                ventilatedByRoom[room.ID] = ventilated;
            }
            return ventilated;
        }

        private bool RoomIsProperlyVentilatedUncached(Room room)
        {
            if (room.OpenRoofCount > 0 || SmokeVentUtility.RoomHasOpenExteriorDoor(room)
                || SmokeVentUtility.HasOutdoorWallVent(room))
            {
                return true;
            }
            foreach (CompExhaustVent vent in Vents)
            {
                if (!vent.parent.Spawned || !vent.Active || vent.IntakeRoom != room)
                {
                    continue;
                }
                if (SmokeVentUtility.ExhaustOpensIntoDuct(vent.parent, out HashSet<IntVec3> network))
                {
                    if (SmokeVentUtility.DuctNetworkReachesOutdoor(map, network))
                    {
                        return true;
                    }
                    continue;
                }
                Room exhaust = vent.ExhaustRoom;
                if ((exhaust != null && exhaust.UsesOutdoorTemperature)
                    || SmokeVentUtility.CellIsOutdoor(map, SmokeVentUtility.ExhaustCell(vent.parent)))
                {
                    return true;
                }
            }
            foreach (CompSmokeUpdraft updraft in Updrafts)
            {
                if (updraft.parent.Spawned && updraft.Active
                    && updraft.parent.GetRoom() == room
                    && RoomHasOpenShaftUp(room))
                {
                    return true;
                }
            }
            foreach (CompGasExchanger exchanger in GasExchangers)
            {
                if (exchanger.parent.Spawned && exchanger.Active
                    && exchanger.parent.GetRoom() == room
                    && RoomHasOpenShaftUp(room))
                {
                    return true;
                }
            }
            return false;
        }

        internal float ShaftRiseBoostForRoom(Room room)
        {
            if (room == null)
            {
                return 0f;
            }
            float boost = 0f;
            foreach (CompSmokeUpdraft updraft in Updrafts)
            {
                if (updraft.parent.Spawned && updraft.Active && updraft.parent.GetRoom() == room)
                {
                    boost += updraft.Props.risePower;
                }
            }
            foreach (CompGasExchanger exchanger in GasExchangers)
            {
                if (exchanger.parent.Spawned && exchanger.Active && exchanger.parent.GetRoom() == room)
                {
                    boost += exchanger.Props.transferPower;
                }
            }
            return boost;
        }

        internal float ShaftSinkBoostForRoom(Room room)
        {
            if (room == null)
            {
                return 0f;
            }
            float boost = 0f;
            foreach (CompGasExchanger exchanger in GasExchangers)
            {
                if (exchanger.parent.Spawned && exchanger.Active && exchanger.parent.GetRoom() == room)
                {
                    boost += exchanger.Props.transferPower;
                }
            }
            return boost;
        }

        private bool RoomHasOpenShaftUp(Room room)
        {
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (!(thing is PocketMapExit exit) || thing is Building_StairsDown)
                {
                    continue;
                }
                if (exit.Position.GetRoom(map) != room)
                {
                    continue;
                }
                if (StrataPortalUtility.IsSealedPortal(exit.entrance ?? (Thing)exit))
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        // Draw the gas overlay while the play-settings toggle is on.
        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (!Patch_GasOverlay.ShowGasOverlay || clouds.Count == 0)
            {
                return;
            }
            if (!StrataMapViewUtility.IsColonyMapView() || Find.CurrentMap != map)
            {
                return;
            }
            if (overlayStale || cellDensity == null)
            {
                // Overlay just turned on (or the map was switched to): catch
                // up on the gas that moved while nobody was looking.
                RebuildCellDensity();
                overlayStale = false;
            }
#if RIMWORLD_1_7
            gasTexture ??= new StrataMapTexture(StrataShaders17.GasOverlay, new Color(1f, 1f, 1f, 0.55f));
            if (gasTexture.Available)
            {
                if (gasTextureDirty || !gasTexture.HasTexture)
                {
                    Color32[] pixels = gasTexture.BeginWrite(map);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        pixels[i] = GetCellExtraColor(i);
                    }
                    gasTexture.Upload(map);
                    gasTextureDirty = false;
                }
                gasTexture.Draw(map, AltitudeLayer.MetaOverlays.AltitudeFor(), 1f);
                return;
            }
#endif
            drawer ??= new CellBoolDrawer(this, map.Size.x, map.Size.z, 0.55f);
            drawer.MarkForDraw();
            drawer.CellBoolDrawerUpdate();
        }

        // Room gas mix readout under the cursor while the overlay is on.
        public override void MapComponentOnGUI()
        {
            base.MapComponentOnGUI();
            if (!Patch_GasOverlay.ShowGasOverlay || !StrataMapViewUtility.IsColonyMapView() || Find.CurrentMap != map)
            {
                return;
            }
            if (StrataMod.Settings != null && StrataMod.Settings.gasOverlayRoomLabels)
            {
                IntVec3 cell = UI.MouseCell();
                Room cursorRoom = cell.InBounds(map) && !cell.Fogged(map) ? cell.GetRoom(map) : null;
                GasOverlayUtility.DrawRoomLabelsOnMap(map, this, cursorRoom);
            }
            IntVec3 mouseCell = UI.MouseCell();
            if (!mouseCell.InBounds(map))
            {
                return;
            }
            Room room = mouseCell.Fogged(map) ? null : mouseCell.GetRoom(map);
            GasOverlayUtility.DrawCursorMixReadout(this, room);
        }

        private void ProcessDirectionalVents()
        {
            foreach (CompExhaustVent vent in Vents)
            {
                if (!vent.parent.Spawned || !vent.Active)
                {
                    continue;
                }
                Room intake = vent.IntakeRoom;
                if (intake == null || intake.UsesOutdoorTemperature)
                {
                    continue;
                }
                if (!clouds.TryGetValue(intake.ID, out Cloud cloud))
                {
                    continue;
                }
                float rate = Mathf.Clamp01(vent.Props.ventPower);
                if (rate <= 0f)
                {
                    continue;
                }

                if (SmokeVentUtility.ExhaustOpensIntoDuct(vent.parent, out HashSet<IntVec3> network))
                {
                    if (SmokeVentUtility.DuctNetworkReachesOutdoor(map, network))
                    {
                        Scale(cloud, 1f - rate, map);
                    }
                    else
                    {
                        HashSet<Room> pipeRooms = GasPipeUtility.RoomsOnNetwork(map, network);
                        pipeRooms.Remove(intake);
                        if (pipeRooms.Count > 0)
                        {
                            foreach (StrataGasDef gas in Gases)
                            {
                                float moved = cloud.density[gas.index] * rate;
                                if (moved <= 0f)
                                {
                                    continue;
                                }
                                float perRoom = moved / pipeRooms.Count;
                                cloud.density[gas.index] -= moved;
                                foreach (Room pipeRoom in pipeRooms)
                                {
                                    AddGasToRoom(pipeRoom, gas, perRoom, vent.parent.Position);
                                }
                            }
                        }
                    }
                }
                else
                {
                    Room exhaust = vent.ExhaustRoom;
                    if (exhaust != null && exhaust.UsesOutdoorTemperature)
                    {
                        Scale(cloud, 1f - rate, map);
                    }
                    else if (SmokeVentUtility.CellIsOutdoor(map, SmokeVentUtility.ExhaustCell(vent.parent)))
                    {
                        Scale(cloud, 1f - rate, map);
                    }
                    else if (exhaust != null)
                    {
                        foreach (StrataGasDef gas in Gases)
                        {
                            float moved = cloud.density[gas.index] * rate;
                            if (moved <= 0f)
                            {
                                continue;
                            }
                            cloud.density[gas.index] -= moved;
                            AddGasToRoom(exhaust, gas, moved, vent.parent.Position);
                        }
                    }
                }

                CullOrStore(intake.ID, cloud);
            }
        }

        private void ProcessGasPipeNetworks()
        {
            if (clouds.Count == 0)
            {
                return;
            }
            GasPipeUtility.ForEachNetwork(map, network =>
            {
                HashSet<Room> rooms = GasPipeUtility.RoomsOnNetwork(map, network);
                if (rooms.Count == 0)
                {
                    return;
                }
                if (GasPipeUtility.NetworkReachesOutdoor(map, network))
                {
                    float keep = 1f - GasPipeUtility.PipeOutdoorDrain;
                    foreach (Room room in rooms)
                    {
                        if (!clouds.TryGetValue(room.ID, out Cloud cloud))
                        {
                            continue;
                        }
                        Scale(cloud, keep, map);
                        CullOrStore(room.ID, cloud);
                    }
                }
                if (rooms.Count < 2)
                {
                    return;
                }
                List<Room> roomList = new List<Room>(rooms);
                foreach (StrataGasDef gas in Gases)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int i = 0; i < roomList.Count; i++)
                    {
                        Room room = roomList[i];
                        if (clouds.TryGetValue(room.ID, out Cloud sample))
                        {
                            sum += sample.density[gas.index];
                            count++;
                        }
                    }
                    if (count < 2)
                    {
                        continue;
                    }
                    float average = sum / count;
                    for (int i = 0; i < roomList.Count; i++)
                    {
                        Room room = roomList[i];
                        if (!clouds.TryGetValue(room.ID, out Cloud cloud))
                        {
                            continue;
                        }
                        float delta = (average - cloud.density[gas.index]) * GasPipeUtility.PipeInteriorFlow;
                        if (delta == 0f)
                        {
                            continue;
                        }
                        cloud.density[gas.index] += delta;
                        CullOrStore(room.ID, cloud);
                    }
                }
            });
        }

        private static void Scale(Cloud cloud, float factor, Map map)
        {
            if (map == null)
            {
                factor = Mathf.Clamp01(factor);
                for (int g = 0; g < cloud.density.Length; g++)
                {
                    cloud.density[g] *= factor;
                }
                AtmosphericMix.FinalizeMix(cloud.density, map);
                return;
            }
            AtmosphericMix.ApplyOutdoorVentDrain(cloud.density, map, 1f - Mathf.Clamp01(factor));
        }

        // Move every buoyant gas up an unsealed shaft.
        // Outdoor dump (surface open to sky): pollutants leave; breathable mix
        // is NOT stripped — fresh air replaces vented pollutant volume (AZR-353 /
        // AZR-355). Enclosed upper rooms still receive the rising column.
        internal void TransferGasUp(Room sourceRoom, Room upperRoom, Map upperMap, float rate, IntVec3 sample)
        {
            if (sourceRoom == null || rate <= 0f || !clouds.TryGetValue(sourceRoom.ID, out Cloud cloud))
            {
                return;
            }
            rate = Mathf.Clamp01(rate);
            AtmosphereMapComponent upperAtmosphere = upperMap?.GetComponent<AtmosphereMapComponent>();
            bool upperReceives = upperRoom != null && !upperRoom.UsesOutdoorTemperature && upperAtmosphere != null;
            float ventedPollutant = 0f;
            foreach (StrataGasDef gas in Gases)
            {
                if (!gas.buoyant)
                {
                    continue;
                }
                // Dumping into open sky must not vacuum O₂/N₂ out of the shaft room.
                if (!upperReceives && AtmosphericMix.IsAtmosphericComponent(gas))
                {
                    continue;
                }
                float moved = cloud.density[gas.index] * rate;
                if (moved <= 0f)
                {
                    continue;
                }
                cloud.density[gas.index] -= moved;
                if (upperReceives)
                {
                    upperAtmosphere.AddGasToRoom(upperRoom, gas, moved, sample);
                }
                else if (AtmosphericMix.IsPollutantGas(gas))
                {
                    ventedPollutant += moved;
                }
            }
            if (!upperReceives && ventedPollutant > 0f)
            {
                AtmosphericMix.RefillWithAmbient(cloud.density, map, ventedPollutant);
                AtmosphericMix.IntakeFreshAir(cloud.density, map, Mathf.Clamp01(rate * 0.85f));
            }
            CullOrStore(sourceRoom.ID, cloud);
        }

        // Move every heavy (non-buoyant) gas down an unsealed shaft.
        // Outdoor / missing lower: pollutants leave; atmospheric components stay.
        internal void TransferGasDown(Room sourceRoom, Room lowerRoom, Map lowerMap, float rate, IntVec3 sample)
        {
            if (sourceRoom == null || rate <= 0f || !clouds.TryGetValue(sourceRoom.ID, out Cloud cloud))
            {
                return;
            }
            rate = Mathf.Clamp01(rate);
            AtmosphereMapComponent lowerAtmosphere = lowerMap?.GetComponent<AtmosphereMapComponent>();
            bool lowerReceives = lowerRoom != null && !lowerRoom.UsesOutdoorTemperature && lowerAtmosphere != null;
            float ventedPollutant = 0f;
            foreach (StrataGasDef gas in Gases)
            {
                if (gas.buoyant)
                {
                    continue;
                }
                if (!lowerReceives && AtmosphericMix.IsAtmosphericComponent(gas))
                {
                    continue;
                }
                float moved = cloud.density[gas.index] * rate;
                if (moved <= 0f)
                {
                    continue;
                }
                cloud.density[gas.index] -= moved;
                if (lowerReceives)
                {
                    lowerAtmosphere.AddGasToRoom(lowerRoom, gas, moved, sample);
                }
                else if (AtmosphericMix.IsPollutantGas(gas))
                {
                    ventedPollutant += moved;
                }
            }
            if (!lowerReceives && ventedPollutant > 0f)
            {
                AtmosphericMix.RefillWithAmbient(cloud.density, map, ventedPollutant);
                AtmosphericMix.IntakeFreshAir(cloud.density, map, Mathf.Clamp01(rate * 0.85f));
            }
            CullOrStore(sourceRoom.ID, cloud);
        }

        // Seed breathable O₂ in every enclosed room when an underground map
        // first finalizes (or once after load if a pre-breathing save had none).
        // B1 keeps a weak ambient column via ReplenishAmbientAtmosphere each cycle.
        public void TrySeedBreathableAir()
        {
            if (!BreathingActive() || !StrataMapUtility.IsUnderground(map))
            {
                return;
            }

            if (StrataDepth.IsStarterLevel(map))
            {
                SeedAllEnclosedRoomsWithAmbientMix();
                breathableAirSeeded = true;
                return;
            }

            if (breathableAirSeeded)
            {
                return;
            }

            if (breathableSeedRetryTick < 0)
            {
                breathableSeedRetryTick = Find.TickManager.TicksGame;
            }

            int seeded = SeedAllEnclosedRoomsWithAmbientMix(BreathableSeedRoomsPerTick);
            int roomCount = map.regionGrid.AllRooms.Count;
            if ((seeded > 0 && breathableSeedRoomCursor == 0 && roomCount > 0)
                || Find.TickManager.TicksGame - breathableSeedRetryTick > 1200)
            {
                breathableAirSeeded = true;
            }
        }

        private int SeedAllEnclosedRoomsWithAmbientMix(int maxRooms = int.MaxValue)
        {
            if (StrataGasDefOf.Strata_Oxygen == null)
            {
                return 0;
            }

            IReadOnlyList<Room> rooms = map.regionGrid.AllRooms;
            if (rooms.Count == 0)
            {
                breathableSeedRoomCursor = 0;
                return 0;
            }
            if (breathableSeedRoomCursor >= rooms.Count)
            {
                breathableSeedRoomCursor = 0;
            }

            int count = 0;
            int end = Mathf.Min(rooms.Count, breathableSeedRoomCursor + maxRooms);
            for (int i = breathableSeedRoomCursor; i < end; i++)
            {
                if (i >= rooms.Count)
                {
                    break;
                }
                Room room = rooms[i];
                if (room == null || room.UsesOutdoorTemperature || !TryGetSampleCell(room, out IntVec3 sample))
                {
                    continue;
                }
                AtmosphericMix.ApplyToRoom(this, room, sample, map, strength: 1f);
                count++;
            }
            breathableSeedRoomCursor = end >= rooms.Count ? 0 : end;
            return count;
        }

        private bool NeedsCellDensityRebuild()
        {
            if (clouds.Count > 0)
            {
                return true;
            }
            if (BreathingActive() && StrataMapUtility.IsUnderground(map))
            {
                return !AtmosphereWarmingUp();
            }
            return Emitters.Count > 0;
        }

        private bool NaturalGasesActive()
        {
            return NaturalAirActive(map);
        }

        // Strata's air mix (O₂, CO₂, N₂, Ar) on this map: off with the Natural
        // gases setting, and on maps where Atmosphere Overhaul runs the air.
        public static bool NaturalAirActive(Map map)
        {
            return (StrataMod.Settings == null || StrataMod.Settings.NaturalGasesActive)
                && !StrataAtmosphereOverhaulSoftCompat.OwnsAir(map);
        }

        private bool PollutantGasesActive()
        {
            return StrataMod.Settings == null || StrataMod.Settings.PollutantGasesActive;
        }

        private bool BreathingActive()
        {
            return NaturalGasesActive();
        }

        // Surface, A+, and open underground columns stay topped up toward the
        // depth-adjusted atmospheric mix; sealed deep rooms rely on ventilation.
        private void ReplenishAmbientAtmosphere()
        {
            if (!BreathingActive())
            {
                return;
            }
            bool forceEnclosed = AtmosphericMix.ForcesAmbientInEnclosedRooms(map);
            float rate = AtmosphericMix.NaturalReplenishRate(map);
            if (!forceEnclosed && rate <= 0f)
            {
                return;
            }

            if (!StrataMapUtility.IsUnderground(map))
            {
                foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
                {
                    if (thing is not Building_StairsDown stairsDown || !stairsDown.Spawned)
                    {
                        continue;
                    }
                    Room room = stairsDown.Position.GetRoom(map);
                    if (room == null || !TryGetSampleCell(room, out IntVec3 stairSample))
                    {
                        continue;
                    }
                    AtmosphericMix.ApplyToRoom(this, room, stairSample, map, rate);
                }
            }

            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room == null || !TryGetSampleCell(room, out IntVec3 sample))
                {
                    continue;
                }
                AtmosphericMix.MigrateLegacyRoomMix(this, room, sample, map);
                if (forceEnclosed && !room.UsesOutdoorTemperature)
                {
                    AtmosphericMix.ApplyToRoom(this, room, sample, map, strength: 1f);
                    continue;
                }
                if (room.UsesOutdoorTemperature && StrataMapUtility.IsUnderground(map))
                {
                    AtmosphericMix.ApplyToRoom(this, room, sample, map, rate);
                    continue;
                }
                if (!forceEnclosed && !room.UsesOutdoorTemperature && rate > 0f
                    && StrataMapUtility.IsUnderground(map))
                {
                    AtmosphericMix.ApplyToRoom(this, room, sample, map, rate);
                }
            }
        }

        // Room-volume breathing: B1+ sealed rooms only (surface/A+ ambient-locked).
        private void ProcessRoomBreathingAndPlants()
        {
            if (!BreathingActive() || ActiveAirGrid != null)
            {
                // The per-cell grid does breathing and plants itself.
                return;
            }
            if (AtmosphericMix.ForcesAmbientInEnclosedRooms(map))
            {
                return;
            }
            if (!StrataMapUtility.IsUnderground(map) || StrataMapUtility.IsUpperLevel(map))
            {
                return;
            }

            StrataGasDef oxygen = StrataGasDefOf.Strata_Oxygen;
            StrataGasDef co2 = StrataGasDefOf.Strata_CarbonDioxide;
            if (oxygen == null || co2 == null)
            {
                return;
            }

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.RaceProps == null || pawn.Dead || !pawn.Spawned)
                {
                    continue;
                }
                if (!StrataPawnUtility.IsPlantBreather(pawn)
                    && (!pawn.RaceProps.IsFlesh || !StrataLevelPerfUtility.ShouldAffectAnimalGasHarm(pawn, map)))
                {
                    continue;
                }
                Room room = pawn.GetRoom();
                if (!AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room))
                {
                    continue;
                }
                float bodyScale = pawn.BodySize * MetabolismVolumeScale(room);
                if (StrataPawnUtility.IsPlantBreather(pawn))
                {
                    ConsumeGasFromRoom(room, co2, PlantCo2PerCycle * bodyScale);
                    AddGasToRoom(room, oxygen, PlantO2PerCycle * bodyScale, pawn.Position, bypassCap: true);
                    continue;
                }
                float o2Need = OxygenPerBreath * bodyScale;
                float co2Out = CarbonDioxidePerBreath * bodyScale;
                ConsumeGasFromRoom(room, oxygen, o2Need);
                AddGasToRoom(room, co2, co2Out, pawn.Position);
            }

            List<Thing> plants = map.listerThings.ThingsInGroup(ThingRequestGroup.Plant);
            if (plants == null || plants.Count == 0)
            {
                return;
            }
            int batch = StrataLevelPerfUtility.BreathPlantsPerBatch(map);
            int end = Mathf.Min(plants.Count, plantBatchCursor + batch);
            for (int i = plantBatchCursor; i < end; i++)
            {
                if (plants[i] is not Plant plant || !plant.Spawned || plant.Destroyed || plant.def?.plant == null)
                {
                    continue;
                }
                if (plant.LifeStage == PlantLifeStage.Sowing || plant.Growth < MinPlantGrowth)
                {
                    continue;
                }
                Room room = plant.GetRoom();
                if (!AtmosphereVolumeUtility.AllowsBreathMetabolism(map, room))
                {
                    continue;
                }
                float scale = plant.Growth * MetabolismVolumeScale(room);
                ConsumeGasFromRoom(room, co2, PlantCo2PerCycle * scale);
                AddGasToRoom(room, oxygen, PlantO2PerCycle * scale, plant.Position, bypassCap: true);
            }
            plantBatchCursor = end >= plants.Count ? 0 : end;
        }

        private void ProcessAnimalMethane()
        {
            if (!PollutantGasesActive())
            {
                return;
            }
            StrataGasDef methane = StrataGasDefOf.Strata_Methane;
            if (methane == null)
            {
                return;
            }
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            if (pawns.Count == 0)
            {
                return;
            }
            int batch = StrataLevelPerfUtility.LiteAtmosphereOnMap(map) ? 8 : 16;
            int end = Mathf.Min(pawns.Count, animalMethaneCursor + batch);
            for (int i = animalMethaneCursor; i < end; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.RaceProps == null || !pawn.RaceProps.Animal || pawn.Dead || !pawn.Spawned)
                {
                    continue;
                }
                if ((pawn.thingIDNumber + Find.TickManager.TicksGame) % 5 != 0)
                {
                    continue;
                }
                Room room = pawn.GetRoom();
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                float rate = MethanePerAnimalCycle * pawn.BodySize * MetabolismVolumeScale(room);
                if (IsMethaneHeavyAnimal(pawn))
                {
                    rate *= CowMethaneMultiplier;
                }
                AddGasToRoom(room, methane, rate, pawn.Position);
            }
            animalMethaneCursor = end >= pawns.Count ? 0 : end;
        }

        // Gravship life-support decks keep the flat per-body rate their tanks
        // and reclaimers are balanced against.
        private float MetabolismVolumeScale(Room room)
        {
            if (room == null || StrataGravshipLifeSupport.IsLifeSupportDeck(map))
            {
                return 1f;
            }
            return Mathf.Min(1f, MetabolismReferenceRoomCells / Mathf.Max(room.CellCount, 1));
        }

        private static bool IsMethaneHeavyAnimal(Pawn pawn)
        {
            if (pawn?.def == null)
            {
                return false;
            }
            string name = pawn.def.defName;
            return name == "Cow" || name == "Boomalope" || name.Contains("Cow");
        }

        private static bool TryGetSampleCell(Room room, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (room == null || room.RegionCount <= 0)
            {
                return false;
            }
            Region region = room.FirstRegion;
            if (region == null)
            {
                return false;
            }
            cell = region.AnyCell;
            return cell.IsValid;
        }

        private void ProcessOxygenDisplacement()
        {
            if (!NaturalGasesActive() || !PollutantGasesActive() || clouds.Count == 0
                || ActiveAirGrid != null
                || StrataGasDefOf.Strata_Oxygen == null
                || AtmosphericMix.ForcesAmbientInEnclosedRooms(map))
            {
                return;
            }
            foreach (int id in SnapshotCloudKeys())
            {
                if (!clouds.TryGetValue(id, out Cloud c))
                {
                    continue;
                }
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                float displace = 0f;
                foreach (StrataGasDef gas in Gases)
                {
                    if (gas.displacesOxygen <= 0f)
                    {
                        continue;
                    }
                    float density = c.density[gas.index];
                    if (density >= gas.harmThreshold * 0.5f)
                    {
                        displace += gas.displacesOxygen * density;
                    }
                }
                if (displace > 0f)
                {
                    ConsumeGasFromRoom(room, StrataGasDefOf.Strata_Oxygen, displace);
                }
            }
        }

        private void ProcessGeyserSteam()
        {
            if (!PollutantGasesActive() || StrataGasDefOf.Strata_Steam == null || !StrataMapUtility.IsUnderground(map))
            {
                return;
            }
            List<Thing> geysers = map.listerThings.ThingsOfDef(ThingDefOf.SteamGeyser);
            if (geysers == null || geysers.Count == 0)
            {
                return;
            }
            for (int i = 0; i < geysers.Count; i++)
            {
                Thing geyser = geysers[i];
                Room room = geyser.GetRoom();
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                AddGasToRoom(room, StrataGasDefOf.Strata_Steam, 0.012f / Mathf.Max(room.CellCount, 1),
                    geyser.Position);
            }
        }

        private void ProcessScrubbers()
        {
            if (Scrubbers.Count == 0)
            {
                return;
            }
            foreach (CompGasScrubber scrubber in Scrubbers)
            {
                if (!scrubber.parent.Spawned || !scrubber.Active)
                {
                    continue;
                }
                Room room = scrubber.parent.GetRoom();
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                StrataGasDef gas = scrubber.GasDef;
                if (gas == null)
                {
                    continue;
                }
                ConsumeGasFromRoom(room, gas, scrubber.Props.scrubPerCycle);
                if (scrubber.Props.restoreOxygenPerCycle > 0f && StrataGasDefOf.Strata_Oxygen != null)
                {
                    AddGasToRoom(room, StrataGasDefOf.Strata_Oxygen, scrubber.Props.restoreOxygenPerCycle,
                        scrubber.parent.Position, bypassCap: true);
                }
            }
        }

        private void ConsumeGasFromRoom(Room room, StrataGasDef gas, float amount)
        {
            StrataAirGrid grid = ActiveAirGrid;
            int gridIdx = GridGasIndex(gas);
            if (grid != null && gridIdx >= 0)
            {
                if (room != null && amount > 0f)
                {
                    grid.AddRoom(room, gridIdx, -amount);
                }
                return;
            }
            if (room == null || gas == null || amount <= 0f || !clouds.TryGetValue(room.ID, out Cloud cloud))
            {
                return;
            }
            AtmosphericMix.ConsumeGas(cloud.density, gas, amount, map);
            CullOrStore(room.ID, cloud);
        }

        internal void ConsumeGasFromRoomPublic(Room room, StrataGasDef gas, float amount)
        {
            ConsumeGasFromRoom(room, gas, amount);
        }

        internal void AddGasToRoomPublic(Room room, StrataGasDef gas, float amount, IntVec3 sample)
        {
            AddGasToRoom(room, gas, amount, sample);
        }

        internal void AddGasToRoomPublic(Room room, StrataGasDef gas, float amount, IntVec3 sample, bool bypassCap)
        {
            AddGasToRoom(room, gas, amount, sample, bypassCap);
        }

        private bool CellHasSealedGasAirlock(IntVec3 cell)
        {
            Building building = cell.GetEdifice(map);
            CompGasAirlock seal = building?.GetComp<CompGasAirlock>();
            return seal != null && seal.IsSealed;
        }

        private void AddGasToRoom(Room room, StrataGasDef gas, float amount, IntVec3 sample, bool bypassCap = false)
        {
            if (room == null || gas == null || amount <= 0f)
            {
                return;
            }
            if (AtmosphericMix.IsAtmosphericComponent(gas) && !NaturalGasesActive())
            {
                return;
            }
            if (AtmosphericMix.IsPollutantGas(gas) && !PollutantGasesActive())
            {
                return;
            }
            StrataAirGrid grid = ActiveAirGrid;
            int gridIdx = GridGasIndex(gas);
            if (grid != null && gridIdx >= 0)
            {
                // Room-model rates are a share of a reference room: put the
                // same amount of air into the cells around the source.
                IntVec3 at = sample.IsValid && sample.InBounds(map) ? sample : (TryGetSampleCell(room, out IntVec3 s) ? s : IntVec3.Invalid);
                if (at.IsValid)
                {
                    grid.AddSpread(at, gridIdx, amount * MetabolismReferenceRoomCells);
                }
                return;
            }
            // The sample cell must sit INSIDE the room: it is how the cloud
            // resolves its room each cycle and where the overlay paints.
            // Callers often pass a door or vent cell, which belongs to its own
            // one-cell room and would make the gas invisible.
            if (!sample.IsValid || !sample.InBounds(map) || sample.GetRoom(map) != room)
            {
                if (!TryGetSampleCell(room, out sample))
                {
                    return;
                }
            }
            if (!clouds.TryGetValue(room.ID, out Cloud c))
            {
                c = new Cloud
                {
                    density = new float[DefDatabase<StrataGasDef>.DefCount],
                    cells = Mathf.Max(room.CellCount, 1),
                };
                clouds[room.ID] = c;
            }
            // Inflows respect the ventilation guarantee (smoke fraction cap);
            // pressurized bursts (breached pockets, incidents) do not.
            float maxFraction = bypassCap ? 1f
                : RoomIsProperlyVentilated(room) ? VentilatedCap
                : 1f;
            AtmosphericMix.InjectGas(c.density, gas, amount, map, maxFraction, bypassCap);
            ClampCloudDensities(c);
            c.sample = sample;
            CullOrStore(room.ID, c);
        }

        private float ClampGasDensity(StrataGasDef gas, float density)
        {
            if (density <= 0f)
            {
                return 0f;
            }
            float max = gas == StrataGasDefOf.Strata_DeepGas ? MaxDeepGasDensity : MaxNormalDensity;
            return Mathf.Min(density, max);
        }

        private void ClampCloudDensities(Cloud cloud)
        {
            List<StrataGasDef> gases = Gases;
            for (int i = 0; i < gases.Count; i++)
            {
                StrataGasDef gas = gases[i];
                cloud.density[gas.index] = ClampGasDensity(gas, cloud.density[gas.index]);
            }
            AtmosphericMix.FinalizeMix(cloud.density, map);
        }

        private void CullOrStore(int id, Cloud cloud)
        {
            ClampCloudDensities(cloud);
            bool anyLeft = false;
            for (int g = 0; g < cloud.density.Length; g++)
            {
                if (cloud.density[g] < CullThreshold)
                {
                    cloud.density[g] = 0f;
                }
                else
                {
                    anyLeft = true;
                }
            }
            if (!anyLeft)
            {
                clouds.Remove(id);
            }
            else
            {
                clouds[id] = cloud;
            }
        }

        // A room full of flammable gas explodes the moment it holds an open
        // flame: raw fires, lit torches and campfires, and any actively
        // burning smoke emitter (a running wood generator is an open firebox).
        private void CheckIgnition()
        {
            if (!PollutantGasesActive())
            {
                return;
            }
            FlammableRiskCells.Clear();
            if (clouds.Count == 0)
            {
                return;
            }
            foreach (int id in SnapshotCloudKeys())
            {
                if (!clouds.TryGetValue(id, out Cloud c))
                {
                    continue;
                }
                float flammableTotal = 0f;
                float lowestIgnition = float.MaxValue;
                foreach (StrataGasDef gas in Gases)
                {
                    if (gas.flammable && c.density[gas.index] > 0.01f)
                    {
                        flammableTotal += c.density[gas.index];
                        lowestIgnition = Mathf.Min(lowestIgnition, gas.ignitionDensity);
                    }
                }
                if (flammableTotal < lowestIgnition * 0.5f)
                {
                    continue;
                }
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null)
                {
                    continue;
                }
                Thing flame = FindOpenFlame(room);
                if (flame == null)
                {
                    continue;
                }
                if (flammableTotal < lowestIgnition)
                {
                    // Gas is pooling around an open flame but hasn't reached
                    // ignition density yet - warn.
                    FlammableRiskCells.Add(c.sample);
                    continue;
                }
                Ignite(room, c, flame, flammableTotal);
            }
        }

        public static Thing FindOpenFlame(Room room)
        {
            if (room == null)
            {
                return null;
            }
            foreach (Thing thing in room.ContainedAndAdjacentThings)
            {
                if (thing == null || !thing.Spawned || thing.GetRoom() != room)
                {
                    continue;
                }
                if (IsIgnitionSource(thing))
                {
                    return thing;
                }
            }
            return null;
        }

        // Open flame or fuel-burning combustion — not gas vents, pumps, or scrubbers.
        public static bool IsIgnitionSource(Thing thing)
        {
            if (thing is Fire)
            {
                return true;
            }
            if (thing is not ThingWithComps twc)
            {
                return false;
            }
            if (twc.GetComp<CompDeepGasVent>() != null)
            {
                return false;
            }
            CompExhaust exhaust = twc.GetComp<CompExhaust>();
            if (exhaust != null && exhaust.Active)
            {
                if (exhaust.Props.emitWhenPowered)
                {
                    return false;
                }
                StrataGasDef gas = exhaust.GasDef;
                if (gas != null && gas != StrataGasDefOf.Strata_Smoke)
                {
                    return false;
                }
                CompPowerTrader power = twc.GetComp<CompPowerTrader>();
                if (power != null && power.PowerOn && power.PowerOutput > 0f)
                {
                    return true;
                }
                CompRefuelable refuel = twc.GetComp<CompRefuelable>();
                if (refuel != null && refuel.HasFuel)
                {
                    return true;
                }
                return false;
            }
            if (twc.GetComp<CompFireOverlay>() != null
                && twc.GetComp<CompRefuelable>()?.HasFuel != false
                && twc.GetComp<CompFlickable>()?.SwitchIsOn != false)
            {
                return true;
            }
            return false;
        }

        private void Ignite(Room room, Cloud cloud, Thing flame, float flammableTotal)
        {
            float radius = Mathf.Clamp(1.9f + flammableTotal * 2.2f, 2.4f, 8.5f);
            GenExplosion.DoExplosion(flame.Position, map, radius, DamageDefOf.Flame, flame);
            // Big rooms catch scattered secondary fires beyond the blast.
            int fires = Mathf.Min(Mathf.RoundToInt(flammableTotal * room.CellCount * 0.05f), 10);
            for (int i = 0; i < fires; i++)
            {
                IntVec3 cell = room.Cells.RandomElement();
                if (cell.InBounds(map))
                {
                    FireUtility.TryStartFireIn(cell, map, Rand.Range(0.3f, 0.8f), flame);
                }
            }
            foreach (StrataGasDef gas in Gases)
            {
                if (gas.flammable)
                {
                    cloud.density[gas.index] = 0f;
                }
            }
            // After a burn, the room fills with black damp — oxygen-poor residue.
            if (StrataGasDefOf.Strata_BlackDamp != null)
            {
                float residue = Mathf.Clamp(flammableTotal * 0.55f, 0.2f, 0.85f);
                cloud.density[StrataGasDefOf.Strata_BlackDamp.index] =
                    Mathf.Max(cloud.density[StrataGasDefOf.Strata_BlackDamp.index], residue);
                if (StrataGasDefOf.Strata_Oxygen != null)
                {
                    cloud.density[StrataGasDefOf.Strata_Oxygen.index] *= 0.35f;
                }
            }
            Find.LetterStack.ReceiveLetter("Strata_GasIgnitionLetterTitle".Translate(),
                "Strata_GasIgnitionLetterText".Translate(flame.LabelShort),
                LetterDefOf.NegativeEvent, new TargetInfo(flame.Position, map));
        }

        private void ClearCellDensity()
        {
            if (cellDensity == null)
            {
                return;
            }
            for (int g = 0; g < cellDensity.Length; g++)
            {
                if (cellDensity[g] != null)
                {
                    System.Array.Clear(cellDensity[g], 0, cellDensity[g].Length);
                }
            }
        }

        private void RebuildCellDensity()
        {
            cellDensity ??= new float[DefDatabase<StrataGasDef>.DefCount][];
            ClearCellDensity();
            int cellCount = map.cellIndices.NumGridCells;

            StrataAirGrid grid = ActiveAirGrid;
            if (StrataOffThreadDensity.OffThreadEnabled && grid == null)
            {
                RebuildCellDensityOffThread(cellCount);
            }
            else
            {
                RebuildCellDensitySync();
                if (grid != null)
                {
                    FillGridPlanes(grid);
                }
                overlayColorCache = null;
            }
            drawer?.SetDirty();
#if RIMWORLD_1_7
            gasTextureDirty = true;
#endif
        }

        private void RebuildCellDensitySync()
        {
            foreach (Cloud c in clouds.Values)
            {
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                foreach (StrataGasDef gas in Gases)
                {
                    float d = c.density[gas.index];
                    if (d <= 0f)
                    {
                        continue;
                    }
                    cellDensity[gas.index] ??= new float[map.cellIndices.NumGridCells];
                    float[] plane = cellDensity[gas.index];
                    foreach (IntVec3 cell in room.Cells)
                    {
                        if (cell.InBounds(map) && !cell.Fogged(map))
                        {
                            plane[map.cellIndices.CellToIndex(cell)] = d;
                        }
                    }
                }
            }
        }

        // Per-cell O₂ and CO₂ straight from the grid, over the room values.
        private void FillGridPlanes(StrataAirGrid grid)
        {
            int count = map.cellIndices.NumGridCells;
            float[] o2 = cellDensity[StrataGasDefOf.Strata_Oxygen.index] ??= new float[count];
            float[] co2 = cellDensity[StrataGasDefOf.Strata_CarbonDioxide.index] ??= new float[count];
            for (int i = 0; i < count; i++)
            {
                if (grid.PassAt(i) <= 0f || map.fogGrid.IsFogged(i))
                {
                    o2[i] = 0f;
                    co2[i] = 0f;
                    continue;
                }
                o2[i] = grid.At(i, StrataAirGrid.O2);
                co2[i] = grid.At(i, StrataAirGrid.CO2);
            }
        }

        // A2/A3: snapshot room cells + fog on main; Parallel.For fill + color bake.
        private void RebuildCellDensityOffThread(int cellCount)
        {
            var fills = new List<StrataOffThreadDensity.RoomDensityFill>();
            var fogged = new bool[cellCount];
            foreach (IntVec3 cell in map.AllCells)
            {
                if (!cell.InBounds(map) || cell.Fogged(map))
                {
                    int idx = map.cellIndices.CellToIndex(cell);
                    if (idx >= 0 && idx < fogged.Length)
                    {
                        fogged[idx] = true;
                    }
                }
            }

            foreach (Cloud c in clouds.Values)
            {
                Room room = c.sample.IsValid && c.sample.InBounds(map) ? c.sample.GetRoom(map) : null;
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                var cellList = new List<int>();
                foreach (IntVec3 cell in room.Cells)
                {
                    if (cell.InBounds(map))
                    {
                        cellList.Add(map.cellIndices.CellToIndex(cell));
                    }
                }
                if (cellList.Count == 0)
                {
                    continue;
                }
                int[] cellIndices = cellList.ToArray();
                foreach (StrataGasDef gas in Gases)
                {
                    float d = c.density[gas.index];
                    if (d <= 0f)
                    {
                        continue;
                    }
                    cellDensity[gas.index] ??= new float[cellCount];
                    fills.Add(new StrataOffThreadDensity.RoomDensityFill
                    {
                        gasIndex = gas.index,
                        density = d,
                        cellIndices = cellIndices,
                    });
                }
            }

            StrataOffThreadDensity.FillPlanesParallel(
                cellDensity,
                fills,
                fogged);

            StrataOffThreadDensity.GasOverlayMeta[] gasMeta = StrataOffThreadDensity.SnapshotGasMeta(map);
            overlayColorCache = StrataOffThreadDensity.BakeOverlayColorsParallel(
                cellDensity, gasMeta, cellCount);
        }

        private void AffectPawns()
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            List<StrataGasDef> gases = Gases;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.RaceProps == null || !pawn.RaceProps.IsFlesh || pawn.Dead)
                {
                    continue;
                }
                if (StrataCagedBirdRegistry.IsContained(pawn))
                {
                    continue;
                }
                if (!StrataLevelPerfUtility.ShouldAffectAnimalGasHarm(pawn, map))
                {
                    continue;
                }
                Room room = pawn.GetRoom();
                if (room != null && room.UsesOutdoorTemperature)
                {
                    // Open air is always breathable; clear hypoxia / CO₂ buildup.
                    for (int g = 0; g < gases.Count; g++)
                    {
                        StrataGasDef gas = gases[g];
                        if (gas.harmHediff == null)
                        {
                            continue;
                        }
                        Hediff outdoor = pawn.health.hediffSet.GetFirstHediffOfDef(gas.harmHediff);
                        if (outdoor != null)
                        {
                            outdoor.Severity -= gas.severityDecay * 2f;
                            if (outdoor.Severity <= 0f)
                            {
                                pawn.health.RemoveHediff(outdoor);
                            }
                        }
                    }
                    continue;
                }
                for (int g = 0; g < gases.Count; g++)
                {
                    StrataGasDef gas = gases[g];
                    if (gas.harmHediff == null)
                    {
                        continue;
                    }
                    if (!NaturalGasesActive()
                        && (gas.harmWhenBelow
                            || gas == StrataGasDefOf.Strata_Oxygen
                            || gas == StrataGasDefOf.Strata_CarbonDioxide))
                    {
                        continue;
                    }
                    if (!PollutantGasesActive() && AtmosphericMix.IsPollutantGas(gas))
                    {
                        continue;
                    }
                    float density;
                    if (gas == StrataGasDefOf.Strata_Oxygen)
                    {
                        float ambient = AmbientBreathDensityFor(pawn, room, gas);
                        StrataAirGear.Notify_Breathed(pawn, ambient);
                        density = StrataAirGear.Breath(pawn, ambient);
                    }
                    else
                    {
                        density = BreathDensityFor(pawn, room, gas);
                    }
                    float threshold = HarmThreshold(gas);
                    Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(gas.harmHediff);
                    if (gas.harmWhenBelow)
                    {
                        if (gas == StrataGasDefOf.Strata_Oxygen)
                        {
                            UpdateShortOfBreath(pawn, density);
                        }
                        float exposure = density < threshold ? StrataAirHooks.Exposure(pawn, gas) : 0f;
                        if (exposure > 0f)
                        {
                            hediff ??= pawn.health.GetOrAddHediff(gas.harmHediff);
                            hediff.Severity += (threshold - density) * gas.severityGain * exposure;
                        }
                        else if (hediff != null)
                        {
                            hediff.Severity -= gas.severityDecay;
                            if (hediff.Severity <= 0f)
                            {
                                pawn.health.RemoveHediff(hediff);
                            }
                        }
                        continue;
                    }
                    if (density > threshold)
                    {
                        if (!PollutantGasesActive())
                        {
                            continue;
                        }
                        float scale = gas == StrataGasDefOf.Strata_Smoke
                            ? StrataMod.Settings?.smokeSeverityScale ?? 1f
                            : 1f;
                        // Gas mask for foul gases, vac suit for CO₂.
                        scale *= StrataAirHooks.Exposure(pawn, gas);
                        if (scale <= 0f)
                        {
                            if (hediff != null)
                            {
                                hediff.Severity -= gas.severityDecay;
                                if (hediff.Severity <= 0f)
                                {
                                    pawn.health.RemoveHediff(hediff);
                                }
                            }
                            continue;
                        }
                        hediff ??= pawn.health.GetOrAddHediff(gas.harmHediff);
                        hediff.Severity += (density - gas.harmThreshold) * gas.severityGain * scale;
                    }
                    else if (hediff != null)
                    {
                        hediff.Severity -= gas.severityDecay;
                        if (hediff.Severity <= 0f)
                        {
                            pawn.health.RemoveHediff(hediff);
                        }
                    }
                }
            }
        }

        private void ThrowMotes()
        {
            foreach (Cloud c in clouds.Values)
            {
                if (!c.sample.InBounds(map) || c.sample.Fogged(map))
                {
                    continue;
                }
                foreach (StrataGasDef gas in Gases)
                {
                    if (!gas.throwsMotes || c.density[gas.index] <= gas.moteThreshold)
                    {
                        continue;
                    }
                    float density = c.density[gas.index];
                    Room room = c.sample.GetRoom(map);
                    // Denser gas: more, bigger puffs scattered across the room.
                    int puffs = Mathf.Clamp(Mathf.RoundToInt(density * 4f), 1, 5);
                    for (int i = 0; i < puffs; i++)
                    {
                        IntVec3 cell = room != null && room.CellCount > 1 ? room.Cells.RandomElement() : c.sample;
                        if (cell.InBounds(map) && !cell.Fogged(map) && Rand.Value < 0.6f)
                        {
                            FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1f + density * 2f);
                        }
                    }
                }
            }
        }

        // One saved cloud: a sample cell plus the gases in it. Room IDs are
        // not stable across loads, so clouds re-anchor to whatever room the
        // sample cell resolves to on the first cycle after loading.
        private class CloudSaveData : IExposable
        {
            private IntVec3 sample;
            private List<string> gasDefs;
            private List<float> amounts;

            public static CloudSaveData From(Cloud cloud)
            {
                var data = new CloudSaveData
                {
                    sample = cloud.sample,
                    gasDefs = new List<string>(),
                    amounts = new List<float>(),
                };
                foreach (StrataGasDef gas in Gases)
                {
                    if (cloud.density[gas.index] > 0f)
                    {
                        data.gasDefs.Add(gas.defName);
                        data.amounts.Add(cloud.density[gas.index]);
                    }
                }
                return data;
            }

            public void Restore(AtmosphereMapComponent atmosphere)
            {
                if (gasDefs == null || amounts == null)
                {
                    return;
                }
                Room room = sample.IsValid && sample.InBounds(atmosphere.map)
                    ? sample.GetRoom(atmosphere.map)
                    : null;
                if (room == null)
                {
                    return;
                }
                for (int i = 0; i < gasDefs.Count && i < amounts.Count; i++)
                {
                    StrataGasDef gas = DefDatabase<StrataGasDef>.GetNamedSilentFail(gasDefs[i]);
                    if (gas != null)
                    {
                        atmosphere.AddGasToRoom(room, gas, amounts[i], sample, bypassCap: true);
                    }
                }
            }

            public void ExposeData()
            {
                Scribe_Values.Look(ref sample, "sample");
                Scribe_Collections.Look(ref gasDefs, "gases", LookMode.Value);
                Scribe_Collections.Look(ref amounts, "amounts", LookMode.Value);
            }
        }
    }

    // Save-compat: maps saved before the atmosphere generalization carry a
    // component of this class; loading it as a subclass keeps those saves
    // clean while GetComponent<AtmosphereMapComponent>() finds it.
    public class SmokeMapComponent : AtmosphereMapComponent
    {
        public SmokeMapComponent(Map map) : base(map)
        {
        }
    }
}
