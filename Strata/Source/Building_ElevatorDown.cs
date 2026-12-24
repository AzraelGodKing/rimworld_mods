using Verse;

namespace Strata
{
    // A powered elevator: functionally a stairwell (opens and links a level,
    // carries pawns, exchanges heat, can be sealed), but compact and higher-tech.
    // Descending needs power to run the car; ascending is always allowed from
    // the bottom landing, so a power failure can never trap colonists below.
    public class Building_ElevatorDown : Building_StairsDown
    {
        public override string EnterString => "Strata_Enter_ElevatorDown".Translate();

        public override string EnteringString => "Strata_Entering_ElevatorDown".Translate();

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
