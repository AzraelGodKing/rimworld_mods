# Strata 4: RimWorld 1.7 compatibility matrix (AZR-486)

Checked 2026-11-23 from Steam Workshop version tags and comments. Re-check before each Strata release.

2026-12-16 in-game check on RimWorld 1.7.5028 with Strata 5.1.1 and VEF, Biomes! Caverns, Geological Landforms, DBH, DCH, Rimatomics, Rimefeller, VTE and Vehicle Framework loaded together: Strata's self-tests passed 39/39 and Strata logged no errors.
Strata's compat code is all gated on the other mod being loaded (reflection or soft patches), so a mod that is
missing on 1.7 costs nothing at runtime. Nothing is dropped yet: every row below still has a 1.6 version that
Strata 4 supports, and dropping code would break 1.6 players.

| Mod | Strata code | 1.7 status | Strata action |
| --- | --- | --- | --- |
| Vanilla Expanded Framework pipes | `VefPipeSystemBackend`, `VefPipeNetworkUtil` | Yes (1.7 tag, updated Nov 20) | Keep. 2026-12-16: the auto junction links to the level below. No VE pipe mod was loaded, so no fluid moved. |
| Vanilla Temperature Expanded (air-con) | `VteAcPipeBackend` | Yes, players report 1.7 bugs in VTE itself | Keep. 2026-12-16: the duct junction links to the level below and joins the local duct net. |
| Dubs Bad Hygiene | `DbhPlumbingBackend`, `Patch_DbhPullWaterFromShaftBuffer`, `GenStep_DbhGroundwater` | Yes (1.7 tag) | Keep. 2026-12-16: the plumbing junction links to the level below. Water flow tested: a wind pump and wells on the surface filled a tower there and a tower on B1 equally (49.5 L each after 4 in-game hours). The two nets reported identical totals, so DBH's own same-tile linking (see Dubs Central Heating) joins them as well as Strata's tie. |
| Dubs Central Heating | `DchPlumbingBackend` | Yes (1.7 tag) | Keep. 2026-12-16: heating and air-con junctions link and join their local nets. DCH also links pipe nets on maps that share a world tile, which includes Strata levels. Its code for that threw a NullReferenceException 5 times while the first level-below junction spawned, then stopped (DCH's bug, not Strata's). |
| Rimatomics | `RimatomicsCoolingBackend` | Yes (1.7 tag) | Keep. 2026-12-16: the coolant junction links to the level below. Coolant flow is untested (needs a reactor setup). |
| Rimefeller | `RimefellerPipelineBackend`, `Patches` (AZR-748) | Unclear: Workshop tags stop at 1.2, but AZR-748 found PipeType in the 1.7 DLL | Keep. 2026-12-16: the Workshop copy has a 1.7 folder. Crude and chemfuel junctions link and join their local nets. |
| Combat Extended | `StrataCombatExtendedSoftCompat` | No: the current Workshop copy still lists 1.6 only (checked 2026-12-16) | Keep (1.6). Gate is already "CE loaded". Can't be tested in the 1.7 test game. |
| Vehicle Framework | `VehicleFrameworkRoofDeckCompat` | Yes (1.7 tag) | Keep. 2026-12-16: Strata's hooks looked for `VehiclePathGrid` in sub-namespaces VF no longer uses, so nothing was patched on VF 1.7. Fixed in 5.1.1 (`Vehicles.VehiclePathGrid`). With Vanilla Vehicles Expanded, VF's path cost overlay shows roof deck cells passable for a dirt bike and open sky blocked (10000). |
| Biomes! Caverns | `BiomesCavernsUtility`, `GenStep_BiomesCavernFeatures` | Yes (1.6 and 1.7) | Keep. 2026-12-16: levels dug with Biomes! Caverns and Geological Landforms loaded generated without errors, as Biomes caverns with its glowing fungus (one harmless Biomes stalagmite scatter warning). |
| Darktorch floodlight | `Patches/Exhaust_Strata.xml` | Unclear (Workshop page not found) | Keep (XML patch is conditional). |
| Pick Up And Haul | `StrataPuahSoftCompat` | The original has no 1.7 tag. 1.7 forks exist: `sZe.PickUpAndHaul.1.7` and `worldleader.PickUpAndHaul` | 2026-12-16: Strata only knew the original package ids, so its compat was off with the forks. Fixed in 5.1.1 (any active package id containing PickUpAndHaul). With the sZe fork, colonists hauled 8 stacks from the surface to a roof deck stockpile, nothing left in inventories, no errors. The worldleader fork didn't show up in the test game's mod list. |
| Homesteader, Stormproof (sister mods) | `SisterModBridges`, `StormproofClient` | Ours, ship for 1.6 and 1.7 | Keep. |
| One bed to sleep with all | none (bed assign list only) | No (1.6 only). Polycule Edition: yes | Nothing to change. In-game spot check in AZR-646. |
| Multiplayer | not supported (AZR-488) | No (1.6 only) | Stays "not supported". |
| As Above So Below 1 and 2 | `incompatibleWith` in About.xml | Unclear (pages not found) | Keep the incompatibility. |
