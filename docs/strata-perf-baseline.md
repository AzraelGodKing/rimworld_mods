# Strata performance baseline (AZR-471)

Measured 2026-12-16 with Strata's own probe (Mod options > Strata > Diagnostics > Start performance timing), the 5.1.1 code (built before the version bump, so the report still says `survshift-feeds-v1`), RimWorld 1.7.5028 on .NET 10.0.15.

## Setup

- A 1.7 colony save with Strata only (no other mods): the surface (250x250, 46 pawns and animals) and one excavated level B1 (250x250, 3 colonists). Gases, see-below and the 1.7 depth effects on.
- PC: RTX 4060 (8 GB), 64 GB RAM, 24 threads, Vulkan.
- About 3 minutes of real time, about 31,500 game ticks: 30 s at normal speed, the rest at top speed, viewing the surface.
- Not covered: 4+ levels, VEF pipes, shaft fluid ties, gravship stacks. Re-run on a larger save when one is available.

## Result

- **All Strata code together: 0.066 ms per game tick, 1.17% of real time** (inclusive time of the 255 timed methods).
- Subcore's profiler on the same save agrees: Strata patches and components were about 2% of a 500 ms sample at normal speed, and the game held 351 of 360 target TPS at top speed.
- The heaviest items are tiny per call but called very often: the cell temperature postfix (0.1 µs, 6.2 million calls), the underground outdoor-temperature prefix, the stairwell depth work stat postfix and the vacuum postfix.
- The play settings button row costs 16.8 µs a frame (the highest per-call cost on the UI side).
- `MapComponent_StrataShaderEffects.MapComponentUpdate` (1.7 depth effects): 1.3 µs a frame on average. Viewing B1, it didn't appear in Subcore's top 25.
- Not near the top: the gas overlay colour bake and `WorkRelayBoardBuilder`. The AZR-464 (Parallel partitioning, cancellation, Channel) and AZR-473 (flat `cellDensity`, `Vector256`) items that waited for this baseline are not worth doing yet.

## Raw probe report

```
[Strata] Perf probe report 2026-12-16 16:20:51 (survshift-feeds-v1, 10.0.15)
Span: 177.7 s real, 31548 game ticks. Methods timed: 255. Inclusive Strata time: 2082.4 ms = 0.066 ms per game tick, 1.17% of real time.
total ms | calls | avg us | max us | method
  544.73 | 6157763 |     0.1 |   5272 | GenTemperature.GetTemperatureForCell postfix (Patch_GenTemperature_GetTemperatureForCell_Air)
  181.69 | 1830013 |     0.1 |   3299 | Room.get_UsesOutdoorTemperature prefix (Patch_UndergroundUsesOutdoorTemperature)
  178.50 |   10613 |    16.8 |   3514 | PlaySettings.DoPlaySettingsGlobalControls postfix (Patch_PlaySettingsGlobalControls)
  106.06 |  951995 |     0.1 |   2420 | StatExtension.GetStatValue postfix (Patch_StairwellDepthWork)
   70.50 |  755533 |     0.1 |   2490 | VacuumUtility.GetVacuum postfix (Patch_VacuumUtility_GetVacuum_StrataLevels)
   55.22 |   10591 |     5.2 |    130 | SelectionDrawer.DrawSelectionOverlays prefix (Patch_SelectionOverlays_HideOtherFloors)
   48.22 |  305114 |     0.2 |    155 | SectionLayer_GroundBelow.Regenerate prefix (Patch_FaultGuardEntries)
   40.47 |   10591 |     3.8 |   2369 | MapDrawer.DrawMapMesh prefix (Patch_MapDrawer_DrawMapMesh_SeeBelow)
   39.96 |   26641 |     1.5 |     36 | PawnRenderer.ParallelGetPreRenderResults prefix (Patch_PawnRenderer_ParallelGetPreRenderResults_SeeBelow)
   37.02 |  108547 |     0.3 |   2359 | MapTemperature.get_OutdoorTemp postfix (Patch_GeothermalOutdoorTemp)
   34.49 |   63096 |     0.5 |   4555 | MapComponent_StrataGravshipUpperDeckSync.MapComponentTick
   32.95 |   79085 |     0.4 |     36 | GravshipUtility.GetPlayerGravEngine_NewTemp postfix (Patch_Gravship_GetPlayerGravEngine)
   31.68 |   63096 |     0.5 |    513 | MapComponent_CrossLevelThreatWatch.MapComponentTick
   31.42 |  126192 |     0.2 |    417 | AtmosphereMapComponent.MapComponentTick
   28.33 |   21182 |     1.3 |   2391 | MapComponent_StrataShaderEffects.MapComponentUpdate
   27.53 |  305114 |     0.1 |   2242 | SectionLayer_GroundBelow.Regenerate finalizer (Patch_FaultGuardEntries)
   27.06 |   63096 |     0.4 |   2506 | Map.MapPreTick prefix (Patch_MapPreTick)
   25.97 |   10591 |     2.5 |    130 | DynamicDrawManager.DrawDynamicThings postfix (Patch_DynamicDrawManager_DrawDynamicThings_SeeBelow)
   25.64 |   31548 |     0.8 |    415 | GameComponent_StrataWorkRelayBoard.GameComponentTick
   23.89 |   63096 |     0.4 |    382 | MapComponent_StrataRelayTick.MapComponentTick
   22.52 |   63096 |     0.4 |     57 | MapComponent_CrossLevelCombat.MapComponentTick
   20.45 |   31548 |     0.6 |    156 | WorldComponent_StrataGravshipStacks.WorldComponentTick
   20.39 |     125 |   163.1 |   1167 | JobGiver_Work.TryIssueJobPackage postfix (Patch_WorkRelay)
   17.51 |   50012 |     0.4 |     77 | JobGiver_BoardOrLeaveGravship.TryGiveJob prefix (Patch_BoardOrLeave_FindStackEngine)
   17.51 |   42364 |     0.4 |     62 | AtmosphereMapComponent.MapComponentUpdate
   17.11 |   63096 |     0.3 |   2739 | MapComponent_RaidPursuit.MapComponentTick
   16.26 |   63096 |     0.3 |   3474 | SteadyEnvironmentEffects.SteadyEnvironmentEffectsTick prefix (Patch_SteadyEnvironmentEffectsTick_Lightweight)
   15.51 |   89169 |     0.2 |   2076 | ThinkNode_JobGiver.TryIssueJobPackage finalizer (Patch_ThinkNodeJobGiver_TraverseParmsCompat)
   14.78 |   69452 |     0.2 |   1898 | ResourceCounter.GetCount postfix (Patch_ResourceCounter_GetCount)
   14.38 |   63096 |     0.2 |   2155 | WeatherDecider.WeatherDeciderTick prefix (Patch_WeatherDecider_Tick)
   14.36 |   26726 |     0.5 |     24 | PawnRenderer.GetDrawParms postfix (Patch_PawnRenderer_GetDrawParms_SeeBelow)
   13.32 |   63096 |     0.2 |     23 | WildAnimalSpawner.WildAnimalSpawnerTick prefix (Patch_WildAnimalSpawnerTick_Lightweight)
   13.14 |   63096 |     0.2 |     18 | MapComponent_StrataLevelKind.MapComponentTick
   12.94 |   79085 |     0.2 |     34 | GravshipUtility.PlayerHasGravEngine postfix (Patch_Gravship_PlayerHasGravEngineOnMap)
   12.73 |   42452 |     0.3 |    250 | AtmosphereMapComponent.MapComponentOnGUI
   12.14 |   21182 |     0.6 |     24 | MapComponent_SupportOverlay.MapComponentUpdate
   12.13 |   21226 |     0.6 |     56 | Targeter.ProcessInputEvents prefix (Patch_Targeter_CrossLevelTurret)
   12.08 |   63096 |     0.2 |     26 | MapComponent_MiningNoise.MapComponentTick
   11.95 |   24053 |     0.5 |     17 | Room.get_PsychologicallyOutdoors prefix (Patch_UndergroundPsychologicallyOutdoors)
   11.93 |   63096 |     0.2 |   1585 | MapComponent_StrataDeferredGen.MapComponentTick
(67 more methods with calls not shown)

```
