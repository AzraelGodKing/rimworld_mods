using Verse;

namespace Strata
{
    // Powered tower elevator: opens/joins an upper outdoor level like the tower
    // stairwell, but compact. Ascending needs a live grid; the upper landing
    // always lets colonists ride back down so a blackout never traps anyone above.
    public class Building_ElevatorBuildUp : Building_StairsBuildUp
    {
        public override string EnterString => "Strata_Enter_ElevatorUp".Translate();

        public override string EnteringString => "Strata_Entering_ElevatorUp".Translate();

        public bool Powered => ElevatorPowerUtility.Powered(this);

        public override bool IsEnterable(out string reason)
        {
            if (!ElevatorPowerUtility.IsEnterable(this, out reason))
            {
                return false;
            }
            return base.IsEnterable(out reason);
        }
    }
}
