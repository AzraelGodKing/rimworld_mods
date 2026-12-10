using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    public class CompProperties_StrataAirMask : CompProperties
    {
        // Game ticks of breathing a full mask holds (about 10.7 hours).
        public int capacityTicks = 26750;
        // O₂ the mask adds to each breath, as a share of normal pressure (40 hPa).
        public float oxygenBoost = 0.04f;

        public CompProperties_StrataAirMask()
        {
            compClass = typeof(CompStrataAirMask);
        }
    }

    // An oxygen mask. It only spends its charge while the air is thin, and
    // tops up from an oxygen tank within a couple of cells.
    public class CompStrataAirMask : ThingComp
    {
        private const float RefillRadius = 2.9f;
        // Cubic metres of O₂ in a full mask.
        private const float FullCubicMetres = 0.26f;

        private int charge;
        private int lastUseTick = -1;

        public CompProperties_StrataAirMask Props => (CompProperties_StrataAirMask)props;

        public bool Charged => charge > 0;
        public float Boost => Charged ? Props.oxygenBoost : 0f;

        public override void PostPostMake()
        {
            base.PostPostMake();
            charge = Props.capacityTicks;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref charge, "strataMaskCharge", 0);
        }

        // Spends the charge for the time since the last breath through it.
        internal void Use()
        {
            int now = Find.TickManager.TicksGame;
            if (lastUseTick >= 0 && now > lastUseTick)
            {
                charge = Mathf.Max(0, charge - Mathf.Min(now - lastUseTick, 2500));
            }
            lastUseTick = now;
        }

        internal void Rest()
        {
            lastUseTick = -1;
        }

        internal void TryRefill(Pawn wearer)
        {
            int missing = Props.capacityTicks - charge;
            if (missing <= 0 || !wearer.Spawned)
            {
                return;
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(wearer.Position, wearer.Map, RefillRadius, true))
            {
                CompStrataAirStore store = thing.TryGetComp<CompStrataAirStore>();
                if (store == null || !store.Props.oxygen || store.Stored <= 0f)
                {
                    continue;
                }
                float want = FullCubicMetres * missing / Props.capacityTicks;
                float got = store.Take(want);
                charge = Mathf.Min(Props.capacityTicks, charge + Mathf.RoundToInt(got / FullCubicMetres * Props.capacityTicks));
                return;
            }
        }

        public override string CompInspectStringExtra()
        {
            return "Strata_MaskCharge".Translate(((float)charge / Props.capacityTicks).ToStringPercent());
        }
    }

    // Masks and bottled oxygen on the per-cell grid and on Strata's room air.
    // (Where Atmosphere Overhaul runs the air, it does the breathing.)
    internal static class StrataAirGear
    {
        // Bottled oxygen holds a breath at least this rich (about 300 hPa).
        private const float BottledOxygen = 0.30f;
        // A pawn uses a can from its inventory below this.
        private const float UseCanBelow = 0.12f;

        // The O₂ a pawn breathes once its gear is counted.
        internal static float Breath(Pawn pawn, float ambient)
        {
            if (pawn.health.hediffSet.HasHediff(StrataPressureDefOf.Strata_BottledOxygen))
            {
                return Mathf.Max(ambient, BottledOxygen);
            }
            CompStrataAirMask mask = Mask(pawn);
            return mask != null ? ambient + mask.Boost : ambient;
        }

        // Called on each pawn check: masks spend charge only in thin air, and
        // a pawn short of air breathes a can from its inventory.
        internal static void Notify_Breathed(Pawn pawn, float ambient)
        {
            CompStrataAirMask mask = Mask(pawn);
            if (mask != null)
            {
                if (ambient < AtmosphereMapComponent.ShortOfBreathOxygen && mask.Charged)
                {
                    mask.Use();
                }
                else
                {
                    mask.Rest();
                    mask.TryRefill(pawn);
                }
            }
            if (Breath(pawn, ambient) < UseCanBelow)
            {
                TryUseCan(pawn);
            }
        }

        private static CompStrataAirMask Mask(Pawn pawn)
        {
            List<Apparel> worn = pawn.apparel?.WornApparel;
            if (worn == null)
            {
                return null;
            }
            for (int i = 0; i < worn.Count; i++)
            {
                CompStrataAirMask mask = worn[i].TryGetComp<CompStrataAirMask>();
                if (mask != null)
                {
                    return mask;
                }
            }
            return null;
        }

        private static void TryUseCan(Pawn pawn)
        {
            ThingOwner<Thing> inventory = pawn.inventory?.innerContainer;
            ThingDef canDef = StrataPressureDefOf.Strata_OxygenCan;
            if (inventory == null || canDef == null || pawn.health.hediffSet.HasHediff(StrataPressureDefOf.Strata_BottledOxygen))
            {
                return;
            }
            for (int i = 0; i < inventory.Count; i++)
            {
                Thing can = inventory[i];
                if (can.def != canDef)
                {
                    continue;
                }
                can.SplitOff(1).Destroy();
                pawn.health.AddHediff(StrataPressureDefOf.Strata_BottledOxygen);
                return;
            }
        }
    }
}
