using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Pressure and oxygen-excess illnesses on the per-cell grid, read from the
    // pawn's own room every 60 ticks. Lines and rates follow Atmosphere
    // Overhaul's defaults for a human (pressure as a share of normal air,
    // 1 = 1013 hPa):
    //   - Ebullism below 63 hPa; high-pressure sickness above 3000 hPa.
    //   - Decompression sickness when pressure falls to under 1/1.6 of what
    //     the body is used to; barotrauma when it rises past 1.6 times.
    //   - Oxygen toxicity above 500 hPa of O₂.
    // The body gets used to its pressure with a half-life of 12 hours.
    // Vac suits (VacuumResistance) protect from all but oxygen toxicity.
    internal static class StrataAirPressureHarm
    {
        private const float NormalHpa = 1013.25f;
        private const float EbullismBelow = 63f / NormalHpa;
        private const float HighPressureAbove = 3000f / NormalHpa;
        private const float ChangeTolerance = 1.6f;
        private const float OxygenToxicHpa = 500f;
        private const float AdaptHalfLifeTicks = 12f * 2500f;

        private struct Rates
        {
            public float perExcess;
            public float exponent;
            public float minGain;
            public float recFrac;
            public float recMin;
            public float recMax;
        }

        private static readonly Rates Ebullism = new Rates { perExcess = 0.03f, exponent = 1f, minGain = 0.001f, recFrac = 0.05f, recMin = 0.003f, recMax = 0.02f };
        private static readonly Rates HighPressure = new Rates { perExcess = 0.004f, exponent = 1f, minGain = 0.0005f, recFrac = 0.1f, recMin = 0.01f, recMax = 0.05f };
        private static readonly Rates Decompression = new Rates { perExcess = 0.004f, exponent = 1f, minGain = 0.0005f, recFrac = 0.027f, recMin = 0.0015f, recMax = 0.01f };
        private static readonly Rates Barotrauma = new Rates { perExcess = 0.004f, exponent = 1f, minGain = 0.0005f, recFrac = 0.027f, recMin = 0.0015f, recMax = 0.015f };
        private static readonly Rates OxygenToxicity = new Rates { perExcess = 0.0007f, exponent = 1f, minGain = 0.0001f, recFrac = 0.01f, recMin = 0.0005f, recMax = 0.005f };

        internal static void Tick(Map map, StrataAirGrid grid, int intervalTicks)
        {
            float adaptStep = 1f - Mathf.Pow(0.5f, intervalTicks / AdaptHalfLifeTicks);
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.Dead || pawn.RaceProps == null || !pawn.RaceProps.IsFlesh || !pawn.Spawned)
                {
                    continue;
                }
                float pressure = grid.Pressure.At(pawn.Position);
                float o2Hpa = grid.At(pawn.Position, StrataAirGrid.O2) * pressure * NormalHpa;
                float suit = Mathf.Clamp01(1f - pawn.GetStatValue(StatDefOf.VacuumResistance, applyPostProcess: true, cacheStaleAfterTicks: 250));

                Hediff adaptation = pawn.health.hediffSet.GetFirstHediffOfDef(StrataPressureDefOf.Strata_PressureAdaptation);
                float adapted = adaptation?.Severity ?? pressure;

                float ebullism = pressure < EbullismBelow ? (EbullismBelow - pressure) / EbullismBelow : 0f;
                float high = pressure > HighPressureAbove ? (pressure - HighPressureAbove) / HighPressureAbove : 0f;
                float down = ChangeExcess(adapted, pressure);
                float up = ChangeExcess(pressure, adapted);
                float toxic = o2Hpa > OxygenToxicHpa ? (o2Hpa - OxygenToxicHpa) / OxygenToxicHpa : 0f;

                Apply(pawn, StrataPressureDefOf.Strata_Ebullism, ebullism * suit, Ebullism);
                Apply(pawn, StrataPressureDefOf.Strata_HighPressureSickness, high * suit, HighPressure);
                Apply(pawn, StrataPressureDefOf.Strata_DecompressionSickness, down * suit, Decompression);
                Apply(pawn, StrataPressureDefOf.Strata_Barotrauma, up * suit, Barotrauma);
                Apply(pawn, StrataPressureDefOf.Strata_OxygenToxicity, toxic, OxygenToxicity);

                // Kept a little above 0 so the record survives vacuum.
                float next = Mathf.Max(0.01f, adapted + (pressure - adapted) * adaptStep);
                if (adaptation == null)
                {
                    adaptation = pawn.health.AddHediff(StrataPressureDefOf.Strata_PressureAdaptation);
                }
                adaptation.Severity = next;
            }
        }

        // How far a fall from `from` to `to` goes past the 1.6x tolerance.
        private static float ChangeExcess(float from, float to)
        {
            if (to <= 0.0001f)
            {
                to = 0.0001f;
            }
            float ratio = from / to;
            if (ratio <= ChangeTolerance)
            {
                return 0f;
            }
            float lnTol = Mathf.Log(ChangeTolerance);
            return (Mathf.Log(ratio) - lnTol) / lnTol;
        }

        private static void Apply(Pawn pawn, HediffDef def, float excess, Rates r)
        {
            if (def == null)
            {
                return;
            }
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (excess > 0f)
            {
                float gain = Mathf.Max(r.minGain, r.perExcess * Mathf.Pow(excess, r.exponent));
                hediff ??= pawn.health.AddHediff(def);
                hediff.Severity += gain;
                return;
            }
            if (hediff == null)
            {
                return;
            }
            float recover = Mathf.Clamp(hediff.Severity * r.recFrac, r.recMin, r.recMax);
            hediff.Severity -= recover;
            if (hediff.Severity <= 0.001f)
            {
                pawn.health.RemoveHediff(hediff);
            }
        }
    }

    // Holds the pressure the body is used to, as its severity. Never shown.
    public class Hediff_StrataPressureAdaptation : HediffWithComps
    {
        public override bool Visible => false;
    }

    [DefOf]
    public static class StrataPressureDefOf
    {
        public static HediffDef Strata_Ebullism;
        public static HediffDef Strata_HighPressureSickness;
        public static HediffDef Strata_DecompressionSickness;
        public static HediffDef Strata_Barotrauma;
        public static HediffDef Strata_OxygenToxicity;
        public static HediffDef Strata_BlastInjury;
        public static HediffDef Strata_Tinnitus;
        public static HediffDef Strata_PressureAdaptation;
        public static HediffDef Strata_BottledOxygen;
        public static ThingDef Strata_OxygenCan;

        static StrataPressureDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(StrataPressureDefOf));
        }
    }

    // An explosion on a per-cell grid map: a pressure wave hurts pawns near
    // it (blast injury, ringing ears), the blast burns a third of the O₂ in
    // its radius and gives off CO₂, and it pushes a puff of gas into the room.
    [HarmonyPatch(typeof(Explosion), nameof(Explosion.StartExplosion))]
    public static class Patch_Explosion_StartExplosion_Air
    {
        private const float WaveReach = 2.5f;
        private const float BlastSeverity = 0.25f;
        private const float TinnitusChance = 0.6f;
        private const float GasPerRadiusSquared = 0.2f;

        // Combat Extended may run both its own start and the game's for one
        // blast; it only counts once.
        private static int lastExplosionId = -1;

        public static void Postfix(Explosion __instance)
        {
            if (__instance?.Map == null || __instance.damType == null || !__instance.damType.isExplosive
                || __instance.thingIDNumber == lastExplosionId)
            {
                return;
            }
            lastExplosionId = __instance.thingIDNumber;
            Map map = __instance.Map;
            StrataAirGrid grid = map.GetComponent<AtmosphereMapComponent>()?.ActiveAirGrid;
            if (grid == null)
            {
                return;
            }
            IntVec3 center = __instance.Position;
            float radius = Mathf.Max(__instance.radius, 0.5f);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, useCenter: true))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }
                float o2 = grid.At(cell, StrataAirGrid.O2);
                grid.Add(cell, StrataAirGrid.O2, -o2 * 0.35f);
                grid.Add(cell, StrataAirGrid.CO2, o2 * 0.2f);
            }
            if (center.Roofed(map))
            {
                grid.Pressure.AddAir(center, radius * radius * GasPerRadiusSquared);
            }
            Wave(map, center, radius);
        }

        private static void Wave(Map map, IntVec3 center, float radius)
        {
            float reach = radius * WaveReach;
            bool indoors = center.Roofed(map);
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.Dead || pawn.RaceProps == null || !pawn.RaceProps.IsFlesh)
                {
                    continue;
                }
                float dist = pawn.Position.DistanceTo(center);
                if (dist > reach || !GenSight.LineOfSight(center, pawn.Position, map, skipFirstCell: true))
                {
                    continue;
                }
                float strength = Mathf.Clamp01(1.5f * radius / Mathf.Max(dist, 0.5f) - 0.5f);
                if (indoors)
                {
                    strength = Mathf.Min(1f, strength * 1.5f);
                }
                if (strength <= 0.05f)
                {
                    continue;
                }
                HealthUtility.AdjustSeverity(pawn, StrataPressureDefOf.Strata_BlastInjury, BlastSeverity * strength);
                if (pawn.RaceProps.Humanlike && Rand.Chance(TinnitusChance * strength))
                {
                    HealthUtility.AdjustSeverity(pawn, StrataPressureDefOf.Strata_Tinnitus, 0.5f);
                }
            }
        }
    }
}
