using HarmonyLib;
using Verse;

namespace Strata
{
    // RimWorld only auto-instantiates MapComponents declared in XML; register ours
    // on every map so the atmosphere simulation and raid pursuit always run.
    // Old saves deserialize a SmokeMapComponent, which IS an
    // AtmosphereMapComponent, so this never doubles up.
    [HarmonyPatch(typeof(Map), nameof(Map.FinalizeInit))]
    public static class Patch_Map_FinalizeInit
    {
        public static void Postfix(Map __instance)
        {
            StrataMapUtility.Invalidate(__instance);
            StrataLevelCoords.Invalidate();
            if (__instance.GetComponent<AtmosphereMapComponent>() == null)
            {
                __instance.components.Add(new AtmosphereMapComponent(__instance));
            }
            if (__instance.GetComponent<MapComponent_RaidPursuit>() == null)
            {
                __instance.components.Add(new MapComponent_RaidPursuit(__instance));
            }
            if (__instance.GetComponent<MapComponent_StrataRelayTick>() == null)
            {
                __instance.components.Add(new MapComponent_StrataRelayTick(__instance));
            }
            if (__instance.GetComponent<ShoringMapComponent>() == null)
            {
                __instance.components.Add(new ShoringMapComponent(__instance));
            }
            if (__instance.GetComponent<MapComponent_SupportOverlay>() == null
                && StrataMapUtility.IsUnderground(__instance))
            {
                __instance.components.Add(new MapComponent_SupportOverlay(__instance));
            }
            if (__instance.GetComponent<MapComponent_MiningNoise>() == null
                && StrataMapUtility.IsUnderground(__instance))
            {
                __instance.components.Add(new MapComponent_MiningNoise(__instance));
            }
            if (__instance.GetComponent<FloodMapComponent>() == null)
            {
                __instance.components.Add(new FloodMapComponent(__instance));
            }
            // Loaded maps already ran the component's FinalizeInit; a new one
            // added here runs it now to claim the kind picked during map gen.
            if (__instance.GetComponent<MapComponent_StrataLevelKind>() == null
                && (StrataLevelKinds.HasPending(__instance) || StrataMapUtility.IsUnderground(__instance)))
            {
                var levelKind = new MapComponent_StrataLevelKind(__instance);
                __instance.components.Add(levelKind);
                levelKind.FinalizeInit();
            }
            if (ModsConfig.OdysseyActive
                && __instance.GetComponent<MapComponent_StrataGravshipUpperDeckSync>() == null)
            {
                __instance.components.Add(new MapComponent_StrataGravshipUpperDeckSync(__instance));
            }
            if (ModsConfig.OdysseyActive
                && StrataGravshipUtility.IsGravshipLinkedLevel(__instance)
                && __instance.GetComponent<MapComponent_StrataProjectedSubstructure>() == null)
            {
                __instance.components.Add(new MapComponent_StrataProjectedSubstructure(__instance));
            }
            if (__instance.GetComponent<MapComponent_StrataDeferredGen>() == null
                && (StrataDeferredGenUtility.HasPending(__instance)
                    || StrataMapUtility.IsUnderground(__instance)
                    || StrataMapUtility.IsUpperLevel(__instance)))
            {
                __instance.components.Add(new MapComponent_StrataDeferredGen(__instance));
            }
#if RIMWORLD_1_7
            if (StrataMapUtility.IsUnderground(__instance)
                && __instance.GetComponent<MapComponent_StrataShaderEffects>() == null)
            {
                __instance.components.Add(new MapComponent_StrataShaderEffects(__instance));
            }
#endif
            if (StrataMapUtility.IsUpperLevel(__instance)
                && __instance.GetComponent<MapComponent_DepthDim>() == null)
            {
                __instance.components.Add(new MapComponent_DepthDim(__instance));
            }
            if (StrataMapUtility.IsUpperLevel(__instance)
                && __instance.GetComponent<MapComponent_WeatherSync>() == null)
            {
                __instance.components.Add(new MapComponent_WeatherSync(__instance));
            }
            if (StrataMapUtility.IsUpperLevel(__instance)
                && __instance.GetComponent<MapComponent_CrossLevelCombat>() == null)
            {
                __instance.components.Add(new MapComponent_CrossLevelCombat(__instance));
            }
            // Every colony / linked floor can be the viewed map that scans
            // siblings for off-view hostiles.
            if (__instance.GetComponent<MapComponent_CrossLevelThreatWatch>() == null
                && (__instance.IsPlayerHome
                    || StrataCrossLevelThreatNotify.IsLinkedFloor(__instance)))
            {
                __instance.components.Add(new MapComponent_CrossLevelThreatWatch(__instance));
            }
            StrataDeferredGenUtility.AttachPending(__instance);
            // Load heal: dug cells stuck fogged next to clear space (AZR-232 / AZR-349).
            Patch_FogBlockerRemoved_Underground.HealStuckDugFog(__instance);
        }
    }

    // When a pocket map is removed from the game (collapsed level, gravship underdeck
    // destroyed, etc.) prune its entry from the atmosphere's static pending-seed
    // dictionary so dead map IDs do not accumulate across the session.
    [HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
    public static class Patch_DeinitAndRemoveMap_CleanupAtmosphere
    {
        public static void Prefix(Map map)
        {
            if (map != null)
            {
                if (StrataModderApi.IsLevel(map))
                {
                    StrataModderApi.NotifyLevelRemoved(map);
                }
                AtmosphereMapComponent.RemovePendingSeeds(map.uniqueID);
                StrataVacuum.Notify_MapRemoved(map);
                StrataAtmosphereOverhaulSoftCompat.Notify_MapRemoved(map);
                StrataAirTemperature.ResetLookup();
                StrataMapUtility.Invalidate(map);
                StrataLevelCoords.Invalidate();
            }
        }
    }
}
