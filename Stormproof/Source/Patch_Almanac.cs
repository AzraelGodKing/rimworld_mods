using HarmonyLib;
using RimWorld;
using Verse;

namespace Stormproof
{
    [HarmonyPatch(typeof(GameConditionManager), nameof(GameConditionManager.RegisterCondition))]
    public static class Patch_Almanac_RegisterCondition
    {
        public static void Postfix(GameCondition cond)
        {
            if (cond?.AffectedMaps == null)
            {
                return;
            }
            foreach (Map map in cond.AffectedMaps)
            {
                MapComponent_Stormproof.For(map)?.NotifyCondition(cond, started: true);
                StormproofCompatApi.NotifyCondition(cond, map, started: true);
            }
        }
    }

    [HarmonyPatch(typeof(GameCondition), nameof(GameCondition.End))]
    public static class Patch_Almanac_EndCondition
    {
        public static void Prefix(GameCondition __instance)
        {
            if (__instance?.AffectedMaps == null)
            {
                return;
            }
            foreach (Map map in __instance.AffectedMaps)
            {
                MapComponent_Stormproof.For(map)?.NotifyCondition(__instance, started: false);
                StormproofCompatApi.NotifyCondition(__instance, map, started: false);
            }
        }
    }
}
