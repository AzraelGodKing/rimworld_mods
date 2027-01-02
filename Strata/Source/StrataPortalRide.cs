using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Strata
{
    // Changes how a pawn comes out of a Strata portal in two cases:
    // - Grand stairwells: the crossing is quicker and arrivals fan out around
    //   the far landing (StrataGrandStairs).
    // - Elevator shafts: a pawn riding toward a floor further along a stacked
    //   shaft stays in the car and comes out on that floor in one ride
    //   (StrataExpressElevator).
    // Every other portal keeps the vanilla toils untouched.
    [HarmonyPatch(typeof(JobDriver_EnterPortal), "MakeNewToils")]
    public static class Patch_EnterPortalRide
    {
        private const int VanillaEnterDelay = 90;

        public static IEnumerable<Toil> Postfix(IEnumerable<Toil> __result, JobDriver_EnterPortal __instance)
        {
            JobDriver_EnterPortal driver = __instance;
            var toils = new List<Toil>(__result);
            for (int i = 0; i < toils.Count; i++)
            {
                Toil toil = toils[i];
                if (toil.defaultCompleteMode == ToilCompleteMode.Delay && toil.defaultDuration == VanillaEnterDelay)
                {
                    toil.AddPreInitAction(() => StrataPortalRide.AdjustCrossTime(driver, toil));
                }
                else if (i == toils.Count - 1 && toil.initAction != null)
                {
                    Action vanilla = toil.initAction;
                    toil.initAction = () =>
                    {
                        if (!StrataPortalRide.TryArrive(driver))
                        {
                            vanilla();
                        }
                    };
                }
                yield return toil;
            }
        }
    }

    public static class StrataPortalRide
    {
        internal static void AdjustCrossTime(JobDriver_EnterPortal driver, Toil waitToil)
        {
            try
            {
                int ticks = CrossTicks(driver.pawn, driver.MapPortal);
                if (ticks > 0)
                {
                    waitToil.defaultDuration = ticks;
                    driver.ticksLeftThisToil = ticks;
                }
            }
            catch (Exception e)
            {
                StrataFaultGuard.Report(StrataFaultGuard.System.PortalRides, "timing a portal crossing", e);
            }
        }

        // -1 keeps the vanilla wait.
        private static int CrossTicks(Pawn pawn, MapPortal portal)
        {
            if (portal == null || StrataFaultGuard.IsTripped(StrataFaultGuard.System.PortalRides))
            {
                return -1;
            }
            if (StrataGrandStairs.IsGrand(portal))
            {
                return StrataGrandStairs.CrossTicks;
            }
            List<MapPortal> hops = StrataExpressElevator.PlanRide(pawn, portal);
            return hops.Count > 1 ? StrataExpressElevator.RideTicks(hops.Count) : -1;
        }

        // Handles the arrival when this portal needs it. False leaves it to vanilla.
        internal static bool TryArrive(JobDriver_EnterPortal driver)
        {
            if (StrataFaultGuard.IsTripped(StrataFaultGuard.System.PortalRides))
            {
                return false;
            }
            try
            {
                Pawn pawn = driver.pawn;
                MapPortal portal = driver.MapPortal;
                if (pawn == null || portal == null)
                {
                    return false;
                }
                if (StrataGrandStairs.IsGrand(portal))
                {
                    Map other = portal.GetOtherMap();
                    if (other == null)
                    {
                        return false;
                    }
                    IntVec3 cell = StrataGrandStairs.SpreadArrivalCell(other, portal.GetDestinationLocation());
                    return Arrive(pawn, portal, other, cell);
                }
                List<MapPortal> hops = StrataExpressElevator.PlanRide(pawn, portal);
                if (hops.Count < 2)
                {
                    return false;
                }
                MapPortal last = hops[hops.Count - 1];
                Map dest = last.GetOtherMap();
                if (dest == null)
                {
                    return false;
                }
                StrataExpressElevator.ClearManualTarget(pawn);
                return Arrive(pawn, last, dest, last.GetDestinationLocation());
            }
            catch (Exception e)
            {
                StrataFaultGuard.Report(StrataFaultGuard.System.PortalRides, "arriving through a portal", e);
                return false;
            }
        }

        // Vanilla JobDriver_EnterPortal's arrival toil with the destination swapped.
        // 'through' is the portal whose OnEntered runs (the last car of a shaft ride).
        private static bool Arrive(Pawn pawn, MapPortal through, Map otherMap, IntVec3 cell)
        {
            if (cell.IsValid && !cell.Standable(otherMap))
            {
                cell = CellFinder.StandableCellNear(cell, otherMap, 5f);
            }
            if (!cell.IsValid)
            {
                return false;
            }
            bool drafted = false;
            bool fireAtWill = false;
            if (pawn.IsPlayerControlled)
            {
                drafted = pawn.Drafted;
                fireAtWill = pawn.drafter.FireAtWill;
            }
            pawn.DeSpawnOrDeselect();
            GenSpawn.Spawn(pawn, cell, otherMap, Rot4.Random);
            through.OnEntered(pawn);
            if (pawn.inventory != null)
            {
                pawn.inventory.UnloadEverything = !otherMap.IsPocketMap;
            }
            if (pawn.IsPlayerControlled && (drafted || through.AutoDraftOnEnter))
            {
                pawn.drafter.Drafted = true;
                pawn.drafter.FireAtWill = fireAtWill;
            }
            if (pawn.carryTracker?.CarriedThing != null && !pawn.Drafted)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Direct, out _);
            }
            pawn.mindState.priorityWork.ClearPrioritizedWorkAndJobQueue();
            pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.ExitedMap);
            return true;
        }
    }
}
