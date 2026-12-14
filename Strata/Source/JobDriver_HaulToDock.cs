using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Stair haul cut short: leave the goods on the loading dock by the
    // stairs, for the next pawn going that way to take along.
    // A = thing, B = dock.
    public class JobDriver_HaulToDock : JobDriver
    {
        private Thing Item => job.GetTarget(TargetIndex.A).Thing;

        private Building_LoadingDock Dock => job.GetTarget(TargetIndex.B).Thing as Building_LoadingDock;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Item, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOnDespawnedNullOrForbidden(TargetIndex.B);
            this.FailOnForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
                .FailOnSomeonePhysicallyInteracting(TargetIndex.A);
            yield return Toils_Haul.StartCarryThing(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
            Toil place = ToilMaker.MakeToil("PlaceOnDock");
            place.initAction = delegate
            {
                Thing carried = pawn.carryTracker?.CarriedThing;
                Building_LoadingDock dock = Dock;
                if (carried == null || dock == null)
                {
                    return;
                }
                IntVec3 cell = dock.FreeCellFor(carried);
                if (!cell.IsValid)
                {
                    // Pad filled up on the way: drop it here for normal hauling.
                    pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
                    return;
                }
                bool wasEmpty = dock.HeldThings().Count == 0;
                // Consign before placing so the pad's storage takes it.
                dock.NoteStocked(carried, wasEmpty);
                if (pawn.carryTracker.TryDropCarriedThing(cell, ThingPlaceMode.Direct, out Thing placed))
                {
                    if (placed != carried)
                    {
                        // Merged into a stack already on the pad.
                        dock.Unconsign(carried);
                        dock.NoteStocked(placed, wasEmpty: false);
                    }
                }
                else
                {
                    dock.Unconsign(carried);
                    pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
                }
            };
            place.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return place;
        }
    }
}
