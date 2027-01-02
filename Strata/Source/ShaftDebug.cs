using System.Collections.Generic;
using System.Linq;
using System.Text;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Dev-mode checks for grand stairwells, elevator shafts, cross-level fire
    // through real openings and raid floors. "Shafts test" builds the setup on
    // the current map and sends test animals through; "Shafts test: report"
    // says where they ended up; "Shafts test: raids" sends a raid to a roof
    // deck and to an underground level.
    public static class ShaftDebug
    {
        private const string Cat = "Strata";

        private static readonly List<Pawn> grandRiders = new List<Pawn>();
        private static Pawn shaftRider;
        private static Map grandBelow;
        private static Map shaftTarget;
        private static bool godModeBefore;

        private sealed class Report
        {
            private readonly StringBuilder sb;
            private int passed;
            private int failed;

            public Report(string title)
            {
                sb = new StringBuilder("[Strata] " + title + ":\n");
            }

            public void Check(string name, bool ok)
            {
                if (ok) { passed++; } else { failed++; }
                sb.AppendLine($"  {(ok ? "PASS" : "FAIL")}  {name}");
            }

            public void Info(string text)
            {
                sb.AppendLine("  info  " + text);
            }

            public void Finish()
            {
                sb.AppendLine($"Total: {passed} passed, {failed} failed.");
                Log.Message(sb.ToString());
            }
        }

        [DebugAction(Cat, "Shafts test", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ShaftsTest()
        {
            Map map = Find.CurrentMap;
            var r = new Report("Shafts test");
            // New floors need Digging down / Building up; god mode skips that
            // so the test runs on a fresh colony. "Shafts test: report" turns it off again.
            godModeBefore = DebugSettings.godMode;
            DebugSettings.godMode = true;
            r.Info("god mode on until \"Shafts test: report\"");
            GrandStairsChecks(map, r);
            ElevatorShaftChecks(map, r);
            OpeningChecks(map, r);
            r.Info("Let time run about 10 seconds, then use \"Shafts test: report\".");
            r.Finish();
        }

        private static void GrandStairsChecks(Map map, Report r)
        {
            ThingDef down = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_GrandStairsDown");
            ThingDef up = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_GrandStairsUp");
            r.Check("grand stair defs loaded", down != null && up != null);
            if (down == null || up == null)
            {
                return;
            }
            r.Check("grand stairwell is 3x3", down.size == new IntVec2(3, 3) && up.size == new IntVec2(3, 3));
            r.Check("grand stairwell exits to grand stairwell up", down.portal?.exitDef == up);
            if (!TryFindClearRect(map, new IntVec2(3, 3), out IntVec3 cell))
            {
                r.Check("found clear ground for the grand stairwell", false);
                return;
            }
            var stairs = (Building_GrandStairsDown)GenSpawn.Spawn(ThingMaker.MakeThing(down), cell, map, Rot4.North);
            stairs.SetFaction(Faction.OfPlayer);
            grandBelow = StrataPocketMapOpen.OpenNow(stairs);
            var landing = stairs.exit as Building_GrandStairsUp;
            r.Check("grand stairwell opens or joins the level below", grandBelow != null && grandBelow != map);
            r.Check("grand landing spawned below", landing != null && landing.Spawned && landing.Map == grandBelow);
            if (landing == null || !landing.Spawned)
            {
                return;
            }

            // Arrivals fan out: each new arrival goes to a cell nobody is on yet.
            var cells = new HashSet<IntVec3>();
            var placed = new List<Pawn>();
            for (int i = 0; i < 4; i++)
            {
                IntVec3 arrive = StrataGrandStairs.SpreadArrivalCell(grandBelow, landing.Position);
                cells.Add(arrive);
                Pawn probe = MakeAnimal("Cat");
                if (probe != null && arrive.Standable(grandBelow))
                {
                    GenSpawn.Spawn(probe, arrive, grandBelow);
                    placed.Add(probe);
                }
            }
            r.Check($"4 arrivals landed on 4 different cells ({cells.Count})", cells.Count == 4);
            r.Check("arrival cells ring the landing",
                cells.All(c => landing.OccupiedRect().ExpandedBy(1).EdgeCells.Contains(c)));
            foreach (Pawn probe in placed)
            {
                probe.Destroy();
            }

            grandRiders.Clear();
            for (int i = 0; i < 3; i++)
            {
                Pawn rider = SpawnAnimal("Cat", cell, map);
                if (rider != null)
                {
                    grandRiders.Add(rider);
                    Order(rider, stairs);
                }
            }
            r.Check("3 cats sent down the grand stairwell", grandRiders.Count == 3);
        }

        private static void ElevatorShaftChecks(Map map, Report r)
        {
            ThingDef carDef = DefDatabase<ThingDef>.GetNamedSilentFail("Strata_ElevatorDown");
            if (carDef == null || !TryFindClearRect(map, new IntVec2(1, 1), out IntVec3 cell, 14))
            {
                r.Check("elevator def loaded and clear ground found", false);
                return;
            }
            var top = (Building_ElevatorDown)GenSpawn.Spawn(ThingMaker.MakeThing(carDef), cell, map, Rot4.North);
            top.SetFaction(Faction.OfPlayer);
            Map b1 = StrataPocketMapOpen.OpenNow(top);
            var b1Landing = top.exit as Building_ElevatorUp;
            r.Check("elevator opens or joins B1", b1 != null && b1Landing != null && b1Landing.Spawned);
            if (b1Landing == null || !b1Landing.Spawned)
            {
                return;
            }
            IntVec3 b1CarCell = CellFinder.StandableCellNear(b1Landing.Position, b1, 2f,
                c => c != b1Landing.Position && c.GetEdifice(b1) == null);
            if (!b1CarCell.IsValid)
            {
                r.Check("room for a second car beside the B1 landing", false);
                return;
            }
            var b1Car = (Building_ElevatorDown)GenSpawn.Spawn(ThingMaker.MakeThing(carDef), b1CarCell, b1, Rot4.North);
            b1Car.SetFaction(Faction.OfPlayer);
            Map b2 = StrataPocketMapOpen.OpenNow(b1Car);
            var b2Landing = b1Car.exit as Building_ElevatorUp;
            r.Check("second car opens or joins B2", b2 != null && b2 != b1 && b2Landing != null && b2Landing.Spawned);
            if (b2Landing == null || !b2Landing.Spawned)
            {
                return;
            }
            r.Info($"altitudes: surface {StrataDepth.Altitude(map)}, B1 {StrataDepth.Altitude(b1)}, B2 {StrataDepth.Altitude(b2)}");
            r.Check("second car stands within shaft reach of the B1 landing",
                b1Car.Position.DistanceTo(b1Landing.Position) <= StrataExpressElevator.ShaftReach);

            List<(Map floor, MapPortal board)> floors = StrataExpressElevator.ShaftFloors(b2Landing);
            r.Info("floors reachable from the B2 landing: " + string.Join(", ", floors.Select(f => f.floor.ToString())));
            r.Check("shaft from B2 reaches B1 and the surface",
                floors.Any(f => f.floor == b1) && floors.Any(f => f.floor == map));

            // Riding up needs no power, so it can run without wiring anything.
            FloodFillerFog.FloodUnfog(CellFinder.StandableCellNear(b2Landing.Position, b2, 3f), b2);
            shaftRider = SpawnAnimal("Cat", b2Landing.Position, b2);
            shaftTarget = map;
            if (shaftRider == null)
            {
                r.Check("test cat spawned on B2", false);
                return;
            }
            StrataExpressElevator.SetManualTarget(shaftRider, map, StrataExpressElevator.ManualTargetExpiry);
            List<MapPortal> hops = StrataExpressElevator.PlanRide(shaftRider, b2Landing);
            r.Check($"ride from B2 to the surface goes through 2 cars ({hops.Count})", hops.Count == 2);
            r.Check($"ride takes {StrataExpressElevator.RideTicks(hops.Count)} ticks (90 + 25)",
                StrataExpressElevator.RideTicks(hops.Count) == 115);
            r.Check("a cat with no trip rides one floor only",
                StrataExpressElevator.PlanRide(SpawnAnimal("Cat", b2Landing.Position, b2), b2Landing).Count <= 1);
            r.Check("B2 landing offers to extend the shaft down",
                StrataExpressElevator.ExtensionDef(b2Landing, -1) == carDef);
            r.Check("surface car offers no extension down (it already goes down)",
                StrataExpressElevator.ExtensionDef(top, -1) == null);
            Order(shaftRider, b2Landing);
            r.Info("sent a cat from B2 to the surface in one ride");
        }

        private static void OpeningChecks(Map map, Report r)
        {
            ThingDef towerDef = StrataThingDefOf.Strata_StairsBuildUp;
            if (towerDef == null || !TryFindClearRect(map, towerDef.size, out IntVec3 cell, 20))
            {
                r.Check("tower stairwell def loaded and clear ground found", false);
                return;
            }
            var tower = (Building_StairsBuildUp)GenSpawn.Spawn(ThingMaker.MakeThing(towerDef), cell, map, Rot4.North);
            tower.SetFaction(Faction.OfPlayer);
            Map sky = StrataPocketMapOpen.OpenNow(tower);
            r.Check("tower opens or joins a roof deck", sky != null && StrataMapUtility.IsUpperLevel(sky));
            if (sky == null)
            {
                return;
            }

            // A deck cell on the edge of open sky, and a spot on the ground just past it.
            IntVec3 edge = IntVec3.Invalid;
            IntVec3 open = IntVec3.Invalid;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(tower.exit?.Position ?? sky.Center, 25f, true))
            {
                if (!c.InBounds(sky) || !c.Standable(sky) || c.GetEdifice(sky) != null)
                {
                    continue;
                }
                foreach (IntVec3 dir in GenAdj.CardinalDirections)
                {
                    IntVec3 far = c + dir * 3;
                    if (IsOpenSky(sky, c + dir) && IsOpenSky(sky, c + dir * 2) && IsOpenSky(sky, far))
                    {
                        IntVec3 ground = StrataLevelCoords.Translate(far, sky, map);
                        if (ground.InBounds(map) && ground.Standable(map) && !map.roofGrid.Roofed(ground))
                        {
                            edge = c;
                            open = ground;
                            break;
                        }
                    }
                }
                if (edge.IsValid)
                {
                    break;
                }
            }
            r.Check("found a deck edge over open ground", edge.IsValid);
            if (!edge.IsValid)
            {
                return;
            }

            Pawn shooter = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            ThingDef gunDef = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            if (gunDef != null)
            {
                shooter.equipment.DestroyAllEquipment();
                shooter.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(gunDef));
            }
            GenSpawn.Spawn(shooter, edge, sky);
            Verb verb = StrataCrossLevelCombat.GetRangedVerb(shooter);
            Pawn target = SpawnAnimal("Muffalo", open, map, wild: true);
            r.Check("shooter with a gun and a target spawned", verb != null && target != null);
            if (verb == null || target == null)
            {
                return;
            }
            Teleport(target, open, map);
            bool clear = StrataCrossLevelCombat.CanFireFrom(sky, edge, target, verb, out StrataCrossLevelCombat.GapShot shot);
            r.Check("deck edge can shoot a target just past the edge", clear);
            if (clear)
            {
                r.Info($"round comes onto the ground at {shot.entryCell}, target at {target.Position}");
                r.Check("entry cell is open ground on the target's floor",
                    shot.entryCell.InBounds(map) && !map.roofGrid.Roofed(shot.entryCell));
            }

            // A wall on the ground between the opening and the target blocks the shot.
            if (clear && shot.entryCell != target.Position)
            {
                IntVec3 between = GenSight.PointsOnLineOfSight(shot.entryCell, target.Position)
                    .FirstOrDefault(c => c != shot.entryCell && c != target.Position);
                if (between.IsValid && between != default && between.GetEdifice(map) == null && between.Standable(map))
                {
                    Thing wall = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog), between, map);
                    r.Check("a wall on the ground in the way blocks the shot",
                        !StrataCrossLevelCombat.CanFireFrom(sky, edge, target, verb, out _));
                    wall.Destroy();
                }
                else
                {
                    r.Info("no cell between opening and target to test a wall");
                }
            }

            // A target under solid deck can't be hit from above.
            IntVec3 under = IntVec3.Invalid;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(edge, 12f, false))
            {
                if (!c.InBounds(sky) || IsOpenSky(sky, c))
                {
                    continue;
                }
                bool solidAround = GenRadial.RadialCellsAround(c, 3f, true).All(n => n.InBounds(sky) && !IsOpenSky(sky, n));
                IntVec3 ground = StrataLevelCoords.Translate(c, sky, map);
                if (solidAround && ground.InBounds(map) && ground.Standable(map))
                {
                    under = ground;
                    break;
                }
            }
            if (under.IsValid)
            {
                Teleport(target, under, map);
                r.Check("target under solid deck can't be shot from the deck",
                    !StrataCrossLevelCombat.CanFireFrom(sky, edge, target, verb, out _));
            }
            else
            {
                r.Info("no ground under solid deck nearby to test");
            }

            // Cover next to the target, between it and the opening, counts.
            Teleport(target, open, map);
            if (StrataCrossLevelCombat.CanFireFrom(sky, edge, target, verb, out StrataCrossLevelCombat.GapShot again)
                && again.entryCell.DistanceTo(target.Position) >= 2f)
            {
                IntVec3 side = GenSight.PointsOnLineOfSight(target.Position, again.entryCell)
                    .FirstOrDefault(c => c != target.Position);
                ThingDef sandbags = DefDatabase<ThingDef>.GetNamedSilentFail("Sandbags");
                if (sandbags != null && side.IsValid && side != default && side.GetEdifice(map) == null)
                {
                    Thing bags = GenSpawn.Spawn(ThingMaker.MakeThing(sandbags, ThingDefOf.Cloth), side, map);
                    float block = CoverUtility.CalculateOverallBlockChance(target, again.entryCell, map);
                    r.Check($"sandbags beside the target give cover from the opening ({block:P0})", block > 0f);
                    bags.Destroy();
                }
            }
            shooter.Destroy();
            target.Destroy();
        }

        [DebugAction(Cat, "Shafts test: report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ShaftsReport()
        {
            var r = new Report("Shafts test report");
            DebugSettings.godMode = godModeBefore;
            int below = grandRiders.Count(p => p != null && p.MapHeld == grandBelow);
            foreach (Pawn p in grandRiders)
            {
                r.Info($"grand stairs cat: {Where(p)}");
            }
            r.Check($"cats went down the grand stairwell ({below} of {grandRiders.Count})",
                grandRiders.Count > 0 && below == grandRiders.Count);
            r.Info($"shaft cat: {Where(shaftRider)}");
            r.Check("shaft cat rode from B2 to the surface in one trip",
                shaftRider != null && shaftTarget != null && shaftRider.MapHeld == shaftTarget);
            r.Finish();
        }

        [DebugAction(Cat, "Shafts test: raids", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RaidsTest()
        {
            Map surface = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            var r = new Report("Shafts test: raids");
            Faction enemy = Find.FactionManager.RandomEnemyFaction(allowHidden: false, allowDefeated: false,
                allowNonHumanlike: false);
            r.Check("found an enemy faction", enemy != null);
            if (enemy == null)
            {
                r.Finish();
                return;
            }
            foreach (LevelGraph.LevelLink link in LevelGraph.ReachableLevels(surface))
            {
                Map floor = link.map;
                bool deck = StrataMapUtility.IsUpperLevel(floor);
                if (!deck && !StrataMapUtility.IsUnderground(floor))
                {
                    continue;
                }
                if (link.depth != 1)
                {
                    continue;
                }
                if (floor.mapPawns.FreeColonistsSpawnedCount == 0 && floor.listerBuildings.allBuildingsColonist.Count == 0
                    && link.arrivalCell.IsValid)
                {
                    IntVec3 start = CellFinder.StandableCellNear(link.arrivalCell, floor, 3f);
                    FloodFillerFog.FloodUnfog(start, floor);
                    // Far side of the open ground, so raiders have room to arrive away from them.
                    IntVec3 home = GenRadial.RadialCellsAround(start, 30f, true)
                        .Where(c => c.InBounds(floor) && c.Standable(floor) && !c.Fogged(floor)
                            && floor.reachability.CanReach(start, c, PathEndMode.OnCell, TraverseMode.PassDoors))
                        .DefaultIfEmpty(start)
                        .Last();
                    r.Info($"colonist placed {home.DistanceTo(start):F1} cells from the stairs");
                    Pawn settler = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                    GenSpawn.Spawn(settler, home, floor);
                    r.Info($"put a colonist on the empty {floor} so raiders have someone to reach");
                }
                else
                {
                    r.Info($"{floor}: {floor.mapPawns.FreeColonistsSpawnedCount} colonists, {floor.listerBuildings.allBuildingsColonist.Count} colony buildings");
                }
                int before = floor.mapPawns.SpawnedPawnsInFaction(enemy).Count;
                StrataRaidArrival.ForcedFloorForTest = floor;
                var parms = new IncidentParms
                {
                    target = surface,
                    faction = enemy,
                    points = 300f,
                    forced = true,
                };
                bool fired = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
                StrataRaidArrival.ForcedFloorForTest = null;
                int after = floor.mapPawns.SpawnedPawnsInFaction(enemy).Count;
                int pods = floor.listerThings.AllThings.Count(t => t is Skyfaller);
                string what = deck ? "roof deck" : "underground level";
                r.Info($"{what} {floor}: fired {fired}, raiders now {after - before}, drop pods falling {pods}, arrival {parms.raidArrivalMode?.defName}");
                r.Check($"raid came in on the {what}", fired && parms.target == floor && (after > before || pods > 0));
                r.Check($"raid lord is on the {what}",
                    floor.lordManager.lords.Any(l => l.faction == enemy));
            }
            r.Finish();
        }

        private static bool IsOpenSky(Map sky, IntVec3 c)
        {
            return c.InBounds(sky) && sky.terrainGrid.TerrainAt(c)?.defName == UpperDeckUtility.OpenSkyDefName;
        }

        private static void Teleport(Pawn pawn, IntVec3 cell, Map map)
        {
            if (pawn.Spawned)
            {
                pawn.DeSpawn();
            }
            GenSpawn.Spawn(pawn, cell, map);
        }

        private static string Where(Pawn pawn)
        {
            if (pawn == null)
            {
                return "none";
            }
            Map m = pawn.MapHeld;
            return m == null ? "not on a map" : $"{m} at {pawn.PositionHeld} ({pawn.CurJobDef?.defName ?? "no job"})";
        }

        private static void Order(Pawn pawn, Thing portal)
        {
            Job job = JobMaker.MakeJob(JobDefOf.EnterPortal, portal);
            job.playerForced = true;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static Pawn MakeAnimal(string kindName, bool wild = false)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
            return kind == null ? null : PawnGenerator.GeneratePawn(kind, wild ? null : Faction.OfPlayer);
        }

        private static Pawn SpawnAnimal(string kindName, IntVec3 near, Map map, bool wild = false)
        {
            Pawn pawn = MakeAnimal(kindName, wild);
            if (pawn == null
                || !CellFinder.TryFindRandomCellNear(near, map, 6, c => c.Standable(map) && !c.Fogged(map), out IntVec3 cell))
            {
                return null;
            }
            GenSpawn.Spawn(pawn, cell, map);
            return pawn;
        }

        private static readonly List<CellRect> usedRects = new List<CellRect>();

        private static bool TryFindClearRect(Map map, IntVec2 size, out IntVec3 result, int startRadius = 8)
        {
            if (usedRects.Count > 0 && Find.CurrentMap != map)
            {
                usedRects.Clear();
            }
            for (int radius = startRadius; radius < 70; radius += 4)
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(map.Center, radius, true))
                {
                    CellRect rect = GenAdj.OccupiedRect(c, Rot4.North, size).ExpandedBy(2);
                    if (usedRects.Any(u => u.Overlaps(rect)))
                    {
                        continue;
                    }
                    bool ok = true;
                    foreach (IntVec3 cell in rect)
                    {
                        if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map)
                            || cell.GetEdifice(map) != null || cell.GetFirstItem(map) != null
                            || map.roofGrid.Roofed(cell)
                            || !map.terrainGrid.TerrainAt(cell).affordances.Contains(TerrainAffordanceDefOf.Heavy))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok)
                    {
                        usedRects.Add(rect);
                        result = c;
                        return true;
                    }
                }
            }
            result = IntVec3.Invalid;
            return false;
        }
    }
}
