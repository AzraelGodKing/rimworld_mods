using RimWorld;
using Verse;

namespace Strata
{
    // Shared car-power check for shaft elevators. PowerOn alone can't gate the
    // ride: the shaft comp is a power TRANSMITTER, so it always has a net (its
    // own, if unwired) and CompPowerShaft holds PowerOn true whenever wired so
    // the tie can feed a dark level. "Has power" for the car means the grid is
    // actually sustaining itself: producing at least what it consumes, or
    // holding charge in a battery.
    public static class ElevatorPowerUtility
    {
        public static bool Powered(ThingWithComps building)
        {
            CompPowerTrader power = building.GetComp<CompPowerTrader>();
            if (power == null)
            {
                return true;
            }
            if (!power.PowerOn)
            {
                return false;
            }
            PowerNet net = power.PowerNet;
            if (net == null)
            {
                return false;
            }
            return net.CurrentEnergyGainRate() >= 0f || net.CurrentStoredEnergy() > 1f;
        }

        public static bool IsEnterable(ThingWithComps building, out string reason)
        {
            if (!Powered(building))
            {
                reason = "Strata_Reason_ElevatorNoPower".Translate();
                return false;
            }
            reason = null;
            return true;
        }
    }
}
