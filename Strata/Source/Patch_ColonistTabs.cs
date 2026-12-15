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
            StrataColonyPawnsUtility.DrawLinkedColonistsToggle(ToggleRect(fillRect), __instance);
        }

        private const float ToggleWidth = 140f;
        private const float ToggleHeight = 24f;

        // The top band holds the time-assignment buttons on the left (vanilla draws them
        // in Rect(0, 0, 191, 65): one row of 95.5-wide cells) and vanilla's "Manage
        // areas" button on the right. Other mods add cells to the left strip (Date Night
        // adds one after Meditate), so sit right-aligned just left of Manage areas.
        private static Rect ToggleRect(Rect fillRect)
        {
            float y = fillRect.y + 4f;
            int cells = 4 + (ModsConfig.RoyaltyActive ? 1 : 0)
                + (ModsConfig.IsActive("azraelgodking.DateNight") ? 1 : 0);
            float stripRight = fillRect.x + 95.5f * cells + 8f;

            Rect areas = Patch_AllowedAreaHeaderRect.ButtonRect;
            if (Patch_AllowedAreaHeaderRect.Frame != Time.frameCount || areas.width < 1f)
            {
                return new Rect(stripRight + 8f, y, ToggleWidth, ToggleHeight);
            }

            float x = areas.x - 8f - ToggleWidth;
            if (x < stripRight)
            {
                // Not enough room for the label: keep just the checkbox.
                return new Rect(areas.x - 8f - ToggleHeight, y, ToggleHeight, ToggleHeight);
            }
            return new Rect(x, y, ToggleWidth, ToggleHeight);
        }
    }

    // Records where vanilla drew "Manage areas" this frame, so the Schedule tab's
    // Strata Levels toggle can sit beside it instead of on top of it.
    [HarmonyPatch(typeof(PawnColumnWorker_AllowedArea), nameof(PawnColumnWorker_AllowedArea.DoHeader))]
    public static class Patch_AllowedAreaHeaderRect
    {
        public static Rect ButtonRect;
        public static int Frame = -1;

        public static void Postfix(Rect rect)
        {
            // Same rect vanilla uses for the button.
            ButtonRect = new Rect(rect.x, rect.y + (rect.height - 65f), Mathf.Min(rect.width, 360f), 32f);
            Frame = Time.frameCount;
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
