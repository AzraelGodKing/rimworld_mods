using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // A drop-off pad beside the stairs. Haulers who would carry something to
    // another level leave it here instead; whoever takes those stairs next,
    // for any reason, packs what is on the pad and drops it at the far end.
    // Its own storage filter starts empty: it only takes what a stair haul
    // left here (consigned), unless the player ticks things to send.
    public class Building_LoadingDock : Building_Storage, IHaulDestination
    {
        // Past this many cells from any stairs the dock has nowhere to send to.
        public const float LinkRadius = 6.9f;

        // Nobody took these stairs for this long: haulers carry dock goods
        // across themselves so nothing waits forever on a quiet stairwell.
        public const int StaleTicks = GenDate.TicksPerHour * 6;

        private HashSet<Thing> consigned = new HashSet<Thing>();
        private int lastPickupTick = -1;
        private int lastStockTick = -1;

        // Building_Storage.Accepts is not virtual; storage code reaches it
        // through the interface, so re-implement that.
        bool IHaulDestination.Accepts(Thing t)
        {
            return Accepts(t) || (t != null && consigned.Contains(t));
        }

        public MapPortal LinkedPortal => LoadingDockUtility.PortalFor(this);

        // Goods have sat on the pad for a while and nobody took the stairs.
        public bool Stale
        {
            get
            {
                int since = System.Math.Max(lastPickupTick, lastStockTick);
                return since >= 0
                    && Find.TickManager.TicksGame - since > StaleTicks
                    && HeldThings().Count > 0;
            }
        }

        // wasEmpty: the pad held nothing before this stack; the wait clock
        // starts then.
        public void NoteStocked(Thing placed, bool wasEmpty)
        {
            if (placed != null)
            {
                consigned.Add(placed);
            }
            if (wasEmpty)
            {
                lastStockTick = Find.TickManager.TicksGame;
            }
        }

        public void NotePickup(Thing taken)
        {
            consigned.Remove(taken);
            lastPickupTick = Find.TickManager.TicksGame;
        }

        public void Unconsign(Thing thing)
        {
            consigned.Remove(thing);
        }

        // Goods on the pad, in place order.
        public List<Thing> HeldThings()
        {
            List<Thing> held = new List<Thing>();
            foreach (IntVec3 cell in AllSlotCellsList())
            {
                List<Thing> things = cell.GetThingList(Map);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i].def.EverHaulable && things[i] != this)
                    {
                        held.Add(things[i]);
                    }
                }
            }
            return held;
        }

        public bool HasRoomFor(Thing t)
        {
            foreach (IntVec3 cell in AllSlotCellsList())
            {
                if (cell.GetItemStackSpaceLeftFor(Map, t.def) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public IntVec3 FreeCellFor(Thing t)
        {
            foreach (IntVec3 cell in AllSlotCellsList())
            {
                if (cell.GetItemStackSpaceLeftFor(Map, t.def) > 0)
                {
                    return cell;
                }
            }
            return IntVec3.Invalid;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref consigned, "strataConsigned", LookMode.Reference);
            Scribe_Values.Look(ref lastPickupTick, "strataLastPickupTick", -1);
            Scribe_Values.Look(ref lastStockTick, "strataLastStockTick", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                consigned ??= new HashSet<Thing>();
                consigned.Remove(null);
                if (settings == null)
                {
                    // Saves from before 5.0.4 had the dock as a plain building.
                    settings = new StorageSettings(this);
                    if (def.building.defaultStorageSettings != null)
                    {
                        settings.CopyFrom(def.building.defaultStorageSettings);
                    }
                }
            }
        }

        public override string GetInspectString()
        {
            StringBuilder sb = new StringBuilder(base.GetInspectString());
            MapPortal portal = LinkedPortal;
            Map other = portal != null ? LevelGraph.OtherMapSafe(portal) : null;
            if (sb.Length > 0)
            {
                sb.AppendLine();
            }
            sb.Append(other != null
                ? "Strata_LoadingDock_SendsTo".Translate(StrataModderApi.LevelLabel(other)).Resolve()
                : "Strata_LoadingDock_NoStairs".Translate().Resolve());
            return sb.ToString();
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            MapPortal portal = LinkedPortal;
            if (portal != null)
            {
                GenDraw.DrawLineBetween(this.TrueCenter(), portal.TrueCenter());
            }
        }
    }

    public static class LoadingDockUtility
    {
        private static ThingDef dockDef;

        public static ThingDef DockDef => dockDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("Strata_LoadingDock");

        // Nearest level stairs within LinkRadius of the dock.
        public static MapPortal PortalFor(Building_LoadingDock dock)
        {
            return dock != null && dock.Spawned ? NearestPortal(dock.Position, dock.Map) : null;
        }

        public static MapPortal NearestPortal(IntVec3 cell, Map map)
        {
            if (map == null)
            {
                return null;
            }
            MapPortal best = null;
            float bestDist = float.MaxValue;
            List<Thing> portals = map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal);
            for (int i = 0; i < portals.Count; i++)
            {
                if (portals[i] is not MapPortal portal || !portal.Spawned || LevelGraph.OtherMapSafe(portal) == null)
                {
                    continue;
                }
                float dist = portal.OccupiedRect().ClosestCellTo(cell).DistanceTo(cell);
                if (dist <= Building_LoadingDock.LinkRadius && dist < bestDist)
                {
                    bestDist = dist;
                    best = portal;
                }
            }
            return best;
        }

        // Docks that send through this portal.
        public static IEnumerable<Building_LoadingDock> DocksFor(MapPortal portal)
        {
            if (portal == null || !portal.Spawned || DockDef == null)
            {
                yield break;
            }
            List<Thing> docks = portal.Map.listerThings.ThingsOfDef(DockDef);
            for (int i = 0; i < docks.Count; i++)
            {
                if (docks[i] is Building_LoadingDock dock && PortalFor(dock) == portal)
                {
                    yield return dock;
                }
            }
        }

        // A dock that can take t for a trip through portal, or null.
        public static Building_LoadingDock DockToStock(Pawn pawn, Thing t, MapPortal portal)
        {
            foreach (Building_LoadingDock dock in DocksFor(portal))
            {
                if (dock.Stale || dock.IsForbidden(pawn) || !dock.HasRoomFor(t))
                {
                    continue;
                }
                if (!pawn.CanReach(dock, PathEndMode.ClosestTouch, Danger.Some))
                {
                    continue;
                }
                return dock;
            }
            return null;
        }

        public static bool OnDock(Thing t)
        {
            return t != null && t.Spawned && t.Position.GetFirstThing<Building_LoadingDock>(t.Map) != null;
        }

        // On a dock waiting for someone to take the stairs.
        public static bool WaitingOnDock(Thing t)
        {
            if (t == null || !t.Spawned || DockDef == null)
            {
                return false;
            }
            Building_LoadingDock dock = t.Position.GetFirstThing<Building_LoadingDock>(t.Map);
            return dock != null && !dock.Stale && dock.LinkedPortal != null;
        }
    }

    public class PlaceWorker_NearStairs : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(
            BuildableDef def,
            IntVec3 center,
            Rot4 rot,
            Map map,
            Thing thingToIgnore = null,
            Thing thing = null)
        {
            return LoadingDockUtility.NearestPortal(center, map) != null
                ? AcceptanceReport.WasAccepted
                : (AcceptanceReport)"Strata_LoadingDock_MustBeNearStairs".Translate();
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, UnityEngine.Color ghostCol, Thing thing = null)
        {
            MapPortal portal = LoadingDockUtility.NearestPortal(center, Find.CurrentMap);
            if (portal != null)
            {
                GenDraw.DrawLineBetween(center.ToVector3Shifted(), portal.TrueCenter());
            }
        }
    }
}
