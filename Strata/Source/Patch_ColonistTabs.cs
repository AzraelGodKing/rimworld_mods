using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    [HarmonyPatch(typeof(MainTabWindow_Work), "Pawns", MethodType.Getter)]
    public static class Patch_WorkTabPawns
    {
        public static bool Prefix(ref IEnumerable<Pawn> __result)
        {
            if (!StrataColonyPawnsUtility.ShowLinkedColonists
                || !StrataColonyPawnsUtility.CanOfferLinkedColonistToggle(Find.CurrentMap))
            {
                return true;
            }
            __result = StrataColonyPawnsUtility.WorkTabPawns();
            return false;
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Work), nameof(MainTabWindow_Work.DoWindowContents))]
    public static class Patch_WorkTabLinkedColonistsToggle
    {
        public static void Postfix(MainTabWindow_Work __instance, Rect rect)
        {
            if (Event.current.type == EventType.Layout)
            {
                return;
            }
            StrataColonyPawnsUtility.DrawLinkedColonistsToggle(
                new Rect(rect.xMax - 150f, rect.y + 5f, 140f, 24f),
                __instance);
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Schedule), "Pawns", MethodType.Getter)]
    public static class Patch_ScheduleTabPawns
    {
        public static bool Prefix(ref IEnumerable<Pawn> __result)
        {
            if (!StrataColonyPawnsUtility.ShowLinkedColonists
                || !StrataColonyPawnsUtility.CanOfferLinkedColonistToggle(Find.CurrentMap))
            {
                return true;
            }
            __result = StrataColonyPawnsUtility.ScheduleTabPawns();
            return false;
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Schedule), nameof(MainTabWindow_Schedule.DoWindowContents))]
    public static class Patch_ScheduleTabLinkedColonistsToggle
    {
        public static void Postfix(MainTabWindow_Schedule __instance, Rect fillRect)
        {
            if (Event.current.type == EventType.Layout)
            {
                return;
            }
            // The top-right corner holds vanilla's "Manage areas" button (allowed-area
            // column header), so sit just right of the time-assignment buttons instead.
            // Vanilla draws those in Rect(0, 0, 191, 65): one row of buttons 95.5 wide
            // (Meditate only with Royalty).
            float selectorRight = 95.5f * (ModsConfig.RoyaltyActive ? 5 : 4);
            StrataColonyPawnsUtility.DrawLinkedColonistsToggle(
                new Rect(fillRect.x + selectorRight + 16f, fillRect.y + 4f, 140f, 24f),
                __instance);
        }
    }

    // Vanilla closes/reopens main tabs on map switch; refresh pawn tables if any
    // window survived (or was reopened with a stale cache in the same frame).
    [HarmonyPatch(typeof(MapInterface), nameof(MapInterface.Notify_SwitchedMap))]
    public static class Patch_NotifySwitchedMap_ColonistTabs
    {
        public static void Postfix()
        {
            StrataColonyPawnsUtility.NotifyCurrentMapChanged();
        }
    }
}
