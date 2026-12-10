#nullable enable
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace DateNight
{
    /// <summary>
    /// One driver for every date activity. The activity is resolved
    /// deterministically per couple, so both partners run the same one.
    /// TargetA = partner, TargetB = spot, TargetC = carried meal / gift.
    /// </summary>
    public class JobDriver_Date : JobDriver
    {
        private const TargetIndex PartnerInd = TargetIndex.A;
        private const TargetIndex SpotInd = TargetIndex.B;
        private const TargetIndex ItemInd = TargetIndex.C;

        private const int TicksBetweenHeartMotes = 180;
        private const int TicksBetweenChat = 320;
        private const int EatDurationTicks = 500;
        private const int WalkWaypointTicks = 300;
        private const int DanceTurnTicks = 35;
        private const float PassiveJoyPerTick = 0.36f / 2500f;

        private int ticksLeft;
        private int totalTicks;
        private int eatTicksLeft = -1;
        private Sustainer? eatSustainer;
        private int walkTicksLeft;
        private DateActivity activity = DateActivity.Unresolved;
        private DateActivity coupleActivity = DateActivity.Unresolved;
        private bool giftDelivered;
        // Ate a fine or lavish meal on this date: counts toward quality (AZR-559).
        private bool ateFineMeal;
        // Grace while the partner's DateNight_GoOnDate job is starting (AZR-523).
        private const int PartnerJobGraceTicks = 250;
        private int partnerGraceStartTick = -1;

        private Pawn Partner => job.GetTarget(PartnerInd).Pawn;

        public DateActivity Activity => activity;

        /// <summary>Parked at the venue in the main date toil (for the glows).</summary>
        public bool AtVenue => ticksLeft > 0 && totalTicks > 0 && pawn.pather != null && !pawn.pather.MovingNow;
        public DateActivity CoupleActivity =>
            coupleActivity != DateActivity.Unresolved ? coupleActivity : activity;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft", 0);
            Scribe_Values.Look(ref totalTicks, "totalTicks", 0);
            Scribe_Values.Look(ref eatTicksLeft, "eatTicksLeft", -1);
            Scribe_Values.Look(ref walkTicksLeft, "walkTicksLeft", 0);
            Scribe_Values.Look(ref activity, "activity", DateActivity.Unresolved);
            Scribe_Values.Look(ref coupleActivity, "coupleActivity", DateActivity.Unresolved);
            Scribe_Values.Look(ref giftDelivered, "giftDelivered", false);
            Scribe_Values.Look(ref ateFineMeal, "ateFineMeal", false);
            // Legacy key from older saves; field removed (AZR-523).
            bool inHangPhaseLegacy = false;
            Scribe_Values.Look(ref inHangPhaseLegacy, "inHangPhase", false);
            Scribe_Values.Look(ref partnerGraceStartTick, "partnerGraceStartTick", -1);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // Resolve here (not in MakeNewToils): runs once at job start, never on
            // load, so the rebuilt toil graph keeps its saved shape.
            ResolveActivity();
            return true;
        }

        public override string GetReport()
        {
            Pawn partner = Partner;
            string name = partner?.LabelShort ?? "?";
            if (DateNightDoubleDates.IsDoubleDate(pawn))
            {
                return "DateNight_Report_DoubleDate".Translate(name);
            }
            switch (activity)
            {
                case DateActivity.Dinner:
                    return "DateNight_Report_Dinner".Translate(name);
                case DateActivity.Picnic:
                    return "DateNight_Report_Picnic".Translate(name);
                case DateActivity.Walk:
                    return "DateNight_Report_Walk".Translate(name);
                case DateActivity.Stargaze:
                    return "DateNight_Report_Stargaze".Translate(name);
                case DateActivity.Dance:
                    return "DateNight_Report_Dance".Translate(name);
                case DateActivity.Gift:
                    return "DateNight_Report_Gift".Translate(name);
                case DateActivity.Recreation:
                    return "DateNight_Report_Recreation".Translate(name);
                case DateActivity.Fishing:
                    return "DateNight_Report_Fishing".Translate(name);
                default:
                    return "DateNight_Report_Hangout".Translate(name);
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(PartnerInd);
            this.FailOn(() => pawn.Drafted);
            this.FailOn(() => PartnerFailedDateJob());
            // Once a second, not every tick: a ritual or a lost eligibility is not
            // time-critical, and CanDate walks relations and romance factors (AZR-542).
            this.FailOn(() => pawn.IsHashIntervalTick(60)
                && (DateNightUtility.IsBusyWithRitual(pawn)
                    || DateNightUtility.IsBusyWithRitual(Partner)
                    || !DateNightDateUtility.CanDate(pawn, Partner, force: true)));

            bool fetchesItem = NeedsItemFetch();
            if (fetchesItem)
            {
                yield return Toils_Goto.GotoThing(ItemInd, PathEndMode.ClosestTouch)
                    .FailOnDespawnedNullOrForbidden(ItemInd);
                yield return Toils_Haul.StartCarryThing(ItemInd, false, false, false);
            }

            Toil go = ToilMaker.MakeToil("DateNightGoSpot");
            go.initAction = () =>
            {
                LocalTargetInfo spot = job.GetTarget(SpotInd);
                if (!spot.IsValid)
                {
                    spot = Partner;
                    job.SetTarget(SpotInd, spot);
                }
                pawn.pather.StartPath(spot, PathEndMode.OnCell);
            };
            go.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return go;

            Toil hang = ToilMaker.MakeToil("DateNightDateHang");
            hang.socialMode = RandomSocialMode.SuperActive;
            hang.defaultCompleteMode = ToilCompleteMode.Never;
            hang.handlingFacing = true;
            hang.initAction = () =>
            {
                if (ticksLeft <= 0)
                {
                    int seed = DateNightDoubleDates.QualitySeed(pawn, Partner);
                    seed = Gen.HashCombineInt(seed, GenDate.DaysPassed);
                    Rand.PushState(seed);
                    ticksLeft = Rand.RangeInclusive(2000, 4000);
                    Rand.PopState();
                    totalTicks = ticksLeft;
                }
                if (NeedsItemFetch() && activity != DateActivity.Gift && eatTicksLeft < 0)
                {
                    eatTicksLeft = EatDurationTicks;
                }
                if (activity != DateActivity.Walk)
                {
                    pawn.pather?.StopDead();
                }
            };
            hang.tickAction = () =>
            {
                Pawn partner = Partner;
                if (partner == null || partner.Dead || !partner.Spawned)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                if (activity == DateActivity.Walk)
                {
                    WalkTick(partner);
                }
                else
                {
                    KeepTogetherTick(partner);
                }

                if (activity == DateActivity.Stargaze)
                {
                    bool lying = !pawn.pather.MovingNow && CloseEnough(partner);
                    pawn.jobs.posture = lying
                        ? PawnPosture.LayingOnGroundFaceUp
                        : PawnPosture.Standing;
                }

                UpdateFacing(partner);

                if (activity == DateActivity.Gift && !giftDelivered)
                {
                    GiftTick(partner);
                }
                if (eatTicksLeft > 0 && !pawn.pather.MovingNow && CloseEnough(partner))
                {
                    EatTick();
                }

                PassiveJoyTick();

                ticksLeft--;
                if (ticksLeft <= 0)
                {
                    ReadyForNextToil();
                    return;
                }

                if (pawn.IsHashIntervalTick(TicksBetweenChat) && pawn.interactions != null
                    && CloseEnough(partner))
                {
                    pawn.interactions.TryInteractWith(partner, InteractionDefOf.Chitchat);
                }
                if (pawn.IsHashIntervalTick(TicksBetweenHeartMotes) && pawn.Map != null
                    && CloseEnough(partner))
                {
                    FleckDef heart = activity == DateActivity.Stargaze
                        ? DateNightVisuals.Fleck(DateNightDefOf.DateNight_Star)
                        : FleckDefOf.Heart;
                    FleckMaker.ThrowMetaIcon(pawn.Position, pawn.Map, heart);
                }
            };
            hang.AddFinishAction(() =>
            {
                if (activity == DateActivity.Stargaze && pawn.jobs != null)
                {
                    pawn.jobs.posture = PawnPosture.Standing;
                }
                DropUneatenItem();
                Pawn partner = Partner;
                // Partner death: grief only — no "date ruined" / venue penalty (AZR-523).
                if (partner != null && partner.Dead)
                {
                    return;
                }
                if (ticksLeft <= 0 && totalTicks > 0)
                {
                    DateNightDateUtility.NotifyDateFinished(pawn, partner, CoupleActivity, job.GetTarget(SpotInd), ateFineMeal);
                    DateNightDateUtility.ApplyDateCooldown(pawn, partner);
                }
                else if (totalTicks > 0 && totalTicks - ticksLeft > 600)
                {
                    DateNightDateUtility.NotifyDateInterrupted(pawn, partner);
                }
            });
            yield return hang;
        }

        /// <summary>
        /// End the date when the partner is drafted or leaves the date job.
        /// Short grace so both partners can start DateNight_GoOnDate.
        /// </summary>
        private bool PartnerFailedDateJob()
        {
            Pawn partner = Partner;
            if (partner == null || partner.Dead || partner.Drafted)
            {
                return true;
            }
            if (partner.CurJobDef == DateNightDefOf.DateNight_GoOnDate)
            {
                return false;
            }
            if (partnerGraceStartTick < 0)
            {
                partnerGraceStartTick = Find.TickManager.TicksGame;
            }
            return Find.TickManager.TicksGame >= partnerGraceStartTick + PartnerJobGraceTicks;
        }

        private void ResolveActivity()
        {
            if (activity != DateActivity.Unresolved)
            {
                return;
            }

            Pawn partner = Partner;
            coupleActivity = DateNightDoubleDates.SharedActivity(
                pawn, DateNightActivities.Resolve(pawn, partner));
            activity = coupleActivity;

            // Only today's giver hands over a gift; the partner waits at the spot.
            if (activity == DateActivity.Gift && !DateNightActivities.IsGiftGiver(pawn, partner))
            {
                activity = DateActivity.Hangout;
            }

            Thing? item = null;
            if (activity == DateActivity.Dinner || activity == DateActivity.Picnic)
            {
                item = DateNightActivities.FindMealFor(pawn);
            }
            else if (activity == DateActivity.Gift)
            {
                item = DateNightActivities.FindGiftFor(pawn, partner);
                if (item == null)
                {
                    activity = DateActivity.Hangout;
                    coupleActivity = DateActivity.Hangout;
                }
            }

            if (item != null)
            {
                if (pawn.Reserve(item, job, 10, 1, null, errorOnFailed: false))
                {
                    job.SetTarget(ItemInd, item);
                    job.count = 1;
                }
                else if (activity == DateActivity.Gift)
                {
                    activity = DateActivity.Hangout;
                    coupleActivity = DateActivity.Hangout;
                }
            }

            LocalTargetInfo spot = DateNightActivities.FindSpotFor(activity, pawn, partner);
            if (spot.IsValid)
            {
                job.SetTarget(SpotInd, spot);
            }
        }

        /// <summary>
        /// Shape-stable across save/load: depends only on the resolved activity
        /// and the persisted item target, never on runtime progress flags.
        /// </summary>
        private bool NeedsItemFetch()
        {
            if (!job.GetTarget(ItemInd).IsValid)
            {
                return false;
            }
            return activity == DateActivity.Dinner
                || activity == DateActivity.Picnic
                || activity == DateActivity.Gift;
        }

        private void WalkTick(Pawn partner)
        {
            if (pawn.jobs?.curJob != null)
            {
                pawn.jobs.curJob.locomotionUrgency = LocomotionUrgency.Amble;
            }

            bool leader = DateNightActivities.IsInitiator(pawn, partner);
            if (leader)
            {
                if (pawn.Position.DistanceToSquared(partner.Position) > 16)
                {
                    if (pawn.pather.MovingNow)
                    {
                        pawn.pather.StopDead();
                    }
                    pawn.rotationTracker.FaceCell(partner.Position);
                    return;
                }

                walkTicksLeft--;
                if (walkTicksLeft <= 0 && !pawn.pather.MovingNow)
                {
                    walkTicksLeft = WalkWaypointTicks;
                    if (CellFinder.TryFindRandomCellNear(pawn.Position, pawn.Map, 12,
                            c => c.InBounds(pawn.Map) && c.Standable(pawn.Map)
                                && !c.Fogged(pawn.Map)
                                && c.GetDangerFor(pawn, pawn.Map) == Danger.None
                                && pawn.CanReach(c, PathEndMode.OnCell, Danger.Some)
                                && partner.CanReach(c, PathEndMode.OnCell, Danger.Some),
                            out IntVec3 next))
                    {
                        pawn.pather.StartPath(next, PathEndMode.OnCell);
                    }
                }
                return;
            }

            LocalTargetInfo follow = partner.pather.MovingNow
                ? partner.pather.Destination
                : (LocalTargetInfo)partner;
            if (!follow.IsValid)
            {
                follow = partner;
            }
            if (pawn.Position.DistanceToSquared(follow.Cell) <= 4)
            {
                return;
            }
            if (pawn.pather.MovingNow
                && pawn.pather.Destination.IsValid
                && pawn.pather.Destination.Cell.DistanceToSquared(follow.Cell) <= 9)
            {
                return;
            }
            pawn.pather.StartPath(follow, PathEndMode.OnCell);
        }

        /// <summary>
        /// The hang toil owns facing (<c>handlingFacing</c>), so we have to set it
        /// every tick. Otherwise the follower keeps the rotation they arrived with.
        /// </summary>
        private void UpdateFacing(Pawn partner)
        {
            if (activity == DateActivity.Dance && !pawn.pather.MovingNow && CloseEnough(partner))
            {
                DanceTick();
                return;
            }
            if (activity == DateActivity.Stargaze
                && pawn.jobs != null
                && pawn.jobs.posture == PawnPosture.LayingOnGroundFaceUp)
            {
                return;
            }
            if (pawn.pather.MovingNow)
            {
                IntVec3 next = pawn.pather.nextCell;
                if (next.IsValid && next != pawn.Position)
                {
                    pawn.rotationTracker.FaceCell(next);
                    return;
                }
                if (pawn.pather.Destination.IsValid)
                {
                    pawn.rotationTracker.FaceCell(pawn.pather.Destination.Cell);
                    return;
                }
            }
            pawn.rotationTracker.FaceTarget(partner);
        }

        private static bool CloseEnough(Pawn a, Pawn b)
        {
            return a != null && b != null && a.Position.DistanceToSquared(b.Position) <= 16;
        }

        private bool CloseEnough(Pawn partner)
        {
            return CloseEnough(pawn, partner);
        }

        /// <summary>
        /// Parked activities (dinner, picnic, dance, stargaze, hangout) meet at the
        /// venue and wait; they do not chase each other across the map.
        /// </summary>
        private void KeepTogetherTick(Pawn partner)
        {
            if (CloseEnough(partner))
            {
                return;
            }

            LocalTargetInfo spot = job.GetTarget(SpotInd);
            bool atSpot = spot.IsValid && pawn.Position.DistanceToSquared(spot.Cell) <= 9;
            bool partnerComing = spot.IsValid
                && partner.Position.DistanceToSquared(spot.Cell) > 25;

            if (atSpot && partnerComing)
            {
                if (pawn.pather.MovingNow)
                {
                    pawn.pather.StopDead();
                }
                pawn.rotationTracker.FaceCell(partner.Position);
                return;
            }

            if (pawn.pather.MovingNow)
            {
                return;
            }

            if (spot.IsValid && pawn.Position.DistanceToSquared(spot.Cell) > 9)
            {
                pawn.pather.StartPath(spot, PathEndMode.OnCell);
                return;
            }

            pawn.pather.StartPath(partner, PathEndMode.Touch);
        }

        private void DanceTick()
        {
            if (pawn.IsHashIntervalTick(DanceTurnTicks))
            {
                pawn.Rotation = Rot4.Random;
            }
            if (pawn.IsHashIntervalTick(90) && pawn.Map != null)
            {
                FleckMaker.ThrowMetaIcon(pawn.Position, pawn.Map, FleckDefOf.Heart, 0.6f);
            }
        }

        private void GiftTick(Pawn partner)
        {
            if (pawn.Position.DistanceToSquared(partner.Position) > 4)
            {
                if (!pawn.pather.MovingNow)
                {
                    pawn.pather.StartPath(partner, PathEndMode.Touch);
                }
                return;
            }

            Pawn_CarryTracker? carry = pawn.carryTracker;
            Thing? carried = carry?.CarriedThing;
            if (carry == null || carried == null)
            {
                giftDelivered = true;
                return;
            }

            if (carry.innerContainer.TryTransferToContainer(
                    carried, partner.inventory.innerContainer, 1) > 0)
            {
                giftDelivered = true;
                DateNightDateUtility.NotifyGiftGiven(pawn, partner);
                if (pawn.Map != null)
                {
                    FleckMaker.ThrowMetaIcon(partner.Position, pawn.Map,
                        DateNightVisuals.Fleck(DateNightDefOf.DateNight_RoseHeart), 1.2f);
                }
            }
            else if (carry.TryDropCarriedThing(
                    partner.Position, ThingPlaceMode.Near, out Thing _))
            {
                // Inventory full / rejected — still deliver at their feet so the
                // gift thought fires instead of silently marking delivered.
                giftDelivered = true;
                DateNightDateUtility.NotifyGiftGiven(pawn, partner);
                if (pawn.Map != null)
                {
                    FleckMaker.ThrowMetaIcon(partner.Position, pawn.Map,
                        DateNightVisuals.Fleck(DateNightDefOf.DateNight_RoseHeart), 1.2f);
                }
            }
            // else leave giftDelivered false and retry next tick
        }

        // Meal sounds (Meal_Eat) are sustainers: keep one going while eating, like
        // vanilla's PlaySustainerOrSound. A one-shot def plays once halfway through.
        private void PlayEatSound(SoundDef? sound)
        {
            if (sound == null || pawn.Map == null)
            {
                return;
            }
            if (!sound.sustain)
            {
                if (eatTicksLeft == EatDurationTicks / 2)
                {
                    sound.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
                }
                return;
            }
            if (eatSustainer == null || eatSustainer.Ended)
            {
                eatSustainer = sound.TrySpawnSustainer(SoundInfo.InMap(pawn, MaintenanceType.PerTick));
            }
            eatSustainer?.Maintain();
        }

        private void EatTick()
        {
            Thing? meal = pawn.carryTracker?.CarriedThing;
            if (meal == null)
            {
                eatTicksLeft = -1;
                return;
            }

            eatTicksLeft--;
            PlayEatSound(meal.def.ingestible?.ingestSound);
            if (eatTicksLeft > 0)
            {
                return;
            }

            eatTicksLeft = -1;
            eatSustainer?.End();
            eatSustainer = null;
            float wanted = pawn.needs?.food?.NutritionWanted ?? 1f;
            if (wanted < 0.3f)
            {
                wanted = 0.3f;
            }
            // Thing.Ingested does the eating itself (thoughts, ingestion side effects);
            // vanilla's FinalizeIngest toil then adds the food need and the
            // NutritionEaten record, so this mirrors that toil (AZR-538).
            FoodPreferability preferability = meal.def.ingestible?.preferability ?? FoodPreferability.Undefined;
            float nutrition = meal.Ingested(pawn, wanted);
            if (preferability >= FoodPreferability.MealFine)
            {
                ateFineMeal = true;
            }
            if (pawn.needs?.food != null)
            {
                pawn.needs.food.CurLevel += nutrition;
            }
            pawn.records?.AddTo(RecordDefOf.NutritionEaten, nutrition);
        }

        private void PassiveJoyTick()
        {
            if (pawn.needs?.joy == null)
            {
                return;
            }
            JoyKindDef kind = activity == DateActivity.Stargaze || activity == DateActivity.Fishing
                ? JoyKindDefOf.Meditative
                : JoyKindDefOf.Social;
            float rate = activity == DateActivity.Recreation ? PassiveJoyPerTick * 2f : PassiveJoyPerTick;
            pawn.needs.joy.GainJoy(rate, kind);
        }

        private void DropUneatenItem()
        {
            Pawn_CarryTracker? carry = pawn.carryTracker;
            if (carry?.CarriedThing != null)
            {
                carry.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
            }
        }
    }
}
