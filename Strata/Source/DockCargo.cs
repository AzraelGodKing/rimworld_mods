using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Strata
{
    // Goods a pawn packed off a loading dock on the way to the stairs. They
    // ride in inventory (EnterPortal drops what is in the hands) as their own
    // stacks, never merged into the pawn's own meals or medicine, and are
    // dropped on the landing at the far end for that level's haulers.
    internal static class DockCargo
    {
        private struct Packed
        {
            public Thing thing;
            public int fromMapId;
        }

        private static readonly Dictionary<int, List<Packed>> packed = new Dictionary<int, List<Packed>>();

        // Pack what fits from the dock into the pawn's inventory. Returns
        // whether anything was taken. Goods that just arrived from 'dest'
        // stay on the pad, so the dock can't send them straight back
        // (AZR-750, same window as stair hauls in HaulBounceMemory).
        public static bool PackFromDock(Pawn pawn, Building_LoadingDock dock, Map dest = null)
        {
            if (pawn?.inventory == null || dock == null || !dock.Spawned)
            {
                return false;
            }
            bool any = false;
            List<Thing> held = dock.HeldThings();
            for (int i = 0; i < held.Count; i++)
            {
                Thing ground = held[i];
                if (ground == null || !ground.Spawned || ground.IsForbidden(pawn)
                    || !pawn.CanReserve(ground)
                    || (dest != null && HaulBounceMemory.WouldBounce(ground, dest)))
                {
                    continue;
                }
                int fit = HaulRelayCapacity.InventoryRoomFor(pawn, ground.def, ground.stackCount);
                if (fit <= 0)
                {
                    continue;
                }
                Thing part = ground.SplitOff(fit);
                if (!pawn.inventory.innerContainer.TryAdd(part, canMergeWithExistingStacks: false))
                {
                    GenPlace.TryPlaceThing(part, ground.Spawned ? ground.Position : dock.Position, dock.Map, ThingPlaceMode.Near);
                    continue;
                }
                if (part == ground)
                {
                    // The whole stack came off the pad.
                    dock.NotePickup(ground);
                }
                else
                {
                    dock.NotePickup(null);
                }
                Remember(pawn, part, dock.Map);
                any = true;
            }
            return any;
        }

        private static void Remember(Pawn pawn, Thing thing, Map from)
        {
            if (!packed.TryGetValue(pawn.thingIDNumber, out List<Packed> list))
            {
                list = new List<Packed>();
                packed[pawn.thingIDNumber] = list;
            }
            list.Add(new Packed { thing = thing, fromMapId = from.uniqueID });
        }

        public static bool Carrying(Pawn pawn)
        {
            return pawn != null && packed.ContainsKey(pawn.thingIDNumber);
        }

        // Stairs crossed: drop the dock goods on the landing.
        public static void NotifyArrival(Pawn pawn)
        {
            DropWhere(pawn, arrived: true);
        }

        // The stair trip ended. If it never crossed, put the goods down
        // where the pawn stands (beside the dock, usually).
        public static void NotifyTripEnded(Pawn pawn)
        {
            DropWhere(pawn, arrived: false);
        }

        private static void DropWhere(Pawn pawn, bool arrived)
        {
            if (pawn == null || !packed.TryGetValue(pawn.thingIDNumber, out List<Packed> list))
            {
                return;
            }
            if (pawn.inventory == null || pawn.Map == null || !pawn.Spawned)
            {
                return;
            }
            ThingOwner<Thing> inv = pawn.inventory.innerContainer;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Packed p = list[i];
                bool crossed = pawn.Map.uniqueID != p.fromMapId;
                if (!arrived && crossed)
                {
                    // Mid-hop job end on the far side; arrival drops it.
                    continue;
                }
                list.RemoveAt(i);
                if (p.thing == null || p.thing.Destroyed || !inv.Contains(p.thing))
                {
                    continue;
                }
                inv.TryDrop(p.thing, pawn.Position, pawn.Map, ThingPlaceMode.Near, out Thing dropped);
                dropped?.SetForbidden(false, warnOnFail: false);
                if (crossed)
                {
                    // AZR-750: dock deliveries get the same bounce guard as
                    // stair hauls, so they aren't hauled straight back.
                    HaulBounceMemory.NoteCarriedOff(dropped ?? p.thing, p.fromMapId);
                }
            }
            if (list.Count == 0)
            {
                packed.Remove(pawn.thingIDNumber);
            }
        }

        internal static void ResetSession()
        {
            packed.Clear();
        }
    }
}
