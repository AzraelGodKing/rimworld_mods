#nullable enable
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Niceties
{
    [HarmonyPatch(typeof(WorkGiver_ConstructFinishFrames), nameof(WorkGiver_Scanner.JobOnThing))]
    internal static class Patch_OpenBuilds_JobOnThing
    {
        private static void Postfix(Pawn pawn, Thing t, bool forced, ref Job? __result)
        {
            if (__result == null || forced || !OpenBuilds.Enabled || !OpenBuilds.IsImpassableBuild(t))
            {
                return;
            }

            OpenBuildsResult enclose = OpenBuilds.WouldEnclose(t, pawn);
            if (enclose.EnclosesThings)
            {
                __result = null;
                JobFailReason.Is(enclose.Trapped != null
                    ? "Niceties_OpenBuilds_WouldEncloseNamed".Translate(enclose.Trapped.LabelShort)
                    : "Niceties_OpenBuilds_WouldEnclose".Translate());
                return;
            }

            // Fail up front when the frame would trap only the builder with no step-aside cell
            // (AZR-276). Otherwise StepAsideThenRetry ends the job silently and the work giver
            // re-issues forever.
            if (enclose.EnclosesBuilder && OpenBuilds.FindSafeSpots(t).Count == 0)
            {
                __result = null;
                JobFailReason.Is("Niceties_OpenBuilds_WouldTrapSelf".Translate());
            }
        }
    }

    [HarmonyPatch(typeof(Frame), nameof(Frame.CompleteConstruction))]
    [HarmonyPriority(Priority.First)]
    internal static class Patch_OpenBuilds_CompleteConstruction
    {
        private static bool Prefix(Frame __instance, Pawn worker)
        {
            if (!OpenBuilds.Enabled || worker == null || !OpenBuilds.IsImpassableBuild(__instance))
            {
                return true;
            }

            if (worker.CurJob != null && worker.CurJob.playerForced)
            {
                return true;
            }

            // Fresh geometry — do not reuse JobOnThing cache across two builders (AZR-548).
            OpenBuildsResult enclose = OpenBuilds.WouldEncloseFresh(__instance, worker);
            if (enclose.EnclosesThings)
            {
                worker.jobs.EndCurrentJob(JobCondition.Incompletable);
                return false;
            }

            if (__instance.Position == worker.Position || enclose.EnclosesBuilder)
            {
                return !OpenBuilds.StepAsideThenRetry(worker, __instance);
            }

            OpenBuilds.ClearCacheNear(__instance.Map, __instance.Position);
            return true;
        }
    }

    // Frame does not declare this (1.6 and 1.7): Building is the most derived declaration,
    // and Harmony only patches declared methods. The postfix filters to frames.
    [HarmonyPatch(typeof(Building), nameof(Building.DrawExtraSelectionOverlays))]
    internal static class Patch_Frame_DrawExtraSelectionOverlays
    {
        private static void Postfix(Thing __instance)
        {
            if (__instance is Frame frame)
            {
                OpenBuilds.DrawEncloseOverlay(frame);
            }
        }
    }
}
