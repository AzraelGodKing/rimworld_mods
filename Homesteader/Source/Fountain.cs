#nullable enable
using RimWorld;
using Verse;

namespace Homesteader
{
    public class CompProperties_BeautyWhenFueled : CompProperties
    {
        public float fueledBeauty = 40f;

        public float dryBeauty = 0f;

        public CompProperties_BeautyWhenFueled()
        {
            compClass = typeof(CompBeautyWhenFueled);
        }
    }

    /// <summary>
    /// Running-water vanity: +beauty only while CompRefuelable has fuel (water jugs).
    /// </summary>
    public class CompBeautyWhenFueled : ThingComp
    {
        public CompProperties_BeautyWhenFueled Props => (CompProperties_BeautyWhenFueled)props;

        // Beauty is asked for every room-stat and beauty-need refresh, so the fuel
        // comp is looked up once instead of on each call.
        private CompRefuelable? fuelComp;

        private CompRefuelable? Fuel => fuelComp ??= parent.GetComp<CompRefuelable>();

        public override float GetStatOffset(StatDef stat)
        {
            if (stat != StatDefOf.Beauty)
            {
                return 0f;
            }

            CompRefuelable? fuel = Fuel;
            return fuel != null && fuel.HasFuel ? Props.fueledBeauty : Props.dryBeauty;
        }

        public override string? CompInspectStringExtra()
        {
            CompRefuelable? fuel = Fuel;
            if (fuel != null && !fuel.HasFuel)
            {
                return "Homesteader_FountainDry".Translate();
            }

            return null;
        }
    }
}
