using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Strata
{
    // A grand stairwell is a 3x3, two-lane stairwell. It opens or joins a level
    // exactly like the normal one (power tie, seal, one-way switch, heat
    // exchange, relays), but crossing takes half the time and people coming off
    // the far end fan out around the landing instead of all landing on one cell
    // (see StrataPortalRide).
    public class Building_GrandStairsDown : Building_StairsDown
    {
    }

    public class Building_GrandStairsUp : Building_StairsUp
    {
    }

    public class Building_GrandStairsBuildUp : Building_StairsBuildUp
    {
    }

    public class Building_GrandBuildUpLanding : Building_BuildUpLanding
    {
    }

    public static class StrataGrandStairs
    {
        // Vanilla EnterPortal waits 90 ticks at the portal.
        public const int CrossTicks = 45;

        private static readonly List<IntVec3> tmpCells = new List<IntVec3>();

        public static bool IsGrand(Thing thing)
        {
            return thing is Building_GrandStairsDown
                || thing is Building_GrandStairsUp
                || thing is Building_GrandStairsBuildUp
                || thing is Building_GrandBuildUpLanding;
        }

        // A free cell on the ring around the far landing, preferring the one
        // with the fewest pawns on it. Falls back to the vanilla spot. A level
        // nobody has visited yet is still fogged around its landing, so a
        // fogged pick is revealed the way a pawn walking there would.
        public static IntVec3 SpreadArrivalCell(Map destMap, IntVec3 landingCell)
        {
            if (destMap == null || !landingCell.IsValid || !landingCell.InBounds(destMap))
            {
                return landingCell;
            }
            MapPortal landing = landingCell.GetFirstThing<MapPortal>(destMap);
            if (landing == null)
            {
                return landingCell;
            }
            tmpCells.Clear();
            int fewest = int.MaxValue;
            foreach (IntVec3 cell in landing.OccupiedRect().ExpandedBy(1).EdgeCells)
            {
                if (!cell.InBounds(destMap) || !cell.Standable(destMap))
                {
                    continue;
                }
                int pawns = 0;
                List<Thing> things = cell.GetThingList(destMap);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Pawn)
                    {
                        pawns++;
                    }
                }
                if (pawns < fewest)
                {
                    fewest = pawns;
                    tmpCells.Clear();
                }
                if (pawns == fewest)
                {
                    tmpCells.Add(cell);
                }
            }
            IntVec3 picked = tmpCells.Count > 0 ? tmpCells.RandomElement() : landingCell;
            tmpCells.Clear();
            if (picked != landingCell && picked.Fogged(destMap))
            {
                FloodFillerFog.FloodUnfog(picked, destMap);
            }
            return picked;
        }
    }
}
