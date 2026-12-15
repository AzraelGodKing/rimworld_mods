using AzraelCommon;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    [DefOf]
    public static class StrataDefOf
    {
        public static JobDef Strata_HaulToLevel;

        public static JobDef Strata_HaulToDock;

        public static JobDef Strata_EscortToPortal;

        [MayRequire("Ludeon.RimWorld.Biotech")]
        public static JobDef Strata_BringBabyToLevel;

        public static JobDef Strata_BringPrisonerToLevel;

        public static JobDef Strata_CaptureToLevel;

        public static JobDef Strata_RescueToLevel;

        [MayRequire("Ludeon.RimWorld.Anomaly")]
        public static JobDef Strata_BringEntityToLevel;

        public static MapMeshFlagDef Strata_BelowThings;

        public static JobDef Strata_CrossLevelAttack;

        public static JobDef Strata_DeepSurvey;

        static StrataDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(StrataDefOf));
        }
    }

    [StaticConstructorOnStartup]
    public static class StrataInit
    {
        static StrataInit()
        {
            ExhaustAutoPatch.Apply();
            GasNetAdapter.Inject();
            Harmony harmony = new Harmony("azraelgodking.strata");
            SafePatchAll.Apply(harmony, "[Strata]");
            StrataCombatExtendedSoftCompat.TryPatch(new Harmony("azraelgodking.strata.ce"));
            StrataGuardsForMeSoftCompat.TryPatch(new Harmony("azraelgodking.strata.gfm"));
            StrataOpenTheWindowsSoftCompat.TryPatch(new Harmony("azraelgodking.strata.otw"));
            StrataAtmosphereOverhaulSoftCompat.TryPatch(new Harmony("azraelgodking.strata.atmooverhaul"));
            StrataSurveillanceShiftSoftCompat.TryPatch(new Harmony("azraelgodking.strata.survshift"));
            StrataAirModSupport.Apply(new Harmony("azraelgodking.strata.airmods"));
            // Before maps/pawns cache work givers: drop defs whose class never resolved
            // so JobGiver_Work (and Hospitality) cannot ArgumentNullException each tick.
            WorkGiverDefGuard.ScrubMissingGiverClasses();
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                StrataBuildInfo.LogStartup();
                StrataBridgeGuard.Apply();
                StrataIncompatibleMods.LogIfNeeded();
            });
        }
    }
}
