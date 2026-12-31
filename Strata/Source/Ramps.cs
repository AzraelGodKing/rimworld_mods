using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Strata
{
    // A ramp is a long, two-wide stairwell: it opens or joins the level below
    // exactly like an excavated stairwell, and everything that works on stairs
    // (power tie, seal, one-way switch, heat exchange, relays) works on it.
    // What sets it apart is that big animals can walk it. With the "Large
    // animals need ramps" setting on, animals over the size limit can't take
    // stairs or elevators, only ramps.
    public class Building_RampDown : Building_StairsDown
    {
        public override string EnterString => "Strata_Enter_RampDown".Translate();

        public override string EnteringString => "Strata_Entering_RampDown".Translate();
    }

    // The bottom of a ramp, spawned on the level below.
    public class Building_RampUp : Building_StairsUp
    {
        public override string EnterString => "Strata_Enter_RampUp".Translate();

        public override string EnteringString => "Strata_Entering_RampUp".Translate();
    }

    public static class StrataRamps
    {
        public static bool IsRamp(Thing thing)
        {
            return thing is Building_RampDown || thing is Building_RampUp;
        }

        // A ramp bottom on this floor is a way up toward the surface.
        public static bool AnyRampUpOn(Map map)
        {
            if (map == null)
            {
                return false;
            }
            List<Thing> portals = map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] is Building_RampUp && portals[i].Spawned)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsLargeAnimal(Pawn pawn)
        {
            StrataSettings settings = StrataMod.Settings;
            return settings != null
                && settings.largeAnimalsNeedRamps
                && pawn?.RaceProps != null
                && pawn.RaceProps.Animal
                && pawn.BodySize > settings.rampBodySizeLimit;
        }

        // True when this animal is too big for this Strata stairwell or
        // elevator. A floor with no ramp leading up still lets a big animal
        // take the stairs back toward the surface, so a save made before ramps
        // (or a pen whose ramp was torn down) never strands anyone.
        public static bool TooBigFor(Thing portal, Pawn pawn)
        {
            if (portal is not MapPortal mapPortal || IsRamp(portal) || !IsLargeAnimal(pawn))
            {
                return false;
            }
            if (!CompStrataShaftLinkInjector.IsStrataPortalDef(mapPortal.def))
            {
                return false;
            }
            if (portal is PocketMapExit && !AnyRampUpOn(portal.Map))
            {
                return false;
            }
            return true;
        }
    }
}
