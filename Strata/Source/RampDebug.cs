using System.Collections.Generic;
using System.Text;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Dev-mode ramp checks. "Ramp test" spawns a ramp, plain stairs and two
    // animals (one big, one small) on the current map, checks the size rules,
    // and sends the animals down. "Ramp test: report" says where they ended up.
    public static class RampDebug
    {
        private const string Cat = "Strata";

        private static Pawn bigAnimal;
        private static Pawn smallAnimal;
        private static Pawn bigOnStairs;
        private static Building_RampDown testRamp;
        private static Building_StairsDown testStairs;
        private static bool sentBack;

        [DebugAction(Cat, "Ramp test", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RampTest()
        {
            Map map = Find.CurrentMap;
            var sb = new StringBuilder("[Strata] Ramp test:\n");
            int passed = 0;
            int failed = 0;

            void Check(string name, bool ok)
            {
                if (ok) { passed++; } else { failed++; }
                sb.AppendLine($"  {(ok ? "PASS" : "FAIL")}  {name}");
            }

            ThingDef down = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_RampDown");
            ThingDef up = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_RampUp");
            ThingDef stairsDef = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_StairsDown");
            Check("ramp defs loaded", down != null && up != null && stairsDef != null);
            if (down == null || up == null || stairsDef == null)
            {
                Finish(sb, passed, failed);
                return;
            }
            Check("ramp is 2x3", down.size == new IntVec2(2, 3) && up.size == new IntVec2(2, 3));
            Check("ramp down exits to ramp up", down.portal?.exitDef == up);

            if (!TryFindClearRect(map, new IntVec2(2, 3), 12, out IntVec3 rampCell)
                || !TryFindClearRect(map, new IntVec2(1, 1), 20, out IntVec3 stairsCell, rampCell))
            {
                Check("found clear ground for the test", false);
                Finish(sb, passed, failed);
                return;
            }

            sentBack = false;
            testRamp = (Building_RampDown)GenSpawn.Spawn(ThingMaker.MakeThing(down), rampCell, map, Rot4.North);
            testRamp.SetFaction(Faction.OfPlayer);
            testStairs = (Building_StairsDown)GenSpawn.Spawn(ThingMaker.MakeThing(stairsDef), stairsCell, map, Rot4.North);
            testStairs.SetFaction(Faction.OfPlayer);

            Map below = testRamp.GetOtherMap();
            Map stairsBelow = testStairs.GetOtherMap();
            Check("ramp opens a level below", below != null && below != map);
            Building_RampUp rampUp = testRamp.exit as Building_RampUp;
            Check("ramp bottom spawned below", rampUp != null && rampUp.Spawned && rampUp.Map == below);
            Check("ramp bottom links back up", rampUp != null && rampUp.GetOtherMap() == map);
            if (rampUp != null && rampUp.Spawned)
            {
                int fogged = 0, blocked = 0;
                foreach (IntVec3 c in rampUp.OccupiedRect())
                {
                    if (!c.InBounds(below) || !c.Walkable(below))
                    {
                        blocked++;
                    }
                    else if (c.Fogged(below))
                    {
                        fogged++;
                    }
                }
                Check($"ramp bottom footprint is walkable ({blocked} blocked)", blocked == 0);
                int stairsFog = testStairs?.exit != null && testStairs.exit.Spawned && testStairs.exit.Position.Fogged(below) ? 1 : 0;
                sb.AppendLine($"  info  fogged before anyone visits: ramp bottom {fogged} of 6 cells, stairs bottom {stairsFog} of 1");
                int openAround = 0;
                foreach (IntVec3 c in rampUp.OccupiedRect().ExpandedBy(1).EdgeCells)
                {
                    if (c.InBounds(below) && c.Standable(below))
                    {
                        openAround++;
                    }
                }
                Check($"ground around the ramp bottom is open ({openAround} of 14 cells)", openAround >= 10);
                IntVec3 dest = testRamp.GetDestinationLocation();
                Check($"arrival cell {dest} below is walkable", dest.IsValid && dest.InBounds(below) && dest.Walkable(below));
            }
            Check("stairs join the same level", stairsBelow == below);

            bigAnimal = SpawnAnimal("Muffalo", rampCell, map);
            smallAnimal = SpawnAnimal("Cat", rampCell, map);
            bigOnStairs = SpawnAnimal("Muffalo", stairsCell, map);
            Check("test animals spawned", bigAnimal != null && smallAnimal != null && bigOnStairs != null);
            if (bigAnimal == null || smallAnimal == null || bigOnStairs == null)
            {
                Finish(sb, passed, failed);
                return;
            }

            Check($"muffalo (size {bigAnimal.BodySize:0.##}) counts as large", StrataRamps.IsLargeAnimal(bigAnimal));
            Check($"cat (size {smallAnimal.BodySize:0.##}) does not", !StrataRamps.IsLargeAnimal(smallAnimal));
            Check("muffalo may use the ramp", !StrataRamps.TooBigFor(testRamp, bigAnimal));
            Check("muffalo may not use stairs", StrataRamps.TooBigFor(testStairs, bigAnimal));
            Check("stairs are closed to the muffalo", StairPassage.ClosedTo(testStairs, bigAnimal));
            Check("cat may use stairs", !StrataRamps.TooBigFor(testStairs, smallAnimal));
            Check("muffalo can reach the ramp", bigAnimal.CanReach(testRamp, PathEndMode.ClosestTouch, Danger.Deadly));
            Check("route to the level below picks the ramp for the muffalo",
                LevelGraph.BestFirstStep(map, below, bigAnimal.Position, bigAnimal) == testRamp);

            Order(bigAnimal, testRamp);
            Order(smallAnimal, testStairs);
            Order(bigOnStairs, testStairs);
            sb.AppendLine("  Sent: muffalo down the ramp, cat down the stairs, second muffalo at the stairs (should be refused).");
            sb.AppendLine("  Let time run, then use \"Ramp test: report\".");
            Finish(sb, passed, failed);
        }

        [DebugAction(Cat, "Ramp test: report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RampReport()
        {
            var sb = new StringBuilder("[Strata] Ramp test report:\n");
            Map below = testRamp?.Spawned == true ? testRamp.GetOtherMap() : null;
            int passed = 0;
            int failed = 0;

            void Check(string name, bool ok)
            {
                if (ok) { passed++; } else { failed++; }
                sb.AppendLine($"  {(ok ? "PASS" : "FAIL")}  {name}");
            }

            sb.AppendLine($"  muffalo (ramp): {Where(bigAnimal)}");
            sb.AppendLine($"  cat (stairs): {Where(smallAnimal)}");
            sb.AppendLine($"  muffalo (stairs): {Where(bigOnStairs)}");
            bool backUp = bigAnimal != null && bigAnimal.MapHeld == testRamp?.Map && sentBack;
            if (backUp)
            {
                Check("muffalo came back up the ramp", true);
            }
            else
            {
                Check("muffalo went down the ramp", below != null && bigAnimal?.MapHeld == below);
            }
            Check("cat went down the stairs", below != null && smallAnimal?.MapHeld == below);
            Check("muffalo stayed off the stairs", below != null && bigOnStairs?.MapHeld != below);

            if (!backUp && bigAnimal?.MapHeld == below && testRamp?.exit is Building_RampUp rampUp && rampUp.Spawned)
            {
                Order(bigAnimal, rampUp);
                sentBack = true;
                sb.AppendLine("  Sent the muffalo back up the ramp; report again to check.");
            }
            Finish(sb, passed, failed);
        }

        private static string Where(Pawn pawn)
        {
            if (pawn == null)
            {
                return "none";
            }
            Map m = pawn.MapHeld;
            string job = pawn.CurJobDef?.defName ?? "no job";
            return m == null ? "not on a map" : $"{m} at {pawn.PositionHeld} ({job})";
        }

        private static void Order(Pawn pawn, Thing portal)
        {
            Job job = JobMaker.MakeJob(JobDefOf.EnterPortal, portal);
            job.playerForced = true;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static Pawn SpawnAnimal(string kindName, IntVec3 near, Map map)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
            if (kind == null)
            {
                return null;
            }
            Pawn pawn = PawnGenerator.GeneratePawn(kind, Faction.OfPlayer);
            if (!CellFinder.TryFindRandomCellNear(near, map, 6, c => c.Standable(map) && !c.Fogged(map), out IntVec3 cell))
            {
                return null;
            }
            GenSpawn.Spawn(pawn, cell, map);
            return pawn;
        }

        private static bool TryFindClearRect(Map map, IntVec2 size, int minGap, out IntVec3 result, IntVec3 awayFrom = default)
        {
            var tried = new HashSet<IntVec3>();
            for (int radius = 5; radius < 60; radius += 5)
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(map.Center, radius, true))
                {
                    if (!tried.Add(c))
                    {
                        continue;
                    }
                    if (awayFrom.IsValid && awayFrom != default && c.InHorDistOf(awayFrom, minGap))
                    {
                        continue;
                    }
                    CellRect rect = GenAdj.OccupiedRect(c, Rot4.North, size).ExpandedBy(1);
                    bool ok = true;
                    foreach (IntVec3 cell in rect)
                    {
                        if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map)
                            || cell.GetEdifice(map) != null || cell.GetFirstItem(map) != null
                            || !map.terrainGrid.TerrainAt(cell).affordances.Contains(TerrainAffordanceDefOf.Heavy))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok)
                    {
                        result = c;
                        return true;
                    }
                }
            }
            result = IntVec3.Invalid;
            return false;
        }

        private static void Finish(StringBuilder sb, int passed, int failed)
        {
            sb.AppendLine($"Total: {passed} passed, {failed} failed.");
            Log.Message(sb.ToString());
        }
    }
}
