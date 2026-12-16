using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Anyone taking the stairs for their own reasons stops at a loading dock
    // beside them first and packs what is waiting there, then goes on as
    // planned. The goods drop on the far landing (DockCargo.NotifyArrival).
    [HarmonyPatch(typeof(JobDriver_EnterPortal), "MakeNewToils")]
    public static class Patch_EnterPortalDockPickup
    {
        public static IEnumerable<Toil> Postfix(IEnumerable<Toil> __result, JobDriver_EnterPortal __instance)
        {
            JobDriver_EnterPortal driver = __instance;
            driver.AddFinishAction(_ => DockCargo.NotifyTripEnded(driver.pawn));

            Toil gotoDock = ToilMaker.MakeToil("StrataGotoLoadingDock");
            gotoDock.initAction = delegate
            {
                Building_LoadingDock dock = DockFor(driver);
                if (dock == null)
                {
                    driver.ReadyForNextToil();
                    return;
                }
                driver.pawn.pather.StartPath(dock, PathEndMode.ClosestTouch);
            };
            gotoDock.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return gotoDock;

            Toil pack = ToilMaker.MakeToil("StrataPackLoadingDock");
            pack.initAction = delegate
            {
                Building_LoadingDock dock = DockFor(driver);
                if (dock != null && driver.pawn.Position.AdjacentTo8WayOrInside(dock))
                {
                    MapPortal portal = driver.job?.targetA.Thing as MapPortal;
                    DockCargo.PackFromDock(driver.pawn, dock, portal?.GetOtherMap());
                }
            };
            pack.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return pack;

            foreach (Toil toil in __result)
            {
                yield return toil;
            }
        }

        // The dock by these stairs with goods this pawn may take, or null.
        private static Building_LoadingDock DockFor(JobDriver_EnterPortal driver)
        {
            Pawn pawn = driver.pawn;
            if (!WillCarry(pawn))
            {
                return null;
            }
            MapPortal portal = driver.job?.targetA.Thing as MapPortal;
            if (portal == null || !portal.Spawned || portal.Map != pawn.Map)
            {
                return null;
            }
            foreach (Building_LoadingDock dock in LoadingDockUtility.DocksFor(portal))
            {
                if (dock.IsForbidden(pawn) || !HasCargoFor(dock, portal.GetOtherMap()))
                {
                    continue;
                }
                if (!pawn.CanReach(dock, PathEndMode.ClosestTouch, Danger.Some))
                {
                    continue;
                }
                return dock;
            }
            return null;
        }

        // Something on the pad that isn't just back from 'dest' (AZR-750).
        private static bool HasCargoFor(Building_LoadingDock dock, Map dest)
        {
            List<Thing> held = dock.HeldThings();
            for (int i = 0; i < held.Count; i++)
            {
                if (dest == null || !HaulBounceMemory.WouldBounce(held[i], dest))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool WillCarry(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Downed || pawn.Drafted || pawn.InMentalState
                || pawn.Faction == null || !pawn.Faction.IsPlayer || pawn.inventory == null)
            {
                return false;
            }
            if (pawn.RaceProps.Animal || pawn.WorkTagIsDisabled(WorkTags.Hauling))
            {
                return false;
            }
            // Someone in their arms, or on the way to one: no detour.
            if (pawn.carryTracker?.CarriedThing is Pawn
                || PortalRelayChain.HasIntent(pawn, RelayPurpose.Rescue)
                || PortalRelayChain.HasIntent(pawn, RelayPurpose.Medical)
                || PortalRelayChain.HasIntent(pawn, RelayPurpose.Warden)
                || PortalRelayChain.HasIntent(pawn, RelayPurpose.Childcare)
                || PortalRelayChain.HasIntent(pawn, RelayPurpose.Containment))
            {
                return false;
            }
            return HaulRelayCapacity.FreeMassAtDock(pawn) > 0f;
        }
    }
}
