# Changelog

Player-facing release notes for Strata (Steam Workshop style).
**Version:** `5.4.0` in `About.xml` `modVersion`. Player.log: `[Strata] v5.4.0 loaded from ... (modified ...); grand-stairs-v1.` via `ModVersionLog.Write`.

**Build stamp:** each DLL logs the stamp as extra text after the path. Current stamp is `grand-stairs-v1` in `StrataBuildInfo.BuildStamp`.

## [Unreleased]

## [5.4.0]

Player-facing version **5.4.0**. Stamp `grand-stairs-v1`. No save changes. New defs `Strata_GrandStairsDown` / `Strata_GrandStairsUp` / `Strata_GrandStairsBuildUp` / `Strata_GrandBuildUpLanding` and `PawnsArrivalModeDef` `Strata_OtherFloorArrival`; new setting key `raidArrivalFloors` (default `SurfaceOnly`). Ideas taken from As above, So below 2 (described, not copied).

### Added
- **Grand stairwells** (`GrandStairs.cs`, 3x3, art in `Textures/Strata/Buildings/GrandStairsTop|Bottom`, made from the colony stair art with a second lane). Subclasses of the stairwell, tower stairwell and both landings, so opening, joining, power tie, seal, one-way switch, heat exchange and relays are unchanged. `Patch_EnterPortalRide` (postfix on `JobDriver_EnterPortal.MakeNewToils`) cuts the 90-tick enter wait to 45 and, in the arrival toil, lands the pawn on the least crowded free cell of the ring around the far landing (`StrataGrandStairs.SpreadArrivalCell`) instead of the first standable cell vanilla picks, which every arrival shared. Path cost 14.
- **Elevator shafts** (`StrataExpressElevator.cs`): colony elevators within 3.9 cells of the previous car's landing form a shaft. `PlanRide` follows the shaft from the boarded car toward the rider's floor (the `PortalRelayChain` trip's `DestMapId`, or a "Ride to..." order kept for 5000 ticks), one altitude step per car, stopping at any car that is unpowered, sealed, closed to the pawn, or whose floor can't reach the destination. The same patch stretches the wait to 90 + 25 per extra floor and spawns the pawn at the last car's landing, running that car's `OnEntered` (relay, dock, pursuit notifications). No express ride while carrying loading-dock goods. Gravship shafts are excluded. New `CompElevatorControls` gizmos: "Ride to..." (float menu of every floor the shaft reaches) and "Extend shaft down/up" (blueprint for the next car on the nearest free cell beside this one; research-gated).
- **Raids arrive on** setting (`RaidArrivalFloors.cs`, Threats tab). Prefix on `IncidentWorker_Raid.TryGenerateRaidInfo` for `IncidentWorker_RaidEnemy` only, skipped when arrival mode, strategy, spawn centre or quest is already set. Draws a floor from the surface (weight 2) and each linked deck (and, on Any floor, underground level) that has a colonist or 8+ colony buildings and a valid spot: a deck-edge cell beside open sky, or an underground cell beside natural rock, 18 cells (else 10) from colonists and able to reach the colony. The raid is still generated for the surface (pocket maps are off the world grid); the chosen floor waits in a `ConditionalWeakTable` keyed on the parms, and `Arrive` moves `parms.target` to it so the letter and lord belong to that floor. It uses `ImmediateAttack` and `Strata_OtherFloorArrival` (drop pods on decks for Industrial+ factions, otherwise spawn at the spot, with rubble and a collapse sound underground). Raid pursuit takes it from there.

### Changed
- **Cross-level fire needs a real opening** (`StrataCrossLevelCombat.CanFireFrom`). The old test only asked for open sky next to either end or in the first half of the line. Now the straight line from a shooter's eye (1.5 above its floor) to the target's middle (0.6) must cross the deck (4 up) over an open-sky cell that is unroofed below; a shooter may lean over the edge it stands at. Sight is checked on the upper map above the deck and on the lower map below it. Shooting up no longer needs the shooter's own cell unroofed; the line decides. `GapShot.entryCell` is where the round comes onto the target's floor: `Fire` spawns the projectile there (not 1-2 cells from the target) and rolls vanilla cover from that cell (`CoverUtility`), hitting the cover instead like `Verb_LaunchProjectile` does. Arc fire is unchanged.

## [5.2.0]

Player-facing version **5.2.0**. Stamp `ramps-v1`. No save changes. New defs `Strata_RampDown` / `Strata_RampUp`; new setting keys `largeAnimalsNeedRamps` (default true) and `rampBodySizeLimit` (default 2.0).

### Added
- **Excavated ramp** (`Strata_RampDown`, 2x3, `Building_RampDown : Building_StairsDown`): opens or joins the level below like an excavated stairwell (same `GeneratePocketMapInt` sibling join, research gate, deep-level work offset, power tie, seal, one-way switch, heat exchange). Path cost 20 vs 42 for stairs, 18000 work, 90 wood + 45 steel. Its bottom is `Strata_RampUp` (`Building_RampUp : Building_StairsUp`). Placeholder art in `Textures/Strata/Buildings/Ramp`.
- **Large animals need ramps** setting (Commuting tab, with a body size slider). `StrataRamps.TooBigFor` is checked inside `StairPassage.ClosedTo`, so every place that already honours the one-way switch (relay first-step choice via `PortalInAllowedArea`, drafted pathing, the Enter float menu, the `JobDriver_EnterPortal` fail check) also keeps big animals off stairs and elevators. Applies to all animals whoever owns them. Escape rule: a landing (`PocketMapExit`) on a floor with no ramp stays open to big animals, so pre-ramp saves never strand them.

### Removed (5.2.0)
- **Auto-tag known burners** setting: XML `Patches/Exhaust_Strata.xml` already tagged the same six vanilla/DLC defs the C# allowlist skipped, so the toggle did nothing and its "Off never scans other mods" text was wrong. Exhaust tagging is XML-only; the C# auto-patch class is gone. Old settings files still load (`autoTagExhaust` is read and ignored).
- Dead `CompCanaryCage.IsContained` (same as the base cage method, no callers) and the duplicate canary `PostExposeData` body. Canary saves still read `strataCagedBird`, the canary-only fields, and the legacy `strataCagedCanary` key.
- `StrataOffThreadWork` husk (flag + startup log after the job was removed). The atmosphere flag lives on settings; the verbose startup line is in `StrataBuildInfo`.

## [5.1.1]

Player-facing version **5.1.1**. Stamp `dock-bounce-v1`. No save changes. New setting key `depthEffectsHardwareChecked` (1.7 only, default false).

AZR-750, AZR-470, AZR-471, AZR-486

### Fixed
- **Loading dock bounce** (AZR-750, split from AZR-632): `DockCargo.DropWhere` records each delivery that crossed a level in `HaulBounceMemory` (new `NoteCarriedOff(Thing, int fromMapId)` overload), so the stair haulers won't carry it straight back. `PackFromDock` takes the destination map and leaves goods on the pad that just arrived from there; `Patch_EnterPortalDockPickup.DockFor` skips a dock whose only goods would bounce, so no pawn detours to it for nothing.
- **Pick Up And Haul on 1.7** (AZR-486): `StrataPuahSoftCompat` only knew the original package ids (`Mehni.PickUpAndHaul`, `Uuugggg.PickUpAndHaul`), so it stayed off with the 1.7 forks (`sZe.PickUpAndHaul.1.7`, `worldleader.PickUpAndHaul`). It now also turns on for any active package id containing `PickUpAndHaul`.
- **Vehicle Framework roof decks** (AZR-486): VF 1.7 has `VehiclePathGrid` in the root `Vehicles` namespace, and `VehiclePawn` no longer has `CanEnterCell` / `CanStandAt`, so `VehicleFrameworkRoofDeckCompat` patched nothing. It now also tries `Vehicles.VehiclePathGrid.CalculatedCostAt`, and exposes `PatchedHooks` for diagnostics.

### Changed
- **Depth effects start off on low-end hardware** (AZR-470, `StrataLowEndCheck`, 1.7 only): the first time an underground effect could draw, Strata reads `SystemInfo.graphicsMemorySize`, `systemMemorySize` and `processorCount`. Under 2048 MB video memory, 8192 MB RAM or 4 threads it turns off the vignette, caustics and shimmer and logs why. A value of 0 or less (engine can't tell) never counts as low-end. It runs once per settings file (`depthEffectsHardwareChecked`), so a player who turns the effects back on keeps them.

### Measured (AZR-471)
- Performance baseline in `docs/strata-perf-baseline.md`: Strata takes 0.066 ms per game tick, 1.17% of real time, on a 2-level 1.7 colony. `MapComponent_StrataShaderEffects.MapComponentUpdate` averages 1.3 µs a frame. Neither the gas overlay bake nor `WorkRelayBoardBuilder` is near the top, so the AZR-464 and AZR-473 items held for this measurement stay as they are.

## [5.1.0]

Player-facing version **5.1.0**. Stamp `survshift-feeds-v1`. No save changes.

### Added: Surveillance Shift cross-level camera feeds
`StrataSurveillanceShiftSoftCompat` (no dependency, reflection only, loads only with `ferny.SurveillanceShift`). SS video cables are the VEF pipe net `SS_VideoCableNet`, which `VefPipeNetDiscovery` already puts on the auto and omni shaft junctions. Each level still has its own PipeNet, so SS's same-net checks never crossed floors.
- A video net is joined to the net at the other end of every linked shaft junction whose `vef_auto_ss_videocablenet` tie is on at both ends (`JoinedNets`, flood fill, cached 60 ticks, cleared on session reset).
- `Building_Camera.PipeNetHasCameras`: also true for active cameras on joined nets (stations' and routers' `HasCameras`, the work giver and job fail checks).
- `Building_Camera.IsMonitored`: also true when a station or router on a joined net is being monitored, so the camera's FOV clears fog on its own level.
- `Building_SurveillanceRouter.IsBeingMonitored`: the tablet user may be on any level reachable from the router's level (`LevelGraph.ReachableLevels`).
- `Dialog_SurveillanceCameras` ctor: adds player cameras from every joined net. `AccessFeed` switches `CurrentMap` to the camera's level and jumps to it; `State.DrawFeedReturnButton` switches back to the feed's source level when "Stop viewing" reopens the list.
- Known limit: SS's Perspective Shift camera-lock check compares position only, so a camera at the same x,z on another level may also count as locked. That is SS behaviour on any multi-map setup.

## [5.0.4]

Player-facing version **5.0.4**. Stamp still `air-grid-v1` (unchanged from 5.0.0). Steam notes for this version also cover 5.0.1–5.0.3, which never had their own site headings.

### Fixed
- **Loading dock** — the dock is a drop-off pad by the stairs. When something is wanted on another level, haulers leave it on the pad instead of making the trip. Whoever takes those stairs next, for any reason, packs what is waiting and drops it on the far landing for that level's haulers. Works going up and going down. Build it within 6 tiles of stairs or an elevator; you can also tick things in its storage tab to send them across. If nobody uses the stairs for six hours, haulers carry the goods across themselves. Existing docks become pads with nothing ticked.
- **Stair hauls** carry a full armful again. They were cut down by the hauler's gear weight, so a colonist in armour could take only a handful of stone blocks per trip.
- The loading dock has its own look (a pallet with a crate and hazard stripes) instead of the cargo lift's.
- Colonists no longer ride the stairs back and forth for hours when work is blocked in two sealed-off parts of the same level (for example two walls with no wood). They went hungry because the trip kept pulling them off their meal. (5.0.3)
- A colonist who reaches a level and starts eating, sleeping or relaxing is no longer pulled off it to finish an errand route. (5.0.3)
- "Need batteries" no longer shows for a level whose solar or wind power is tied by a power shaft to batteries on another level. (5.0.2)
- No more "probably needs a StaticConstructorOnStartup attribute" warnings at startup for the support overlay, gas overlay and combined resources toggles. (5.0.1)

## [5.0.0]

Player-facing version **5.0.0** (`About.xml` `modVersion`). Stamp `air-grid-v1`. One release that also holds the unreleased 4.5.0 work. Old saves load; all new save keys are additive. New settings `vanillaGasBridge`, `vacuumBetweenLevels` and `perCellAir` (all default on; the Performance preset turns `vanillaGasBridge` and `perCellAir` off).

### Added: per-cell air (`perCellAir`, Natural gases on)
Modelled on Atmosphere Overhaul's systems and rates, written from scratch (no Overhaul code or art). Runs on Strata underground and upper levels and on player-home maps (`StrataAirGrid.MapEligible`), and never where Overhaul owns the air.
- **Grid** (`StrataAirGrid`): O₂ and CO₂ fractions per cell, stepped every 30 ticks on the main thread. Sleeping 8x8 blocks, diffusion 0.2 with 2 passes, face conductance = min of the two cells' pass (closed door 0.02, powered door 0.01, sealed portal and full-fill buildings 0). Sky cells relax 0.1 per step toward the map's target mix, unroofed map-edge cells are pinned to it, underground cells seep at `AtmosphericMix.NaturalReplenishRate`. While the grid runs, room-model O₂/CO₂ writes (`AddGasToRoom`, `ConsumeGasFromRoom`) go to the grid and readers (`DensityInRoom`, `EffectiveBreathDensity`, `BreathDensityFor`) read it. Saved as `strataAirO2`, `strataAirCO2` (ushort) and `strataAirStaleSeedPending`.
- **Stale air**: a newly generated level falls from normal air to 8% O₂ between 6 and 30 cells from the sky (BFS), 6% in sealed natural pockets; landing rooms by portals are left normal.
- **Breathing and plants** (`StrataAirGridLife`, every 60 ticks): 0.0245 m³ O₂ per pawn-hour scaled by `FoodFallPerTick / 2.6666667E-05`, CO₂ out at 0.85 (a cell is 5 m³). Roofed plants make O₂ (4.19e-7 per tick at full growth, daylight 0.25-0.8, glow ≥ 0.3, CO₂-limited) and respire 8.07e-8; `Plant.GrowthRate` is scaled by CO₂ / 0.00015. Under open sky every effect is 1%.
- **Fire**: fire factor (O₂ kPa − 13) / 8.3, 0.027 cell of O₂ per 150 ticks at full size; `Extinguish` damage below factor 0. Lit `CompRefuelable` + unpowered `CompHeatPusher` buildings burn as fires of `heatPerSecond / 64`.
- **Harm**: hypoxia below 10% O₂, CO₂ harm from 4%. New `Strata_ShortOfBreath` ("thin air", 3 stages) from 19% down to 10%.
- **Pressure** (`StrataAirPressure`): one value per room (1 = normal) over a mass-conserving per-cell array (`strataAirPressure`, ushort scaled to max 4). Flow through `RoomBorderOpenings` at 4 per step limited by capacity, wall seep 0.0012 per step, powered air sources add 2.4 per step up to 1.0, links to vacuum maps follow `room.Vacuum`. `StrataVacuum.For` reads 1 − pressure on grid maps.
- **Pressure illnesses** (`StrataAirPressureHarm`): ebullism below 63 hPa, high-pressure sickness above 3000 hPa, decompression sickness and barotrauma on fast changes past a tolerance of 1.6, oxygen toxicity above 500 hPa of O₂. Protection = 1 − `VacuumResistance`. Adaptation half-life 12 h, held as the hidden `Strata_PressureAdaptation`.
- **Explosions** (`Patch_Explosion_StartExplosion_Air`, explosive damage only): burns 35% of the O₂ in the radius and adds CO₂, adds radius² x 0.2 cells of air indoors, `Strata_BlastInjury` at 0.25 x strength and `Strata_Tinnitus` (chance 0.6 x strength, humanlikes).
- **Air temperature** (`StrataAirTemperature`): the game still decides each room's average; the grid moves half of each `GenTemperature.PushHeat` to the cells near the source, spreads it within the room and shifts the room back to `room.Temperature` each step. `GenTemperature.GetTemperatureForCell` returns the cell value.
- **Air movers** (`CompStrataAirMover`, every 60 ticks): `Strata_HouseholdFan` (15 W, circulate radius 4, 0.3), `Strata_WindupFan` (no power, radius 3, 0.15), `Strata_IndustrialBlower` (120 W, blows 8 cells, 0.4), `Strata_ExhaustFan` gains a through-wall mover (0.35, 0.5 cell of air per run while the back side has at least 80% of the front's pressure, plus `EqualizeTemperaturesThroughBuilding`), `Strata_VentilationShaft` (no power, 3x3 toward fresh air at 0.25, pressure toward 1 at 0.3). Gas pipe networks (`StrataAirDucts`) even out room O₂/CO₂ at `PipeInteriorFlow` and pull toward fresh air at `PipeOutdoorDrain` when they reach outdoors.
- **Storage** (`CompStrataAirStore`, `CompStrataAirMaker`, every 250 ticks): `Strata_AirTank` (250 m³), `Strata_OxygenTank` (60 m³), `Strata_AirCompressor` (150 W, 25 m³/h), `Strata_OxygenSeparator` (250 W, 0.5 m³/h of O₂ out of the room). Makers fill tanks of their kind on the same power net. Tanks have Auto (below 95% pressure or 19% O₂) / Hold / Release, saved as `strataAirStored` and `strataAirStoreMode`.
- **Gear** (`StrataAirGear`): `Strata_OxygenMask` (eye-cover layer, +0.04 O₂ per breath in thin air for 26750 ticks, refills from an oxygen tank within 2.9 cells; `strataMaskCharge`) and `Strata_OxygenCan` (ingestible or used from inventory below 12% O₂; `Strata_BottledOxygen` holds breath O₂ at 30% for 7500 ticks).
- **Game gases** on the grid thin the air per cell (blind smoke + tox gas + rot stink at the pawn's cell) instead of per room.
- **Alerts and thoughts** (`StrataAlerts`, `ThoughtWorker_StrataDeepBedroom`) read each pawn's own cell and use the grid thresholds (worry at 12% O₂ / 3% CO₂).
- **Other mods** (`StrataAirModSupport`, all by type name, none required): defs with thingClass `DubsBadHygiene.Building_CeilingFan` / `DubsCentralHeating.Building_CeilingFan` get a circulate mover (radius 3, 0.3); defs with `CompRoomUnit` or `CompRadiator` from either Dubs mod get one at radius 2.9, 0.2. Movers are run by the map every 60 ticks, not by the building's own tick. `VanillaGravshipExpanded.CompResourceTrader_OxygenPusher` counts in `StrataVacuum.IsPoweredAirSource`. Combat Extended: `Gas_BlackSmoke` things add `Smoke.density / 12800` to a cell's displaced air, and `ExplosionCE.StartExplosionCE` gets the same air postfix as `Explosion.StartExplosion` (counted once per explosion). Modern Notifications needs nothing: Strata's alerts are ordinary game alerts.
- **Atmosphere Overhaul**: movers, the shaft, oxygen tanks and the separator move Overhaul's oxygen (`TryGetOxygenPercent`, `AddOxygenPercentDelta`) on maps it owns. Air tanks and the compressor have no effect there (Overhaul keeps its own air volume); masks and cans are left to Overhaul's own breathing.

### Added (from 4.5.0)
- **Game gases between levels** (`VanillaGasBridge`): every 60 ticks, from the lower map of each unsealed Strata link (dig landing to its entrance, tower to its landing), 30% of the blind smoke and rot stink in the cells within 1.5 of the lower portal moves to the upper portal cell (`GasGrid.AddGas` with overflow), and 30% of the tox gas around the upper portal moves down. Deadlife dust is left alone: only the game's own spawn call records whose dead it raises. Runs whether or not Strata's own gases are on.
- **Fans on game gases**: an active `CompExhaustVent` takes `ventPower` of each game gas in its intake room within 4.9 cells of the intake and drops it on the exhaust cell, or discards it when the exhaust side is open air or a duct that reaches it.
- **Filters on game gases**: `CompProperties_GasScrubber.vanillaGases` (list of `GasType`). Spore filter clears rot stink, black-damp scrubber clears tox gas, within 4.9 cells, `scrubPerCycle` x 25 per run.

- **Oxygen and CO₂ hooks** (`StrataAirHooks`, Natural gases on, rooms where `AtmosphereVolumeUtility.AllowsBreathMetabolism`): each `Fire` uses `0.004 x fireSize` O₂ and adds `0.0035 x fireSize` CO₂ per cycle (scaled down in rooms over 64 cells); below 12% O₂ it takes `Extinguish` damage up to 12 per cycle. `EffectiveBreathDensity` for O₂ is cut by the share of the room the game's gases fill (blind smoke + tox gas + rot stink, sampled over up to 48 room cells, cached per tick), so alerts, thoughts and hypoxia all see it. A powered `Building_LifeSupportUnit` adds 0.008 O₂ and removes 0.008 CO₂ per cycle. Harm gain is multiplied by `1 - ToxicEnvironmentResistance` for pollutants and `1 - VacuumResistance` for hypoxia and CO₂; a fully protected pawn's hediff decays instead.
- **Vacuum between levels** (`StrataVacuum`, Odyssey active, setting `vacuumBetweenLevels`, default on): the game runs vacuum only on `Biome.inVacuum` maps, so Strata keeps a per-room vacuum (0-1) on its own levels, updated every 250 ticks with the game's `ExchangeRoomVacuum` rates (`1.0416666 x min(0.5 / (cells/100), 1)`). Each unsealed `PocketMapExit` whose entrance room has more vacuum (vanilla `Room.Vacuum` on a vacuum map, or Strata's on another level, so it chains down) pulls the landing room toward it and refills the other side by the same mass. Vacuum equalizes through open doors and vents (`RoomBorderOpenings`), seeps back 0.01 per run in rooms not being fed, and drops 0.2 per 100 cells per run for each powered `Building_LifeSupportUnit`, `CompOxygenPusher` or Strata oxygen pump. Postfixes on `Room.Vacuum` and `VacuumUtility.GetVacuum` report it (static early-out when no map has any), so the game's low-oxygen alert, `JobGiver_FindOxygen`, bed checks, region danger, fire, plant, gas dissipation and sound code all react. `VacuumExposure` is applied like `VacuumUtility.PawnVacuumTickInterval`; vacuum burns are not. Strata O₂ in `EffectiveBreathDensity` is cut by the same share. Saved as `strataVacuumCells` / `strataVacuumValues` (new keys, old saves load as no vacuum).
- **New buildings** (`Buildings_StrataAir.xml`): `Strata_OxygenCandle` (no power, chemfuel 3/day, flickable, small heat; `CompProperties_Exhaust.emitWhileFueled` emits the full 0.006 O₂ per cycle like a pump, and counts as an air source against vacuum) and `Strata_AirPurifier` (120 W; `CompGasScrubber` with no Strata gas and `vanillaGases` RotStink, ToxGas, BlindSmoke at `scrubPerCycle` 0.024, so 60% per second within 4.9 cells). Both reuse existing textures with a tint.
- **Inspect hints**: life-support emitters and Strata-gas scrubbers say "Strata's gas simulation for this is off" when the matching gas setting is off.

### Compatibility
- **Atmosphere Overhaul** (`acutus.AtmosphereOverhaul.release`, `StrataAtmosphereOverhaulSoftCompat`, reflection only): Overhaul simulates oxygen per cell on every map, skips `GasGrid.Tick`, and replaces fire, `Building_LifeSupportUnit.TickRare` and `PawnVacuumTickInterval`, with no option to turn its air off. Where `AtmosphereInterface.HasAtmosphere(map)` (held 250 ticks per map), `AtmosphereMapComponent.NaturalAirActive(map)` is false: Strata's O₂/CO₂/N₂/Ar are zeroed and skipped on that map as with Natural gases off (breathing, fires, life support, alerts, thoughts, canary, overlay, gravship tanks). Strata pollutants, `VanillaGasBridge` and `StrataVacuum` keep running. Every 60 ticks, for each unsealed link (`VanillaGasBridge.CollectOpenLinks`) with Overhaul on both maps, each pair of open cells in the 3x3 around the two portals evens out 15% of its O₂ difference (`AddOxygenPercentDelta`). A prefix on Overhaul's `AtmosphereMapComponent.SeedStaleAir` skips Strata underground and upper levels, so they start at the ambient 21% instead of 8% (6% in sealed built rooms). Active Strata O₂ emitters (pump, candle) and powered life support units off vacuum maps add `emissionPerCycle x 100 x 64` percent-cells per run over the open cells of their 3x3, capped at 21% per cell. O₂ emitters on those maps say they feed Overhaul; CO₂ pumps and scrubbers say Overhaul runs the air.

### Fixed
- **Gas airlocks and game gases**: the airlock is pass-through, so vanilla gas crossed it even when sealed. `SealedPortalCells` now also holds switched-on airlock cells, so `Patch_GasCanMoveTo` blocks them. Airlocks bump the seal version on spawn, despawn and flick.

### Changed
- **Performance: room border openings** (`RoomBorderOpenings`): doors, wall vents and airlocks on each room's border are found once per room ID (new rooms get new IDs; door/vent/airlock spawns bump an epoch) instead of walking every border cell in door flow, the outdoor-vent cluster and every ventilation check. Open/flick/seal state is still read live. Wall-vent name matching is cached per def.
- **Performance: ventilation per cycle**: `RoomIsProperlyVentilated` (asked per breath and per inflow) is held for the cycle.
- **Performance: ambient levels**: on the surface and upper decks, rooms with no pollutant skip door flow; their air is reset to the outdoor mix each cycle anyway.
- **Performance: overlay planes**: the per-cell density planes and overlay colours are filled only while the gas overlay is on for that map, and caught up when it is turned on. Before, the viewed map refilled them every cycle.
- **Performance timing**: the probe also times each atmosphere step (`RunAtmospherePrep`, `ProcessDoorFlow`, `AffectPawns`, `SmokeRiseUtility.ProcessMap`, and so on).
- **Cleanup**: removed `SmokeVentUtility.FindOpenVentAt` and `DoorLeadsOutdoors`, which nothing uses now.

## [4.4.1]

Player-facing version **4.4.1** (`About.xml` `modVersion`). Stamp `strata-cleanup-v1`. No save-format change.

- **RimWorld 1.7 reference** — the 1.7 DLL builds against the stable 1.7.5028 game reference instead of the 1.7.4998 unstable one. Every patch target still resolves.
- **Performance: stair arrivals** — each map's relay tick (haul deliveries, relay-chain arrivals, drafted portal routes) looked up every pending pawn id by scanning every pawn on every map, for every map, every tick. It only ever acts on a pawn that is on the ticking map, so it now scans that map only. With several levels open this cuts the scan by the number of maps.
- **Performance: need-break trace** — the trace line written when a colonist drops work for a need break ran four need checks and built a string even with tracing off. It is now built only while verbose logging is on.
- **Cleanup** — removed the all-maps pawn lookup the relay tick no longer uses, and unused `using` lines.

## [4.4.0]

Player-facing version **4.4.0** (`About.xml` `modVersion`). Stamp `heat-shimmer-v1`. No save-format change.

AZR-470

### Added
- **Heat shimmer (1.7)** (`MapComponent_StrataShaderEffects.DrawShimmer`, `StrataHeatShimmer.frag.glsl`, ShaderDef `Strata_HeatShimmer`, setting `heatShimmer`, default on): the last AZR-470 depth effect. Underground levels only. A map-sized mask (rescanned every 2500 ticks like the caustics mask) marks unfogged `Strata_MagmaPool` cells at full heat and a 3-cell soft disc around `Strata_MagmaVent`, `Strata_GeothermalTap` and `SteamGeyser`; the shader draws rising, sideways-wobbling warm bands additively at queue 3050 on the Gas altitude. It is a haze, not a refraction: a scene-grab distortion pass is not available to mod shaders on Waylith without engine hooks. Off = nothing built or drawn.

## [4.3.0]

Player-facing version **4.3.0** (`About.xml` `modVersion`). Stamp `perf-probe-v1`. No save-format change.

AZR-471 AZR-463 AZR-462 AZR-473 AZR-464

### Added
- **Performance probe** (`StrataPerfProbe`, Mod options > Diagnostics): opt-in timing for the AZR-471 baseline, on 1.6 and 1.7, without Dubs Performance Analyzer. Start patches a timing prefix (`Priority.First`) and postfix (`Priority.Last`) onto every Strata `MapComponent`/`GameComponent`/`WorldComponent` tick, update and OnGUI, and onto every prefix, postfix and finalizer owned by a `azraelgodking.strata*` / `azrael.strata*` Harmony id. Stop unpatches them and writes the top 40 methods (total ms, calls, avg and max µs, inclusive) to Player.log and `Logs/StrataPerf.log`. Nothing is patched while it is off. Counters use `Interlocked`, since some patched methods run on render workers. Loading another save stops it and writes the report. Tiny patch methods the JIT already inlined into a patched vanilla method may not show.

### Changed
- **`[UnsafeAccessor]` on 1.7** (AZR-462, `GameAccess`): private fields read on hot paths (`ReservationManager.map` / `reservations` in every cross-floor `CanReserve`, `Thing.mapIndexOrState` / `positionInt` in cross-floor job probes, `Section.layers` and `MapDrawer.sections` every see-below frame) are `UnsafeAccessor` externs in the net10 build and Harmony `FieldRef`s in the net472 build, with one call shape. New ModChecks test `UnsafeAccessorNames` fails CI when an accessor in a built 1.7 DLL names a member its target type does not declare in the 1.7 Krafs refs.
- **Cross-floor job probe** (`CrossFloorJobScan`): `ThinkNode_JobGiver.TryGiveJob` is called through an open-instance delegate instead of `MethodInfo.Invoke` with a new argument array per probe.
- **Gas clouds** (AZR-473, `AtmosphereMapComponent.CloudFor`): get-or-add uses `CollectionsMarshal.GetValueRefOrAddDefault` on .NET 10, one hash lookup instead of two.

### Not changed, on purpose
- AZR-473 flat `cellDensity`: gas planes are only allocated for gases present, so a flat cell × gas array would use about 10x the memory. `Vector256` blending waits for a probe report that shows the overlay bake near the top.
- AZR-464 `Parallel` partitioning, `CancellationToken` and `Channel` for the work board: its worker job is one pass over a byte array, stale results are already dropped by `workVersion` and the 600-tick age check, and `CancelMap` drops a removed map's job. Revisit only if the probe shows `WorkRelayBoardBuilder` near the top.

## [4.2.3]

Player-facing version **4.2.3** (`About.xml` `modVersion`). Stamp `haul-bounce-v1`. No save-format change.

AZR-632

### Fixed
- **Cross-floor haul ping-pong** (`WorkGiver_HaulAcrossLevels`, `LevelDemand`, `HaulBounceMemory`): a hard shortfall pull (bill, construction, refuel) carried the whole stack (`CountForStairHaul`), so a level short of 10 steel got 75, and the 65 extra was exported back to better storage on the source floor by the priority-upgrade or "needs haul" path. Three changes:
  - A hard shortfall pull now carries `min(capacity, HardMissingOn)`.
  - `LevelDemand.NoteCommitted` lowers the cached destination shortfall and the source floor's `hardSpare` as soon as a hauler takes the job. Before, every idle hauler answered the same shortfall within the 250-tick cache, and several stacks could leave a floor that needed them.
  - `HaulBounceMemory`: the thing carried through a stair by `JobDriver_HaulToLevel` remembers its source floor for 15000 ticks, and automatic cross-floor hauls skip sending it back there. Forced (prioritised) hauls and hard shortfalls on the source floor still go. Not saved; cleared by `StrataSessionReset`.

## [4.2.2]

Player-facing version **4.2.2** (`About.xml` `modVersion`). Stamp `need-grace-v1`. No save-format change.

AZR-747 AZR-748 AZR-749

### Fixed
- **Stair loop on food trips** (`FoodTripMemory`): `PawnRelay.HasFoodFor` counted food vanilla would never let a colonist eat (corpses, raw food when not starving, items the food policy forbids). On a lower floor `Patch_FoodRelay` sent hungry pawns up for it, vanilla `JobGiver_GetFood` found nothing, and `JobRelay.TryHold` sent them straight back down for work, every few seconds. `HasFoodFor` now applies those rules, and a food trip that ends with no food job (`Patch_FoodRelay` postfix within 600 ticks of a Food arrival) blocks food trips by that pawn to that floor for 5000 ticks.
- **Low needs no longer stall all work** (`NeedsBreak`): `JobRelay.Apply` discarded every work result, local ones included, while any need (usually joy) read low, so pawns wandered for hours when vanilla found no joy source. A need break now lasts 1250 ticks and only continues while the pawn keeps starting need jobs (eat, sleep, joy, meditate). Outside the emergency work node a local vanilla job is kept.
- **Verbose logging trace** (`StrataTrace`): with Verbose logging on, every colonist job start/end, stair relay (with the Strata caller) and relay arrival is written to `Logs/StrataTrace.log` next to Player.log.
- **Null WorkGiver classes no longer throw every job tick** (AZR-747): when a `WorkGiverDef` has no `giverClass` (XML names a type the loaded DLL does not contain — the Workshop 4.2.0 1.7 package did this for `Strata_DeepSurvey`), `WorkGiverDef.get_Worker()` throws `ArgumentNullException` and pawns stop taking jobs. Strata now drops those defs from each work type's giver list once at startup and uses a null-safe worker lookup in work relay / ordered-job code. Log one warning per def. This does not replace shipping a matching 1.7 DLL; use Workshop **4.2.1+** (or the GitHub `Strata-v4.2.1` zip). ModChecks `XmlClassTypes` still fails CI if a built versioned DLL is missing an XML type.
- **Surface lakes no longer get the underwater light pattern** (AZR-749): with **Water caustics (1.7)** on, the moving caustics overlay was drawn on every unfogged water cell of every map, so surface lakes, rivers, shallow/deep water and marsh were covered too. `MapComponent_StrataShaderEffects.WriteWaterMask` now marks ordinary water only on underground levels, as the setting description says; flood water still gets caustics on any level.
- **Rimefeller shaft junctions load without XML errors** (AZR-748): Strata patched `Rimefeller.CompProperties_Pipe` with `<mode>Crude</mode>` / `<mode>Fuel</mode>`, but `Rimefeller.PipeType` only has `Oil` (Workshop DLLs 1.0–1.7). Defs now use `Oil`; crude vs chemfuel transfer still uses the matching `PipelineNet` APIs.
- **Session caches on load:** `StrataStorageSoftCompat.ResetCaches` (per-map export fail cooldowns) now runs in `StrataSessionReset`, so a new load cannot inherit timers from the previous game. Nested resets already done by `PawnRelay.ResetSession` and `StrataCrossLevelCombat.ResetSession` are no longer listed twice, and the unused `StrataPuahSoftCompat.ResetCaches` is gone.

### Removed
- Accidental `graphify-out/` tool cache (about 900 JSON files) from the repo; it is now gitignored.

## [4.2.1]

Player-facing version **4.2.1** (`About.xml` `modVersion`). Stamp `floor-orders-v1`. No save-format change.

### Fixed
- **RimWorld 1.7 Workshop DLL:** the 4.2.0 Workshop upload still contained the pre-4.0 `1.7/Assemblies/Strata.dll` (`portal-keep-v1`). It was missing `WorkGiver_StrataDeepSurvey`, `JobDriver_StrataDeepSurvey`, `GenStep_StrataLevelKind`, `CompMagmaVent`, `PlaceWorker_OnMagmaVent`, and `CompLostDiary`, so those defs failed at startup and `WorkGiverDef.get_Worker()` threw `ArgumentNullException` while pawns looked for jobs. The GitHub `Strata-v4.2.0` zip already had the matching .NET 10 DLL. 4.2.1 is that assembly, with the package version bumped so Workshop replaces the old file.

## [4.2.0]

Player-facing version **4.2.0** (`About.xml` `modVersion`). Stamp `floor-orders-v1`. Additive save change only: stair ends load as open. Ideas taken from how Seamless Pockets treats pocket maps; no code from it.

AZR-743 AZR-744 AZR-745

### Added
- **Select and order across floors** (`CrossFloorSelection`, `CrossFloorDraftedMove`, setting `crossLevelSelectionEnabled`, default on): `MapInterface.Notify_SwitchedMap` keeps selected colony pawns that can use level portals and stand on a floor linked to the new view. `Selector.SelectInternal` selects such a pawn in place instead of switching maps (portrait single-click; double-click still jumps), and a shift-add on the viewed floor keeps the linked ones. `SelectionDrawer.DrawSelectionOverlays` leaves out selected things on other floors (see-below ones still draw). Drafted move for a pawn on another floor (`PawnCanGoto` / `PawnGotoAction`, the single-pawn "Go here" option and `MultiPawnGotoController.RecomputeDestinations`) becomes a `ForcedOrder` stair trip that stays drafted and ends in a Goto to the clicked cell; shift-clicks on the same floor queue more stops.
- **Gatherings across floors** (`CrossFloorGatherings`, setting `crossLevelGatheringsEnabled`): when `ThinkNode_JoinVoluntarilyJoinableLord` finds nothing on the pawn's map, it looks at linked floors (rituals excluded, `RitualTravel` handles those) at most every 300 ticks per pawn and relays the pawn there with `RelayPurpose.Joy`; vanilla adds them to the lord on arrival.
- **Fuel from another floor** (`RefuelAcrossLevels`, setting `crossLevelRefuelEnabled`): `RefuelWorkGiverUtility.CanRefuel` passes when only local fuel is missing and a linked floor has a reachable stack; `RefuelJob` then sends the pawn there, `PortalRelayChain` hands the arrival to `RefuelAcrossLevels.TryFinishFetch` (HaulToLevel back), and `TryStartHaulDelivery` refuels that building first. A failed fetch cools down for 2500 ticks per building.
- **One-way stair ends** (`CompStairPassage`, injected on every Strata portal def next to `CompStrataShaftLink`, saved as `strataClosedToColony`): "Allow going through" toggle per end. Closed ends are skipped by `StrataPawnUtility.PortalInAllowedArea` (so `LevelGraph.BestFirstStep` and every relay), `DraftedPortalPathing` detours, the vanilla Enter gizmo and float-menu option, and any `JobDriver_EnterPortal` fails into them. Applies to player-faction pawns not in a mental state.

### Fixed
- **Hungry pawns keep their work trip when there is no food** (AZR-744): `NeedsBreak.WantsFood` only looked at the food level, so a hungry pawn arriving on a work floor dropped the trip even with nothing to eat anywhere. Hunger now also requires food to be findable on this floor or a linked one.
- **Pick Up And Haul keeps personal supplies** (AZR-743): cross-floor `TryDeliverInventory` dropped every haulable in inventory (medicine, drugs, packed food). It now unloads only items tagged in the haul mod's `CompHauledToInventory` set, still by reflection with no hard dependency.
- **Materials for a local build get carried:** `Strata_HaulToLevel` with both targets on the pawn's map stayed treated as a cross-floor order, and a discarded other-floor work scan left the stack reserved. Same-floor hauls stay local, and failed scans release reservations before the job is pooled.
- **Babysitters pick the baby up before climbing:** `JobDriver_BringBabyToLevel` no longer fails the carry toil before `TryStartCarry` finishes.
- **RimWorld 1.7 Workshop DLL matches 4.2.0** (AZR-745): an earlier Workshop pack shipped a pre-4.0.0 `1.7/Assemblies/Strata.dll`, so magma vents, lost diaries, level kinds and Deep Survey threw missing-type errors at startup while 1.6 was fine. The GitHub release zip ships a 1.7 DLL built from the same source. The Workshop item uploaded from the local tree still had the old DLL; 4.2.1 replaces it. ModChecks `XmlClassTypes` now also checks element-text type names (`<compClass>`, `<placeWorkers><li>`, …) so CI catches the mismatch.

## [4.1.0]

Player-facing version **4.1.0** (`About.xml` `modVersion`). Stamp `deep-survey-v1`. Additive save change only: old saves load with no survey.

### Added
- **Deep Survey:** a powered seismograph has a "Survey below" gizmo. A researcher (Research work type, `WorkGiver_StrataDeepSurvey`, about 2500 work at research speed 1) works the console, and the result is locked for the next level under the deepest dig-down level of that colony stack: level kind (`StrataLevelKinds.PickForDepth`), rich ore grade and gas grade. It shows in the seismograph inspect pane and next to that level in the Levels tab.
- The dig uses the locked roll: `GenStep_StrataLevelKind` claims it (`DeepSurvey.TryClaim`), `GenStep_RichOreNodes` adjusts its node count (low = 1, high = one more), and `GenStep_HiddenChambers` uses the gas grade (low = none, moderate = 1 to 2, high = 3 or more chambers). The magma layer still wins at its depth, and a surveyed flooded or lost-floor kind falls back to standard if that kind was turned off since.
- Saved: `GameComponent_StrataDeepSurvey` (`strataDeepSurveys`, one record per stack) and the seismograph's `strataSurveyRequested` / `strataSurveyWork`. New `JobDef` and `WorkGiverDef` `Strata_DeepSurvey`; new `Strata_DeepSurvey_*` keyed strings (English text in the Chinese and Russian files for now).

## [4.0.3]

Player-facing version **4.0.3** (`About.xml` `modVersion`). Stamp `load-order-v1`. No save-format change.

### Fixed
- **Data loaded with a save was wiped right after loading:** `StrataSessionReset.Run()` ran in a `Game.FinalizeInit` postfix, but RimWorld runs `Map.FinalizeLoading` → `Map.FinalizeInit` (map components) and every spawn / `PostLoadInit` hook before `Game.FinalizeInit` (checked in the 1.7.4998 game DLL). So statics filled during load were cleared again: `StrataLevelKinds` (a magma, flooded or lost-floor level read as standard after loading, for example magma levels fell back to the normal geothermal temperature) and `StrataCagedBirdRegistry` (caged birds counted as loose and took room gas harm). The reset now runs as a prefix on `Game.LoadGame` and `Game.InitNewGame`, before any map loads. `CompShaftFluidTie.ResetSession` is a plain clear again.
- **Tripped power shafts kept their last transfer** (3.12 review item 7): when the power-shaft fault guard trips, `CompPowerShaft.HoldAllIdle` sets every shaft back to its own base load, so no free power or phantom drain stays on either net.
- **Generic cross-floor scan pawn state** (3.12 review item 10, setting default off): a probe on another floor now restores `priorityWork` (JobGiver_Work clears player-prioritized work it can't find on that floor) and `nextMoveOrderIsWait` unless the probe returns the job.

### Changed
- `StartsWith` / `EndsWith` on def names use `StringComparison.Ordinal` (9 sites).
- Low-oxygen alert checks only the rooms colonists stand in instead of every room on the map; dropped a redundant upper-level check in the oxygen and CO2 alerts.

## [4.0.2]

Player-facing version **4.0.2** (`About.xml` `modVersion`). Stamp `hot-path-cache-v1`. No save-format change: every cache below is rebuilt on load.

### Performance
- **Gas past sealed portals:** `GasGrid.GasCanMoveTo`'s postfix no longer walks the cell's things with three `defName.StartsWith` per building. New `SealedPortalCells` keeps a per-map set of cells under sealed Strata portals, rebuilt when `LevelGraph.Epoch` (portal spawn/despawn) or a seal changes (`CompStairwellControl` toggle or `Unseal` call `SealedPortalCells.Notify_SealChanged`).
- **Gas pipe networks:** `GasPipeUtility.ForEachNetwork` caches each map's networks and rebuilds them only when a `Building_GasPipe` spawns or despawns, instead of scanning `AllThings` and flood-filling every atmosphere cycle. `CollectNetwork` is now breadth-first, so a long pipe run cannot overflow the stack.
- **Shaft fluid:** `ShaftFluidBackend.IsActive` is resolved once (`ComputeIsActive`) instead of calling `ModLister.GetActiveModWithIdentifier` on every pulse and inspect. `CompShaftFluidTie` keeps a per-map list of spawned ties, so a failed Dubs Bad Hygiene `PullWater` no longer scans every artificial building.
- **Odyssey check:** `StrataGravshipUtility.OdysseyActive` (34 call sites, including the `MapTemperature.OutdoorTemp` postfix) uses the game's cached `ModsConfig.OdysseyActive`.
- **Sister-mod patches:** the root cellar rot patch (`CompRottable.TickInterval`) and the irrigated soil patch (`Plant.GrowthRateFactor_Fertility`) have `Prepare()`, so they are not applied, or fault-guard wrapped, without Homesteader or Wellspring.
- **Loading dock bonus:** `HaulRelayCapacity.NearDock` (used by `MassUtility.Capacity` and `Pawn.TicksPerMove`) returns at once on maps without a loading dock.
- **Fault guard:** `CompPowerShaft.CompTick` and `CompSumpPump.CompTick` guard themselves in code; they are no longer wrapped by a Harmony prefix and finalizer on every tick.
- **Thing lookups by id:** six copies of find-by-id that each walked `AllThings` are replaced by `StrataThingLookup`, which remembers the last hit per id while it is still spawned.
- **Alerts:** "Caravan goods below" now throttles on real time (the dialog pauses the game), reads the dialog's map through a cached field ref instead of `Traverse`, and stops at the first valuable item. "Canary warning" reads only things of canary-cage defs instead of every colony building.
- `CrossFloorReserve.CanReserve` reuses one list instead of allocating per call. Ordinal string compares in `HaulRelayCapacity`, `SisterModBridges` and `CompShaftFluidTie`.

## [4.0.1]

Player-facing version **4.0.1** (`About.xml` `modVersion`). Stamp `dead-code-v1`. No save-format change. 4.0.0 was never released, so the Workshop notes in `About/changelog.txt` still cover all of Strata 4.

### Removed
- Unused members with no caller in the repo: `AtmosphericMix.NitrogenFraction`, `CompCageFoodStorage.InnerContainer`, `CompCagedBirdBase.ContainedBird`, `CompCanaryCage.ContainedCanary` / `HasLiveCanary`, `CompPowerShaft.LastTransferWatts` / `MaxTransferWatts`, `FloodMapComponent.AnyFlooded`, `CompGravshipHeatsink.StoredHeat` / `MaxHeat`, `CompGravshipOxygenTank.MaxStored`, `StrataDeferredCellClear.HasWork`, `JobDriver_StrataCrossLevelAttack.AttackTarget`, `LevelExcavationUtility.SurfaceWorkToBuild`, `CompShaftFluidTie.LinkEnabled`, `VefPipeNetworkUtil.IsAvailable`, `VefPipeSystemBackend.EqualizeWant`, `StrataLevelCap.MaxOffset`, `StrataStorageSoftCompat.AdaptiveStorageActive` (and its id), `WorkRelaySignals.UnregisterWorkSeekingJobGiverMarker`, `StrataBelowSelection.lastClickThingId`.
- About 80 unused `using` lines, 11 dead assignments, and 11 private-method parameters nothing read.
- Kept on purpose: `StrataModderApi` (public API), Harmony `Prepare` / `TargetMethods`, debug actions, and game-required constructor parameters.

## [Unreleased]

- Docs: dropped dangling links to the deleted `Strata/V4_ROADMAP.md`.

## [4.0.0]

Player-facing version **4.0.0** (`About.xml` `modVersion`). Stamp `storm-surge-v1`. No save-format change. The shader work was first numbered 4.1.0; it ships together with the rest of Strata 4 as 4.0.0.

AZR-468, AZR-469, AZR-470, AZR-458, AZR-484, AZR-467, AZR-496, AZR-503

### Added (RimWorld 1.7 only)
- **Strata shaders:** `1.7/Defs/ShaderDefs/Strata_Shaders.xml` declares `Strata_BelowMask`, `Strata_GasOverlay`, `Strata_Caustics` and `Strata_DepthVignette`. Their GLSL 450 is in `1.7/Shaders/Strata` and follows vanilla 1.7.4998 conventions: `StrataOverlay.vert.glsl` is a copy of vanilla `Transparent.vert.glsl`; material uniforms are in set 2, binding 0 with `@color`/`@default` annotations; `_MainTex` is at set 2, binding 1; the `InstanceTransforms.glsl` include sits behind `INSTANCED`. Every file compiles to SPIR-V with `glslangValidator`, with and without `INSTANCED`. `Source/Render17` (`#if RIMWORLD_1_7`) holds `StrataShaders17` (material from a `ShaderDef`, `_StrataParams` = time / map size / motion, per-draw render queue) and `StrataMapTexture` (one RGBA32 texel per cell, bilinear, one quad over the map, uploaded only when its data changes). If a shader fails to load, Strata logs one warning and falls back to the 1.6 drawing.
- **See-below** (AZR-468): the lower level's section meshes are drawn with `Graphics.DrawMesh(..., renderQueue)`, so the 1.6 per-(material, queue) copies are gone on 1.7. The hole mask is a map texture drawn by `Strata_BelowMask` (soft bilinear edges) instead of a per-cell quad mesh. It refreshes on the same view and interval rules as before.
- **Gas overlay** (AZR-469): the per-cell overlay colours (`Color32`) go into a map texture once per atmosphere rebuild, never per frame. `Strata_GasOverlay` samples them bilinearly with a slow, low-frequency drift and a soft density ripple. Colours and the legend are unchanged, and `CellBoolDrawer` stays as the fallback.
- **Depth effects** (AZR-470): `MapComponent_StrataShaderEffects` on underground levels. It draws a depth vignette (a screen-edge darkening that grows with depth, from 20% to a maximum of 55%) and water caustics (a moving additive light pattern on unfogged water and flood cells, from a mask rescanned every 2500 ticks). Each has a Visuals setting (`depthVignette`, `waterCaustics`, both on by default), and nothing is built while a setting is off.

### Added (with Stormproof 2.0.0)
- **Storm surge floods** (AZR-503): with Stormproof 2.0.0, its `StormSurgeIntensity` (0 to 1 from surface rain, lightning weather and ion storms) grows seep floods on levels without a running sump pump. A flood seep incident is up to twice as big (up to 28 cells, within 4.5 cells instead of 3.5 when it needs the room), and a flooded level's rise pulse floods up to twice the cells, never fewer than the existing heavy-rain doubling. `FloodUtility.AnyPumpRunning` and `FloodUtility.StormSurgeAbove` are shared by both. Without Stormproof nothing changes.
- **Shared hazard board** (AZR-503): an underground seismograph also shows the surface weather, how long it holds (from Stormproof's forecast) and the storm surge. Keys `Strata_Seismograph_SurfaceWeather`, `Strata_Seismograph_SurfaceWeatherNow`, `Strata_Seismograph_StormSurge` (EN/RU/CN). Stormproof's forecaster messages are global already, so underground players see them without a mirror.
- **Stormproof compat API** (AZR-496): the freight-lift brownout reads `StormproofCompatApi.BrownoutFor` through the shared `Common/Sibling/StormproofClient.cs` (delegates bound once, fail-open) instead of finding `MapComponent_Stormproof` by name and reflecting on every call. `Source/StormproofBrownout.cs` is gone.

### Checked
- **Transpilers on 1.7** (AZR-458): `Dialog_BeginRitual.CreateRitualRoleAssignments` still reads `FreeColonistsAndPrisonersSpawned` once, and `Designator_Build.ProcessInput` still calls `ListerThings.ThingsOfDef` once (decompiled from the 1.7.4998 rev1299 game DLL).

### Not done
- Heat shimmer near magma and geothermal taps. It needs a scene-grab distortion pass (`SceneGrabDeclaration`), which needs an in-game test before it ships.
- Seeing two or more levels down (the see-below stretch goal).
- Folding the flat depth dim into the shader. The depth dim is for upper decks, and the vignette is for underground levels.

### Changed
- **Strata 4 ships for 1.6 and 1.7.** Azrael decided on 2026-11-05 not to freeze 1.6. This replaces the earlier plan of "1.7-only, with 1.6 frozen at 3.8.x". One source tree builds two DLLs: `1.6/Assemblies` (net472, Krafs 1.6, Harmony 2.x) and `1.7/Assemblies` (net10.0, Krafs 1.7, Harmony 3.x), which `LoadFolders.xml` already picks per game version. Defs, Patches, Textures and Languages stay shared at the root. Code that only exists in .NET 10 goes behind `#if NET9_0_OR_GREATER` (or a `using` alias), so the 1.6 build still compiles. `pack_mod.sh` already puts both DLLs into the zip.
- The 4.0 line covers 3.12.1 through 3.19.2 (stair hold, modder API v2, settings tabs, logic tests, travel cost, magma layer, flooded level, lost floor, buried chambers fix, .NET 10 build, save compat guard).
- **Dead leftovers:** dropped unused `StrataLevelCoords.RootMap`, `OffsetInSource`, `FootprintInSource`, and `LevelRoleUtility.SortLinksForWork` (plus its private `PreferredWorkRole` / `Consider` / `CookingWork`). None were on `StrataModderApi`, XML, Harmony, tests, or sister-mod reflection. No player-facing change.

## [3.19.2]

Player-facing version **3.19.2** (`About.xml` `modVersion`). Stamp `save-compat-v1`. No save-format change.

AZR-485 (static part)

### Checked
- **3.8.3 saves against the current source:** every `Scribe_*.Look` key and every saved class (`MapComponent`, `GameComponent`, `WorldComponent`, `IExposable`) that 3.8.3 wrote is still read; 64 keys and classes were added since, none renamed or removed. No defName was removed since 3.8.3 either, so saved things all still resolve. `StrataSettings` only gained fields, which fall back to their defaults. No migration code is needed yet.

### Tests
- `SaveCompatTests` reads `SavedKeys-3.8.3.txt` (the 156 keys and 30 classes in 3.8.3) and fails if the source stops reading any of them. A deliberate rename goes on its `Migrated` list together with code that reads the old name (34 tests).

### Still to do in game
- Load real 3.8.x saves (multi-level colony with gases, gravship stack, shaft fluid ties, a pawn mid-trip, prisoners on another floor) on 1.7, then save and reload.

## [3.19.1]

Player-facing version **3.19.1** (`About.xml` `modVersion`). Stamp `offthread-v1`. No save-format change.

AZR-464, AZR-473 (the parts that do not need the profiler)

### Changed
- **Cave plans run inline:** `StrataCavernPlan.RunOnWorker` queued the plan on the ThreadPool and then blocked the main thread until it finished, so it gave no parallelism, only a hand-off. `GenStep_CarveWarren` and `GenStep_CarveVault` now call `PlanWarren` / `PlanVault` directly. Same seed, same cave.
- **Overlay colour cache is `Color32[]`:** 4 bytes a cell instead of 16 (about 3 MB less on a 250×250 level with gas).
- **`System.Threading.Lock`** guards the off-thread work board on .NET 10 (a `using` alias falls back to `object` on net472).
- **Pending gas seeds are cleared on game load** (`AtmosphereMapComponent.ResetSession`), so seeds keyed by a map ID from the last game cannot land on a new map with the same ID.

### Tests
- `SeededRandomTests`: `System.Random(seed)` on CoreCLR matches a copy of the .NET Framework algorithm for `Next`, `Next(max)`, `Next(min, max)` and `NextDouble`, so 1.6 (Mono) and 1.7 (CoreCLR) carve the same caves (33 tests).

### Not done, and why
- **Flattening `cellDensity` to one `float[]`:** gas planes are allocated only for gases that are present. A flat cell × gas array would allocate every gas for every cell, about 10 times the memory on a typical level. That would need a profiler run first (AZR-471).
- **`Vector256` overlay fill, `CollectionsMarshal` cloud updates, `Parallel.For` partitioning and `CancellationToken` for the work board:** the board's worker job is a single pass over a byte array, and the ticket asks to measure first. Left for the AZR-471 baseline.

## [3.19.0]

Player-facing version **3.19.0** (`About.xml` `modVersion`). Stamp `net10-v1`. No save-format change.

AZR-461 (Strata part), AZR-488

### Changed
- **1.7 build on .NET 10:** `Strata.1.7.csproj` now targets `net10.0` against `Krafs.Rimworld.Ref` `1.7.4998-unstable` (the Waylith / CoreCLR game) and `Lib.Harmony` `3.0.0-rc.4`, instead of building a second net472 DLL from the 1.6 refs. The whole source tree compiles against 1.7 with no changes. Strata builds net10 only for 1.7 (no dual net472/net10 build), as the Strata 4 plan says. `build-mods.yml` and `release-publish.yml` install the .NET 10 SDK next to .NET 8.
- **Multiplayer:** not supported (AZR-488, option B). Stated in `About.xml`, the Steam description and the README.

## [3.18.1]

Player-facing version **3.18.1** (`About.xml` `modVersion`). Stamp `buried-chambers-v1`. No save-format change.

### Fixed
- **Hidden chambers and rich ore nodes were buried:** `GenStep_SolidRock` only lays a terrain and roof shell and defers the rock (`DeferMineablesVar`, filled by `StrataRockFillScheduler` in a long event after map gen). `GenStep_HiddenChambers` (order 300) carved chambers in that empty shell and spawned geysers and deep gas vents, which the fill then covered with rock, and its gas seeds never found a room. `GenStep_RichOreNodes` (order 330) found no host rock, so it placed nothing. On deferred levels both now hand their work to `StrataDeferredGenUtility.ScheduleAfterRockFill`, which runs after the fill. The landing spot is captured at gen time. Non-deferred generators run as before.

## [3.18.0]

Player-facing version **3.18.0** (`About.xml` `modVersion`). Stamp `nav-paths-v1`. No save-format change.

AZR-479

### Changed
- **Region path cost** (AZR-479, part 2): `LevelPathSearch.FromMap` / `FromCell` take an optional leg cost. In game, `LevelWalkCost.Between` asks the pathfinder (`FindPathNow`, `PassDoors`, touch) for the walk from one portal's landing to the next portal, in cells (`TotalCost / 13`), and returns infinity when it cannot be reached, so a landing in a walled-off room no longer counts as a route. Cached per portal pair for 2500 ticks; `ReachableLevels` and `CostAfter` caches now also expire after 2500 ticks, because walls change without the topology changing. Straight line before the game is playing. New test for a blocked leg (26 tests).

### Added
- **Drafted orders across several floors** (AZR-479, part 3): `DraftedPortalPathing.TryFindDetour` also looks for the return stair on floors past the exit's floor (`LevelGraph.ReachableLevels` from the exit's landing, never back through the start floor), scored with that route's cost. On each arrival the route takes `BestFirstStep` toward the return stair's floor until it is there, then carries on as before. Saved routes resume the same way (`FindPortalAnywhere`).

## [3.17.0]

Player-facing version **3.17.0** (`About.xml` `modVersion`). Stamp `lost-floor-v1`. No save-format break: the level-kind component gains the lost floor anchor and a found flag.

AZR-476

### Added
- **Lost floor** (AZR-476), built now for Strata 4, on the level kinds from 3.15.0.
  - **Pick:** a fresh dig-down level at B2 or deeper that is not the magma layer or flooded has an 8% chance to be `StrataLevelKind.LostFloor` (under the `specialLevelsEnabled` setting).
  - **Rooms:** on the first tick, `StrataCavernPlan.PlanVault` (3 to 4 rooms, radius 4.2 to 5.6 so the thick roof holds) is planned at least 45 cells from the landing. It is only used if every planned cell and its neighbours are still rock, so the floor is sealed and fogged until a miner breaks in. Floors use the host rock's smoothed terrain.
  - **Contents:** five `Strata_LostDiary` pages (a Read gizmo opens each entry), 3 to 5 desiccated Ancients corpses, insect hives with megascarabs and spelopedes on a depth-scaled point budget, and reward loot in the last room.
  - **Discovery:** a letter fires the first time the first room is unfogged. The story and the letter teach the mining-noise rule.
  - New diary art. Keyed (story text) and DefInjected text in English, ChineseSimplified and Russian.

Not tested in game yet.

## [3.16.0]

Player-facing version **3.16.0** (`About.xml` `modVersion`). Stamp `flooded-level-v1`. No save-format break: the level-kind component gains a saved lake-cell list.

AZR-475

### Added
- **Flooded level** (AZR-475), built now for Strata 4, on the level kinds from 3.15.0.
  - **Pick:** a fresh dig-down level at B2 or deeper (never the magma layer) has a 20% chance to be `StrataLevelKind.Flooded`. New setting `specialLevelsEnabled` (default on).
  - **Lake:** on the level's first tick a chain of 4 to 6 basins (radius 4 to 5.5, inside thick-roof support reach) is carved into the rock at least 22 cells from the landing: deep water inside, shallow at the shore. The cells are saved so the seep knows where the lake is.
  - **Seep:** every 2500 ticks with no powered `Strata_SumpPump` anywhere on the level, 3 standable cells next to the lake or the existing flood become flood water (`FloodMapComponent`, so sump pumps drain them as before). Doubled while the surface weather's rain rate is 1 or more, which covers Stormproof and other storm mods without a hard dependency. Stops at 500 flooded cells.
  - **Drowning:** every 250 ticks, downed or in-bed pawns on flood water gain `Strata_Drowning` (lethal at 1, recovers 4 per day out of the water).
  - **Fishing (Odyssey):** at startup the underground biome borrows the temperate forest's fish types and fish population, so lake water bodies have fish.
  - **Homesteader:** `Wellspring_DrawWater` and `Wellspring_DrawWaterDeep` bills on a well whose map has a flooded level directly below yield twice the water.
  - Letter on arrival. Keyed and DefInjected text in English, ChineseSimplified and Russian.

Not tested in game yet.

## [3.15.0]

Player-facing version **3.15.0** (`About.xml` `modVersion`). Stamp `magma-layer-v1`. No save-format break: adds one saved map component (`MapComponent_StrataLevelKind`), old saves load as before.

AZR-474

### Added
- **Magma layer** (AZR-474): the bottom-of-the-world dig endpoint, built now for Strata 4.
  - **Level kinds:** new `GenStep_StrataLevelKind` (order 90, `Strata_UndergroundLevel` only, never gravship decks or quest levels) picks a `StrataLevelKind` per fresh level. `MapComponent_StrataLevelKind` saves it and places the kind's features on the level's first tick, after the long-event rock fill. Flooded and lost-floor kinds will use the same path.
  - **Depth:** the magma layer is B3 (one past `StrataLevelCap.HardMaxOffset`) with the normal cap, or `magmaLayerDepth` (default B8, B3 to B20) with Unlimited levels. `StrataLevelCap.AllowsNewLevelBelow` lets B2 open B3 only as the magma layer, and blocks digging below a magma level even with Unlimited levels. Existing deeper Unlimited stacks keep digging; a new level at or past the depth becomes the magma layer. Setting `magmaLayerEnabled` (default on) turns it off.
  - **Research:** `Strata_DeepBore` (Industrial, 2400, after deep excavation and electricity) is needed to open the magma layer and to build geothermal taps.
  - **Features:** 3 to 5 lava pools (`Strata_MagmaPool` terrain, impassable, ringed by buildable `Strata_BasaltCrust`) with an invisible `Strata_MagmaGlow` light and heat source each; an obsidian seam (`Strata_MineableObsidian`, yields 25 `Strata_Obsidian`) beside each pool; 2 to 3 `Strata_MagmaVent`s (2x2, breathe CO2 until capped); a "bottom of the world" letter.
  - **Heat and hazards:** outdoor temperature on the magma layer is 52°C instead of the depth gradient. Every 250 ticks, cells by each pool may set flammable things alight, and pawns standing next to magma may catch fire (4%).
  - **Geothermal tap:** 2x2 power plant on a magma vent, 6000 W, 30 heat/s, emits steam, caps the vent's CO2. Power goes up through the existing shaft conduits.
  - **Obsidian:** Stony stuff (beauty x2, hit points x1.8, work x2.4), in the stone blocks category, sellable.
  - New art: magma vent, geothermal tap, obsidian, obsidian seam atlas, magma and basalt terrain. Keyed and DefInjected text in English, ChineseSimplified and Russian.

Not tested in game yet.

## [3.14.0]

Player-facing version **3.14.0** (`About.xml` `modVersion`). Stamp `nav-cost-v1`. No save-format change.

AZR-479

### Changed
- **Routes by travel cost** (AZR-479): `LevelGraph.ReachableLevels` was a breadth-first search, so floors were ranked by stairwell count and each floor's first step was whichever portal the search met first. It now runs `LevelPathSearch` (Dijkstra over level portals; `Pure/`, tested) on the linked component: straight-line walk from each landing to the next portal plus a ride cost (stairs 20 cells, elevators 8 by type). Links come out cheapest first with `travelCost`; `depth` is the hop count on that route. Ties go to the lower `thingIDNumber`, so it is deterministic. Still cached per map until the portal topology changes.
- **First step looks past the next floor:** `PickBestFirstStep` adds `LevelGraph.CostAfter(portal, target)` (cached per portal and target) for portals that do not land on the target, so a near stair whose route crosses a whole level loses to the shaft that lines up.
- **Modder API:** `TravelCost` now returns that cost in walked cells (float, -1 when not linked); new `Hops` returns the ride count. `ApiVersion` stays 2 (3.13.0 is unreleased).

Not covered yet: drafted orders across more than one linked floor still use the two-stage `DraftedPortalPathing` route, and the walk is straight-line, not region path cost.

## [3.13.1]

Player-facing version **3.13.1** (`About.xml` `modVersion`). Stamp `logic-tests-v1`. No save-format change, no gameplay change.

AZR-487

### Changed
- **Logic tests** (AZR-487): new `Tests/Strata.Tests` (xunit, net8.0, runs in CI after ModChecks, no game DLLs). It compiles `Strata/Source/Pure/*` and `Strata/Source/Geometry/*` directly, with `Shims/` standing in for `Verse.IntVec3` and `UnityEngine.Mathf`.
  - `StrataCavernPlan` geometry (`PlanWarren`, `PlanVault` and helpers) moved unchanged into `Geometry/StrataCavernGeometry.cs` (partial class). Seed snapshot tests pin the carve-mask and chamber hash for five seeds. This also covers the seeded `System.Random` legacy algorithm on CoreCLR.
  - `RelayChoice` holds the priority-trip decision from `JobRelay.TryLeaveForBetterWork` (strictly better only, depth limit, emergency first, then priority, then nearer).
  - `AtmosphereDepth.OxygenForDepth` holds the depth-scarce O2 maths from `AtmosphericMix.TargetForMap`.

## [3.13.0]

Player-facing version **3.13.0** (`About.xml` `modVersion`). Stamp `modder-api-v2`. No save-format change.

AZR-490 AZR-489

### Added
- **Settings tabs, presets and search** (AZR-489): the single Options list is split into Levels, Commuting, Atmosphere, Threats, Performance, Visuals and Advanced tabs (Diagnostics unchanged). A search box filters every tab by label and tooltip. `StrataSettingsPresets` defines Performance / Balanced (shipped defaults) / Immersive over 15 cost-heavy options; the active preset is derived from current values, so editing one shows Custom and nothing new is saved. Keyed text in English, ChineseSimplified and Russian; `Strata_Settings_TabOptions` and `Strata_Settings_ThreatsPerf` removed.
- **`StrataModderApi` v2** (AZR-490): `ApiVersion` constant, `IsLevel`, `LevelIndex` (signed altitude), `LevelLabel`, `TravelCost` (portal hops), `RegisterWorkProbe` / `UnregisterWorkProbe` / `RegisterWorkSeekingJobGiverMarker`, and level-created / level-removed listeners. Strata now raises the vertical-link listeners for its own stairs and elevators (on build, and for every portal on a newly generated level); before, only `NotifyVerticalLink` from another mod reached them. Documented in `Strata/API.md`.

### Changed
- `PawnRelay.RegisterWorkProbe`, `UnregisterWorkProbe` and `RegisterWorkSeekingJobGiverMarker` are `[Obsolete]` and forward as before.

## [3.12.2]

Player-facing version **3.12.2** (`About.xml` `modVersion`). Stamp `stair-hold-v1`. No save-format change.

AZR-648 AZR-632

### Fixed
- **Idle after a work trip** (AZR-648): `JobRelay.TryHold` blanked the think result whenever the assigned work type could not start, so a pawn assigned to a floor for Construction (say) ignored every other local job and wandered until `StuckTicks` (12000) ran out. A stuck hold now keeps any job vanilla found, and `StuckTicks` is 2500.
- **Blacklist lifted too easily** (AZR-648, AZR-632): `WorkRelayAntiLoop` lifted an empty-arrival blacklist on any `signalStamp` change, including counts going down or a haulable stack moving. Each entry now snapshots the per-`WorkTypeDef` counts and lifts only when a work type the pawn has active appears or its count rises. 5000 ticks is still the upper bound.
- **Repeated stair detours** (AZR-648): `TryDetourToJob` / `TryDetourToBlockedWork` could rebuild the same through-another-floor detour every think pass when it ended still out of reach. The same map and cell are not detoured to again for 5000 ticks.
- **Work relay off still held pawns:** `TryHold` ran before the `WorkRelayActive` check, so assignments (including ones restored from the save) kept pawns idle with the relay turned off. The hold now drops the assignment when the relay is inactive.

## [3.12.1]

Player-facing version **3.12.1** (`About.xml` `modVersion`). Stamp `guard-haul-v1`. No save-format change.

### Fixed
- **Fault guard no longer wipes the atmosphere:** tripping `Atmosphere` used to set `naturalGasesEnabled` / `pollutantGasesEnabled` false, and the next cycle's `ApplyGasToggleZeros` zeroed every room on every map. `Rearm` also could not restore those options after a restart (trip state is session-only). A trip now only pauses the system for the session and never touches settings: `AtmosphereMapComponent.MapComponentTick` returns early while tripped, and `WorkRelayActive` / `RobotSoftCompatActive` check the trip. Atmosphere, shaft-fluid tie and work-relay errors now pass the exception, so the first one logs a stack trace.
- **Cross-level haul scan cost:** `WorkGiver_HaulAcrossLevels.PotentialWorkThingsGlobal` yielded every held thing in every lower-priority group, per hauler per scan, whenever a linked level had a higher-priority group. Candidates are now built once per map every 250 ticks (or on a level-graph change), filtered to things a higher-priority linked group `AllowedToAccept`s plus `LevelDemand` defs, and deduped.
- **Hibernation presence:** `ColonyPresenceCount` now counts every spawned player-faction pawn (colonists, slaves, tame animals, mechs) plus prisoners of the colony and Misc. Robots. Wild animals, visitors and raiders still let a level hibernate.
- **Atmosphere cycle plan latched:** lite/full mode and the phase count are read once when a cycle starts. Switching the viewed map mid-cycle could skip `FinishAtmosphereCycle` (no `AffectPawns`) or run emitters twice.
- **Canary cage load:** the cage scribed `contained` under two labels, so saves with only `strataCagedCanary` lost the bird. It now reads `strataCagedBird`, falls back to the old label, and writes one label.
- **Compact roof decks:** `TryPlanRoofDeck` skips natural roofs (`isNatural`), not only thick ones.

### Changed
- `Pawn.TicksPerMove` and `MassUtility.Capacity` postfixes compare cached def references and walk the inventory once.

## [3.12.0]

Player-facing version **3.12.0** (`About.xml` `modVersion`). Stamp `perf-levels-v1`.

### Added
- **Lightweight ticking on occupied levels** (`lightweightOccupiedLevels`, default on): every A+/B+ level skips `WildAnimalSpawnerTick` and `WildPlantSpawnerTick`; underground levels also skip `WeatherManagerTick`, `WeatherDeciderTick`, `WindManagerTick` and `SteadyEnvironmentEffectsTick`. Each system is trimmed by its own prefix instead of replacing `MapPostTick`, so anything a game update adds keeps running. Kept on purpose: `gasGrid`, lords (raid pursuit), every MapComponent (atmosphere, smoke, flood, mining noise, weather sync), power nets, temperature, resource counter, fire watcher, temporary terrain, Odyssey water bodies, and A+ weather/wind/snow. Dev mode (or "Show level performance") shows each level's tier in the Levels tab.
- **Smaller levels:** `StrataLevelCoords` is now the single place cross-map cells are converted (stairs and landings, see-below rendering and selection, cross-level combat, turrets, auto-engage, shaft conduits, ore hoists, fluid junctions, roof-deck sync; gravship stacks stay raw 1:1). A level opened smaller than its source map saves a cell offset (`MapComponent_StrataLevelFrame`); levels without one keep the old same-size / proportional mapping, so existing saves are untouched.
  - **B levels:** `belowLevelSizePercent` (100 / 75 / 50, default 100), optional ask-on-open menu with cell cost (`askBelowLevelSize`), and a size button on each unopened first stairwell of a depth. The level is centred on that stairwell inside the home map.
  - **A+ decks:** `compactRoofDecks` (default off) sizes new decks to the constructed-roof bounding box below plus 15 cells. Vanilla maps cannot resize, so a roof built later outside the deck shows a warning instead of growing it.
- **Generic cross-floor job scan (prototype):** `genericCrossFloorScan`, default off. Runs the vanilla job giver with the pawn parked on a linked level's stair cell for one call (restored in `finally`, thrown away if a tick passed), then relays through `PawnRelay.TryClaimAndRelay` and queues the found job behind `EnterPortal`. Replaces the work (`TryAssignBest`), doctor, patient-bed, food and joy relays while on. Write-up of which relays it can replace and which must stay: `docs/ideas/strata-generic-job-scan.md`.
- **Fault guard for every major system:** see-below, cross-level combat, flooding, Strata incidents, gravship stacks, level generation (report-only; a trip blocks opening new levels), power shafts, the generic scan, and each soft-compat bridge (CE, Guards For Me, Open The Windows, ReGrowth, Vehicle Framework, Pick Up And Haul, storage, sister-mod bridges). On trip it logs once with the system and what it was doing, turns off only that system, and keeps vanilla running. New **Diagnostics** tab in mod options with health, last error and re-arm. New `About/known-issues.json`.
- **Auto-detected VEF pipe networks:** before defs resolve, every `PipeSystem.PipeNetDef` without a dedicated junction gets a `CompProperties_Resource` and a shaft tie on the omni connector and on the new **shaft pipe-network junction** (`Strata_ShaftFluid_VefAuto`, hidden when no such net is loaded). Dubs Bad Hygiene, Central Heating, Rimatomics and Rimefeller keep their dedicated backends (not VEF), as do helixien (storage junction), VTE AC and VCE chemfuel. Each tie has its own **Link** toggle to shut off one network at a junction.

### Changed
- **More incompatible multi-level mods:** True Z-Levels (`gamma.truezlevels`), True Levels (`TrueLevels.Mod`) and Z-Levels (`ZLevels1.1`) added to `incompatibleWith` and to the startup error and letter.

### Fixed
- **Vacant-level power on 1.6:** the throttle called `PowerNetsTick` from the `MapPreTick` prefix, but 1.6 ticks power nets in `MapPostTick`, so batteries on empty levels charged and drained twice on 3 ticks in 4. The prefix now only ticks power nets when vanilla `MapPreTick` is the one that does it.

## [3.11.8]

Player-facing version **3.11.8** (`About.xml` `modVersion`). Stamp `trade-args-v1`.

### Changed
- **Pathfinding Avoidance is incompatible** (`llunak.PathfindingAvoidance`): added to `About.xml` `incompatibleWith`, so the mod list warns. If it is still loaded, Strata logs an error at startup and sends an "Incompatible mod" letter on load. Do not run it with Strata.

### Fixed
- **Orbital-trade patches on 1.6:** the `countNeeded` → `debt` and `dropCenter` → `dropSpot` renames in `TradeUtility.LaunchThingsOfType` / `SpawnDropPod` shipped in a 1.6 update (present in 1.6.4871), not only 1.7. 3.11.7 used the new names only in the 1.7 DLL, so the 1.6 DLL threw `Parameter "countNeeded" not found` at boot. Both prefixes now bind those arguments by position (`__1`, `__0`), so they apply on every version.

## [3.11.7]

Player-facing version **3.11.7** (`About.xml` `modVersion`). Stamp `portal-keep-v1`.

### Fixed
- **RimWorld 1.7 orbital-trade patches:** `TradeUtility.LaunchThingsOfType` renamed `countNeeded` to `debt`, and `SpawnDropPod` renamed `dropCenter` to `dropSpot`. Harmony binds prefix arguments by name, so both patches threw at boot on 1.7.4990 and linked-floor trade never applied. The 1.7 DLL now uses the new names.
- **Stairs no longer dump inventory:** 1.7 `JobDriver_EnterPortal` sets `UnloadEverything` when the destination is not a pocket map. Walking down onto the surface therefore unpacked inventory (spare weapons, loot, packed gear) at the landing every trip. Colony floors keep inventory.

## [3.11.6]

Player-facing version **3.11.6** (`About.xml` `modVersion`). Stamp `stair-loop-v1`.

### Fixed
- **Haulers no longer ride the stairs nonstop.** Materials or ingredients carried to a floor for a build, a bill, or refuelling now stay on that floor. Before, the stack was hauled straight back to better storage upstairs, the floor came up short again, and it was carried back down, over and over.
- **No empty trip back after a fetch.** A builder or cook who goes to another floor for materials carries them home and stays there, instead of climbing back to the material floor empty-handed.

## [3.11.5]

Player-facing version **3.11.5** (`About.xml` `modVersion`). Stamp `otw-compat-v1`.

### Added
- **Open The Windows** (`JPT.OpenTheWindows`): windows decide facing with "one side blocked, the other unroofed". Underground maps are mountain-roofed, so they never faced and never added sky glow. During that scan only, excavated cells count as open sky. Glow under those windows uses the linked surface day/night cycle when the pocket map's own sky is dark. Upper decks are unchanged.

## [3.11.4]

Player-facing version **3.11.4** (`About.xml` `modVersion`). Stamp `orbital-trade-v1`.

AZR-691 AZR-649 AZR-650

### Fixed
- **Orbital trade across floors** (AZR-691): a comms console only saw beacons on its own map, and drop pods aimed at a mountain-roofed underground floor vanished. Linked-floor beacons now count for selling, and incoming pods land on the surface (or another open-sky floor).
- **Pets walk the stairs during the day** (AZR-649): animal think trees wander instead of using `JobGiver_SeekAllowedArea`, so the 3.11.3 pet patch never ran for them. Wander now sends a colony animal to its assigned bed or allowed area on another linked floor.
- **Meditation foci on other floors** (AZR-650): the search only looked at the vanilla meditation pad. Anima trees, Ideology shrines, and other `MeditationFocus` buildings on linked floors now count. A Meditate schedule yields work so they actually go.

## [3.11.3]

Player-facing version **3.11.3** (`About.xml` `modVersion`). Stamp `cross-floor-v1`.

### Fixed
- **Several gravship tower elevators stay after travel.** Extra tower elevators on the first floor of a gravship no longer vanish when you land on another map. Each elevator is kept and reconnected, including with Gravship Expanded Chapter 1.
- **Stair looping stops, then they work.** After a material run they stay on that floor and do the job, instead of climbing back for another load. Sleep, hunger, recreation, and a drug need break the stair trip. The floor assignment is still there when the need is met.
- **Pets take the stairs home.** A colony animal walks to its assigned bed or allowed area on another linked floor. Development mode can teleport a selected pawn to a linked floor, not only the current map.
- **Meditation spots on other floors.** A pawn goes to their assigned meditation spot on any linked floor, and will use a free colonist spot upstairs or downstairs when this floor has none.

## [3.11.2]

Player-facing version **3.11.2** (`About.xml` `modVersion`). Stamp `relay-errors-v1`.

### Changed
- **Dead leftovers**: removed unwired relay helpers left after the rework (`JobRelay.IsAssigned`/`Release`, `PawnRelay.TryIssueBestWork`, unused `PortalRelayChain` assignment notes, pending-empty-check, always-false medical-bed probe). No player-facing change.

### Fixed
- **Work think no longer errors.** Checking a production bill uses the current ingredient search, so an assigned pawn does not throw "parameter count mismatch" and stop taking jobs. Right-clicking a stair that says "no path" patches the enter-portal menu, so that option can take the detour.
- **Build materials on another floor.** A pawn with a construction site on their floor goes up or down for the materials, then comes back and builds. Stacks on another floor count as available, and that trip is not cancelled to wander at the site.
- **One colony, every floor.** A pawn can reserve a thing on any linked floor, walk to the job, and finish it. A builder fetches materials. A cook, crafter, or tailor fetches whatever the bench is short of, carries it back, and then does the bill. After that carry they stay and do the job, instead of climbing back for another load first. Sleep, hunger, recreation, and a drug need stop the job and the stair trip. The floor assignment is still there when the need is met. Sleep sends them to their assigned bed on any floor, and only looks for another bed when they do not have one.

## [3.11.1]

Player-facing version **3.11.1** (`About.xml` `modVersion`). Stamp `job-relay-v1`.

### Fixed
- **No path around a walled stair.** A drafted click on a stair that says "no path", a Guards For Me post or follow on the other side of that wall, and a work trip whose job is walled off all use the same floor detour as a drafted move. The pawn goes through a linked floor, comes out where the stair or job can be reached, and finishes it instead of walking upstairs and straight back down. A guard trip is not cancelled if they are drafted on the way.
- **Cross-floor work stays put.** Automatic work assigns a pawn to one floor and one work type, walks them there, and keeps giving them that work until the floor is finished with it. An empty scan does not send them back up or down. Firefighting and doctoring still interrupt. A player order can still take over.

## [3.11.0]

Player-facing version **3.11.0** (`About.xml` `modVersion`). Stamp `floor-jobs-v1`.

### Added
- **Guards For Me.** A standing guard walks to a post on another floor, a bodyguard follows their person through the stairs and stays assigned when that person changes floors, a patrol continues to a waypoint on another floor, and a reaction force takes the stairs toward a threat on a linked floor. A guard post can take a guard from a linked floor. Guards on duty are not pulled away by work relay.

### Fixed
- **Work relay.** An idle pawn goes to the linked floor where their own best job is, then the nearest of those, instead of the first floor with any chore. Benches and switches count. On arrival they search that work the way the game does, including nearby designations, not a short list. A fire check no longer clears the arrival check, and a floor that just had nothing does not pull them straight back.
- **Jobs survive a level change.** Every shift-clicked order is kept, not just the last one, and started again on arrival. If that start fails, or ruin stairs draft the pawn on the way in, the order is retried instead of dropped. A work trip keeps looking for that work type, including mining and other cell jobs, instead of taking the first unrelated job. Queued jobs for the floor they left wait and resume back there. Orders in flight are saved with the colony.
- **Mod list load.** About.xml no longer has a WorkshopTags block. RimWorld 1.7 logged that block as an unknown field for every mod.

### Changed
- **Dead leftovers**: removed unused `CompGasPipe` / `CompProperties_GasPipe` (routing already uses `Building_GasPipe.At` / `GasPipeUtility`), the empty `Buildings_DeepGas.xml` tombstone, the magenta unsuffixed `Dessicated_Canary.png` stub, and unused `CrossLevelOrderedJobs.Cancel`. No player-facing change.

## [3.10.0]

Player-facing version **3.10.0** (`About.xml` `modVersion`). Stamp `shared-fixes-v1`.

AZR-466 AZR-472 AZR-478 AZR-480 AZR-481 AZR-482

### Fixed
- **Haul delivery crash** — a pawn finishing a cross-level haul no longer throws inside `HaulToCellStorageJob` and stops the map tick. A storage cell with no slot group (deep-storage shelf, LWM's stack-space patch) now gets a container job. If the vanilla call still throws, Strata uses a plain cell haul, and the delivery tick drops the stack instead of killing the game.

### Changed
- **Separate 1.6 and 1.7 assemblies.** Official 1.6 loads `1.6/Assemblies/Strata.dll`. Unstable 1.7 loads `1.7/Assemblies/Strata.dll`. Shared defs stay at the mod root. Building the 1.7 project does not replace the 1.6 DLL.
- **Floor list cache** (AZR-480) — each map keeps its own stair list, so pawns on different floors do not rebuild it on every job check. Sorting a floor list no longer reorders the shared copy.
- **Gas overlay labels** (AZR-472) — room mix text is rebuilt when the atmosphere cycle or the room changes, not on every interface pass.
- **Pipe and compat reflection** (AZR-466) — member lookups are cached, so shaft fluid and soft-compat reads do not search for the same property on every tick.
- **Work relay** (AZR-478 AZR-481 AZR-482) — modded work types can send a pawn upstairs or downstairs. With numbered priorities on, a pawn leaves lower-priority local work for better work within the stairwell limit (default 2; 0 keeps them on the current job). Fires and bleeding patients can pull them off that job. Checkbox priorities are unchanged. An empty arrival blacklist lifts when that floor's work changes, and the pawn tries the work type that sent them before taking some other job.

## [3.9.4]

Player-facing version **3.9.4** (`About.xml` `modVersion`). Stamp `upper-floor-v1`.

AZR-548 AZR-636 AZR-637 AZR-477

### Fixed
- **Stairwell construction postfix** (AZR-548) — return early when `__runOriginal` is false so Niceties leave-a-way-out skips do not scan unfinished walls.
- **Upper-deck gravpanels** (AZR-636) — substructure on a linked gravship floor uses the host engine, so the overlay draws it connected instead of red.
- **Ideology altar on another floor** (AZR-637) — a styled altar on a linked floor counts as present, including its room, when you are on the surface.
- **Cross-floor trips** (AZR-477) — relay intents and drafted stair routes are saved. On load, trips whose pawn, map, bed, or carried pawn is gone are dropped. Old saves load with nothing in flight.

### Changed
- **Harmony consolidation**: one `PlaySettings` postfix draws the gas, combined-resources, and support overlays; mental-break `TryGiveJob` relays share one `TargetMethods()` patch plus dispatcher; colonist and visitor rest share one `JobGiver_GetRest` postfix. Session statics reset from an explicit `ResetAll` list instead of an attribute scan. Vanilla work types use `WorkTypeDefOf` instead of duplicate `StrataDefOf` fields. Dropped unused ArtPackage `_*-previews` folders (live `CargoLift.png` kept). No player-facing change.

### Docs
- Comment and docs cleanup: removed narrating file-header essays, per-field `StrataGasDef` narration, and restating settings xml-docs. Deleted stale `V3_ROADMAP.md` (pointers now go to `V4_ROADMAP.md`) and the empty-English-folder section in `Languages/README.md`. Harmony/save/compat trap comments kept. No gameplay change.

## [3.9.3]

Player-facing version **3.9.3** (`About.xml` `modVersion`). Stamp `construct-fetch-v1`.

### Changed
- **Workshop preview** — new `About/Preview.png` (surface and two floors). Optional art-pack preview updated to match. Docs card synced.
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.
- Startup version line uses shared `ModVersionLog.Write`; stamp stays `construct-fetch-v1`. No gameplay change.
- **Dead-code sweep**: removed unused atmosphere wrappers, empty off-thread session hooks, leftover helpers, and unused keyed inspect strings. No player-facing change.

### Docs
- **Strata 4 roadmap** (AZR-467): `V4_ROADMAP.md` plans Strata 4 as a RimWorld 1.7-only release with new shader visuals, a performance pass, smarter cross-floor commuting, and the Magma, Flooded and Lost floor levels. No gameplay change.

## [3.8.4]

Player-facing version **3.8.4** (`About.xml` `modVersion`).

AZR-457

### Changed
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.

## [3.8.3]

AZR-451

### Fixed
- **Building underground with materials on another floor** (`construct-fetch-v1`, AZR-451): force-building downstairs with the wood upstairs sent the colonist up the stairs, then back down empty-handed to idle. When picking a stack on another floor, the cross-level fetch only checked that it was unforbidden and reservable, so it could choose one the colonist couldn't walk to. The colonist arrived, the carry job failed its first step, and nothing was logged. Stacks on other floors must now be reachable from that floor's stair landing (`LevelGraph` arrival cell, `TraverseMode.PassDoors`), and on arrival the colonist re-checks reach and swaps to another stack if needed. Each branch where `TryFinishFetch` gives up, plus a `Strata_HaulToLevel` that ends Incompletable/Errored, now writes a line when verbose logging is on.

## [3.8.2]

AZR-268 AZR-269 AZR-270 AZR-271 AZR-272 AZR-273 AZR-274 AZR-353 AZR-354 AZR-355 AZR-448 AZR-449

### Fixed
- **Cavern oxygen collapse on Medium/High** (`cavern-breath-v1`, AZR-355): breathing, plants, and animal methane now scale with room size. A huge Biomes! cavern full of wildlife no longer drains the whole layer to about 2% O₂. Before, Low only looked healthy because it skipped animal breathing on the viewed map.
- **Low-oxygen rooms that never recovered** (AZR-355): fresh-air top-up no longer lowers its own target when a room is short on O₂, so a depleted room refills to normal air instead of staying partly empty.
- **Deep drill noise** (AZR-272): drilling out a portion now adds its noise burst on 1.6. The patch was aiming at a renamed method and never ran.
- **Levels tab too small on first open** (AZR-448, [#192](https://github.com/AzraelGodKing/rimworld_mods/issues/192)): the tab measured its height before it had built the level list, so the first open had room for zero rows. It now builds the rows first and always leaves room for at least three.
- **Red and green glitch at full zoom-out** (AZR-449, [#191](https://github.com/AzraelGodKing/rimworld_mods/issues/191)): at maximum zoom the camera's far clip cut off the map below, so open-sky gaps on upper levels showed leftover screen garbage. Strata now extends the far clip while you view an upper level and restores it everywhere else.

### Changed
- **Seismograph station** (AZR-271): the readout now lists tremor, cave-in, and infestation risk for every linked underground level, not just the floor it stands on. It refreshes about every 4 seconds instead of every second.
- **Retired breath grid**: removed unused per-cell O₂/CO₂ diffusion (`AtmosphereBreathGrid`, no-op `AtmosphereMapComponent` hooks, and the off-thread breath job). Room-volume clouds and the live overlay are unchanged.

## [3.8.1]

AZR-267 AZR-268 AZR-269 AZR-270 AZR-271 AZR-272 AZR-273 AZR-274 AZR-349 AZR-353 AZR-354 AZR-355

### Fixed
- **Underground mining fog** (AZR-349) — border rock faces stay visible after digging; only deep undug rock stays fogged.
- **Stairwell door gas wipe** (AZR-353) — opening a door into a shaft no longer instantly clears smoke/O₂; shaft flow scales with aperture; outdoor shafts vent pollutants without stripping breathable air.
- **Gas pocket whole-layer fill** (AZR-354) — deep-gas bursts dilute across large Biomes! caverns; permanent vents skip map-sized rooms; deep gas slowly bleeds without a source.
- **O₂ by atmosphere quality** (AZR-355) — viewed map runs full cycle rate on Low/Medium/High; underground open-roof holes are not treated as sky vents.
- **Portal / inspect localization** (AZR-267, AZR-268) — enter/entering and stairs/hoist/conduit inspect text use translation keys, including Simplified Chinese and Russian.
- **Ore hoist transfer skip** (AZR-269) — snapshot candidate list so DeSpawn no longer skips the next item.
- **README fluid junctions** (AZR-270) — removed dangling V2 roadmap fragment.
- **Sound-dampening floor** — texture path is the 1.6 wood floor (`Terrain/Surfaces/WoodFloor`). `WoodPlankFloor` is no longer a texture file.

### Added
- **Seismograph station** (AZR-271) — powered forecast for tremor, cave-in, and infestation pressure.
- **Noise attracts the dark** (AZR-272) — mining/industry noise raises underground infestation weight; sound-dampening wall/floor counters it.
- **Collapse trap** (AZR-273) — player-rigged thick-roof cave-in on pursuers.
- **Stack panel** (AZR-274) — Levels tab side-view cross-section with click-to-jump.

## [3.8.0]

### Changed
- **Version baseline** — minor bump to start the next ship cycle above current Steam / Nexus / GitHub releases. No Workshop/Nexus upload in this change.

## [3.6.0]

Player-facing version **3.6.0** (`About.xml` `modVersion`). Stamp `haul-dock-v1`.

AZR-237 AZR-235 AZR-236 AZR-202

### Fixed
- **Assigned beds on other floors** (`floors-fog-bed-v1`, AZR-237) — yielding to a rest commute no longer keeps a free local bunk.
- **Underground fog invert** (AZR-235) — fog after deferred rock fill; mining flood-unfogs the dug cell.
- **See-below colour artefacts** (AZR-236) — no longer run `MapMeshDrawerUpdate_First` on the lower map while drawing the current one.

### Added
- **Loading dock** (AZR-202) — extra carry mass beside a dock, and stair-haul jobs use that mass from the stockpile if the shaft has a dock.
- **Packed haulway** (AZR-202) — faster only while carrying a stack (Homesteader packed gravel counts). Empty hands do not.
- **Dumbwaiter** (AZR-202) — unpowered one-tile hatch. Meals and stacks, not people.
- **Handcart / sledge** (AZR-202) — inventory, so they take the stairs; more mass, slower walk. Homesteader crates at a dock add a little extra.
- **Freight lift** (AZR-202) — powered shaft; Stormproof brownout slows the cycle before it dies.

## [3.5.0]

Player-facing version **3.5.0** (`About.xml` `modVersion`). Startup writes `[Strata] v3.5.0 Soft-compat build purpose-tags-v1` in Player.log.

AZR-140

### Added
- **Level purpose tags** (`purpose-tags-v1`, AZR-140) — Farm, Freezer, Workshop, Barracks, Quarry, Storage, Hospital, or none. Rename dialog and the Levels tab both set the tag. Untagged floors keep current BFS order. Matching tags only tilt equal-priority hauls (food → freezer/farm, ore → quarry/storage), homeless rest toward barracks, food/work relays toward matching floors, and the tag prints on stair inspect and the level list. Wrong tags never block a job.

## [3.4.0]

Player-facing version **3.4.0** (`About.xml` `modVersion`). Startup writes `[Strata] v3.4.0 Soft-compat build drop-multifloor-art-v1` in Player.log.

AZR-160 AZR-161

### Changed
- **Commissioned gravship and ancient shaft art** (`drop-multifloor-art-v1`, AZR-160) — gravship elevators, gravship stairs, and ancient colony stairs use the paid facing pack. Gravship stairs are 1×2 (existing 2×2 shafts shrink on load). Colony excavated/tower stairs and ruin stairheads use the same ancient shaft sprites.

### Fixed
- **Underground infestations toggle** (`commissioned-art-v1`, AZR-161) — `b1InfestationsEnabled` now treats `Strata_DeepRaid` as an infestation (CanFireNow, ChanceFactorNow, and Deep Raid's own gate). Vanilla `InfestationCellFinder.GetScoreAt` is zeroed on underground maps when the toggle is off.
- **Colony elevator and quest stair sprites** — restored `ElevatorUp`/`ElevatorDown` and Vault/Vent stairs textures that 3.4.0 dropped while swapping gravship art. Colony elevators and quest-site shafts still use those `texPath`s.

### Removed
- **Multifloor Stairs setting** (`drop-multifloor-art-v1`) — removed `Textures/Strata/Buildings/HandrailStairs/` and `Textures/Strata/Buildings/MultiFloors/` plus the mod-options toggle that swapped to them. `About.xml` still lists the MultiFloors *mod* as incompatible.

## [3.3.2]

Player-facing version **3.3.2** (`About.xml` `modVersion`). Startup writes `[Strata] v3.3.2 Soft-compat build mp-portal-tick-v1` in Player.log.

AZR-149 AZR-150

### Fixed
- **Paramedic mechs / allowed areas** (`paramedic-zone-v1`, AZR-149) — Biotech Paramedics are out of work relay and doctor medical relay (they still tend/rescue on their floor, and can climb when drafted or carrying a patient). Auto `EnterPortal` jobs require the landing in the pawn's allowed area. Misc. Robots may still leave a restriction when robot work relay is on.
- **Multiplayer stair jobs** (`mp-portal-tick-v1`, AZR-150) — `PortalRelayChain`, haul-delivery, drafted stair continue, and caravan-pull job creation run on each map's `MapComponentTick` instead of `TickManager.DoSingleTick`. World-clock `MakeJob` desynced UniqueIDs under Multiplayer async time.

## [3.3.1]

Player-facing version **3.3.1** (`About.xml` `modVersion`). Startup writes `[Strata] v3.3.1 Soft-compat build update-news-v1` in Player.log.

### Added
- **Update letter** (`update-news-v1`) — loading a colony sends a PositiveEvent letter with the current `About/changelog.txt` block and a Full notes link.

## [3.3.0]

Player-facing version **3.3.0** (`About.xml` `modVersion`). Startup writes `[Strata] v3.3.0 Soft-compat build harmony-jobdriver-v1` in Player.log.

AZR-101 AZR-100 AZR-64 AZR-61 AZR-63 AZR-57

### Added
- **Elevator call / hold / priority** (`floors-pack-v1`, AZR-64) — gizmos on both elevator landings. Call sends selected colonists through this car. Hold keeps it off transit hops to a third floor. Priority 1–5 weights automatic routing. Soft / Default / Hard do not change this.
- **Level stamp** (`floors-pack-v1`, AZR-61) — **Stamp** on the Levels tab copies walls, doors, floors, and optional stockpiles onto a linked floor as blueprints. Rotate 90° before confirming. Shafts are not copied.
- **Support overlay** (`floors-pack-v1`, AZR-63) — play-settings toggle outlines excavated cells under thick rock that are past a roof holder or shoring pillar. Cave-in incidents pick those cells first.

### Fixed
- **Sleep on the ground** (`floors-pack-v1`, AZR-101) — `JobGiver_GetRest` / `ForceSleepNow` no longer keep a no-bed `LayDown` when the assigned bed is on another linked floor. Arrival tries a rest detour if the landing cannot walk to the bed.
- **Paramedic stair hauls** (`floors-pack-v1`, AZR-100) — mechanoids skip `WorkGiver_HaulAcrossLevels` unless forced. Non-slot haul destinations that are pawns are ignored.
- **Undug rock fog** (`floors-pack-v1`, AZR-57) — underground `FogGrid.Unfog` on a still-mineable cell is put back. Arrival chambers and mined cells stay visible.
- **Harmony JobDriver Cleanup** (`harmony-jobdriver-v1`) — `HarmonyPatchAll` only processes types with `[HarmonyPatch]`. Cross-level `JobDriver` / `LordJob` classes inherit vanilla `Cleanup`, which Harmony treated as a patch auxiliary and logged eight errors. Stair jobs were never patched; they still run as written.

## [3.2.1]

Player-facing version **3.2.1** (`About.xml` `modVersion`). Startup writes `[Strata] v3.2.1 Soft-compat build v321-v1` in Player.log.

### Fixed
- **Guarded Harmony** — each patch class is applied on its own; one missing target logs and skips instead of leaving Strata half-patched.

## [3.2.0]

Player-facing version **3.2.0** (`About.xml` `modVersion`). Startup writes `[Strata] v3.2.0 Soft-compat build v320-v1` in Player.log.

### Added
- **Room air on the stats card** (`v320-v1`) — oxygen, carbon dioxide, and smoke appear on the room stats gizmo with fine / stale / dangerous stages.
- **AASB / MultiFloors detection** — `About.xml` `incompatibleWith` plus a load letter if those mods are still active.

### Changed
- **Verbose log** — routine Player.log chatter is gated by **Verbose log** (off by default). One startup line and real errors stay.
- **See-below DrawPos** — mass `Thing.DrawPos` Harmony patches apply only while see-below is enabled; they unpatch when the setting is off.
- **Exhaust auto-tag allowlist** — C# no longer walks every `ThingDef`. Only a named vanilla/DLC list is auto-tagged; generators, campfires, and Homesteader burners stay on XML patches.

### Fixed
- **Root cellar rot state** — Homesteader root-cellar cooling on underground floors no longer stashes rot progress in statics between Harmony prefix and postfix.
- **Session statics on save load** — `[StrataSessionReset]` sweeps caches (forced hibernate, caged birds, threat letters, deferred gen, off-thread breath jobs, VEF/VTE pipe nets, and the existing relay list) at `Game.FinalizeInit`.
- **CN / RU Keyed** — removed 14 leftover gravship keys that English never had. Russian DefInjected now includes gravship life-support buildings.

### Performance
- **Map kind memoization** — `IsUnderground` / `IsUpperLevel` / depth cache per `map.uniqueID`; biome compared by reference.
- **OpenRoofCount** — unroofed-cell walks on Strata floors cache until `RoofGrid.SetRoof`.
- **Breath diffusion** — per-map array buffers instead of cloning ~1.2 MB each enqueue.
- **Atmosphere cloud keys** — one reused `List<int>` instead of `Keys.ToList()` each cycle.
- **Hibernate presence** — `ColonyPresenceCount` cached ~60 ticks.

## [3.1.0]

Player-facing version **3.1.0** (`About.xml` `modVersion`). Startup writes `[Strata] v3.1.0 Soft-compat build exhaust-allowlist-v1` in Player.log. Cavern floors follow Biomes! Caverns climate/depth instead of locking B1–B2 to Earthen Depths.

### Fixed
- **Exhaust auto-tag allowlist** (`exhaust-allowlist-v1`) — C# no longer walks every `ThingDef` and tags anything that looks combustive. Only a named vanilla/DLC list (fueled stove/smithy, Ideology braziers and darktorches) is auto-tagged; generators, campfires, and Homesteader burners stay on XML patches. **Auto-tag known burners** in settings (on by default) turns the C# list off. **Verbose log** prints the tagged names at startup. Still **3.1.0** until a patch bump.
- **Root cellar rot state** (`rot-state-v1`) — Homesteader root-cellar cooling on underground floors no longer stashes rot progress in statics between Harmony prefix and postfix. Each `CompRottable.TickInterval` keeps its own `__state`, so a throw (or any overlap) cannot make the next stack rot at the wrong rate. Still **3.1.0** until a patch bump.
- **CN / RU Keyed** — added B1 infestation settings and the quest-map shaft warning strings that English already had.
- **Stormproof outdoor-room patch** — one `PsychologicallyOutdoors` Harmony class now covers Strata pocket levels and Stormproof's enclosed-underground rooms, instead of two patches fighting the same getter.
- **Shaft dig-down on underground floors** (`shaft-temp-map-guard-v1`) — digging deeper from B1 (or any Strata underground/upper level) no longer falsely triggers the "temporary quest map" guard. The guard still blocks shafts on actual quest sites, Ancient Urban Ruins, and caravan maps.

### Added
- **Deep Shafts scenario** — mountain/shaft showcase start; unlocks Digging Down + Building Up; locks Azrael when Homesteader is loaded.
- **Cave mods stay out of your column** (`foreign-portal-exclusion-v1`) - Anomaly undercaves, Deep And Deeper caves, and similar portal maps are no longer treated as colony floors for work / food / rest / alerts. Optional setting: *Relay into other mods' portal maps* (off by default).
- **Underground infestations toggle** (`b1-infestations-toggle-v1`) - Mod Options > Threats & performance. Turn off bug infestations on B1+ floors if you want a quieter basement.
- **Stair pair IDs** (`stair-pair-id-v1`) - shafts and landings remember their partner. Broken links auto-repair when possible; Dev tools can relink by hand.
- **Haul across levels** - separate Mod Options toggle (on by default). Work relay no longer pretends to control stair hauling.
- **Work relay on by default** - idle colonists head to other floors that need work. Turn it off in Mod Options if you prefer.
- **Native cavern digs** (`native-cavern-biome-v1`) - without Biomes! Caverns, dig levels get mixed rock, warren tunnels, and cave floors. With Biomes! loaded, Biomes! still owns layout.
- **See-below on roof decks** (`see-below-v1`) - look (and click) through open sky into the map underneath; float menus and selection work through the hole.
- **Cross-level combat** (`cross-level-combat-v2`) - drafted pawns, turrets, and mortars can fight through open sky (settings toggles for combat + auto-engage).
- **Force-build across floors** (`force-build-across-v1`) - prioritize construction even when materials only exist on another linked floor; pawns take the stairs and deliver.
- **Combined resources** (`combined-resources-stockpile-v1`) - optional shared stockpile readout across linked floors (off by default for performance).
- **Vertical utilities** (`a4-one-net-v1`) - shaft power (and soft DBH / VEF / Rimefeller junctions) keep pockets supplied without a battery on every floor.

### Changed
- **Incompatibilities** — listed [As above, So below 2](https://steamcommunity.com/sharedfiles/filedetails/?id=3776015553). The original [As Above, So Below](https://steamcommunity.com/sharedfiles/filedetails/?id=3767572810) is marked deprecated. Do not run either with Strata.
- **Biomes! Caverns floor profiles** (`cavern-biome-depth-v1`) — B1–B2 no longer always generate as Earthen Depths. Picks follow [Biomes! Caverns](https://steamcommunity.com/sharedfiles/filedetails/?id=2969748433): wet surface tiles lean fungal forest, cold tiles lean crystalline caverns, and magma-style earthen depths become common only deeper (Caverns' own workers treat that biome as cave-system depth 2–3+). Already-dug floors are unchanged.
- **Work relay** (`work-relay-board-v1` / `work-relay-smooth-v1`) - smoother job board: less stair looping, faster wake-ups when new designations appear, smarter caps so half the colony does not stampede one blueprint.
- **Faster dig generation** (`map-gen-fast-v1` / `dig-open-yield-v1`) - opening a new underground level freezes the game less; rock fill streams in with a progress bar.
- **Roof decks** (`roofdeck-match-below-v1`) - walkable pads match the floors/rock below instead of blank white concrete.
- **Idle performance** (`idle-tps-v2` / `surface-idle-tps-v1`) - quieter scans when nothing is linked / gases are off; combined resources no longer on by default.
- **Workshop description** - About / Steam text updated for Version 3 features.

### Fixed
- **Combat Extended cross-floor fire** (`ce-cross-level-combat-v2`) — CE guns are not vanilla `Verb_LaunchProjectile`, so drafted orders, auto-engage, and turrets never found a weapon to shoot through open sky. Gap shots now use CE verbs, spawn CE bullets on the paired floor, spend magazine ammo, and launch with CE's ballistic angle (a 0° shot had zero range and died at the muzzle). Vanilla combat unchanged when CE is absent.
- **Omni junction + Helixien/VTE/Chemfuel** (`omnijunction-linkedpipes-v1`) — listing Omni on multiple VEF `pipeDefs` made `PipeSystem.LinkedPipes` throw duplicate-key `Strata_ShaftFluid_Omni`, then every pipe place/print crashed. Omni still joins those nets via CompResource; only dedicated shaft junctions stay in `pipeDefs`.
- **Second stairwell parallel pocket** — if a sibling already opened B1/A+ but no landing cell is free in the 25-cell ring, refuse instead of generating a second pocket map.
- **Orphan upstairs dump** — climbing a broken landing no longer teleports into random rock (`CellFinder.RandomCell`); only standable unfogged cells.
- **Flood seep / sump** — pumping restores the original floor instead of leaving shallow water forever (`SetTerrain` + `RemoveTopLayer` was a no-op). Inspect string says if there is no flood in range (Steam Jul 26).
- **Ore hoist singles** — single-item stacks despawn before placing on the partner level so they actually transfer.
- **Shaft-fluid FindMod** — DBH / VE / Rimatomics / Rimefeller pipe comps match Workshop display names (packageId-only lists never attached).
- **Prioritize haul to B1 storage** (`haul-b1-store-v2` / `haul-complete-path-v1` / `haul-needs-parity-v1`) - float menu "Cannot haul… no accessible spot" only checks the current map. *Haul to another level* finds linked shelves, only takes a shaft with a walk to that stockpile, and auto-haul uses the same vanilla "needs haul" rules (designations / no local spot) then finishes with a normal haul-to-cell into the chosen shelf.
- **Climbing upstairs crash** (`orphan-stairs-enter-v1` / `steam-bugfix-enter-v1`) - going up never calls vanilla `PocketMapExit.OnEntered` (it reads `entrance.Map` / `entrance.def.portal` after the teleport and NREs when the host unlinks). Landings teleport via `Notify_ThingAdded` and play their own traverse sound. Enter is refused if the destination map is gone (Steam Aug 12, Bug Reports #16).
- **Auto haul to another floor** (`haul-export-claim-v1`) - loose loot that only *Force haul* would move downstairs now gets picked up automatically when a better stockpile is on a linked floor.
- **Empty second level under mountains** (`mountain-second-level-rock-v1`) - digs and towers over mountain mass keep mineable rock instead of opening a hollow void.
- **Biomes! mountain digs** (`mountain-biomes-hollow-fallback-v1`) - if Biomes! leaves almost no rock, Strata fills a diggable warren so you are not staring at an empty contour.
- **Storage mods (ASF / Neat / Hauler's Dream)** (`weekend-steam-backlog-v1`) - fewer stair haul loops and failed shelf deliveries; cargo stays carried through stairs.
- **Quest maps** (`weekend-steam-backlog-v1`) - Strata shafts will not plant themselves on ancient urban ruins / world quest sites.
- **Chemfuel junction error** - clears the missing research spam with Vanilla Chemfuel Expanded.
- **Mental breaks** (`mental-break-cross-level-v1`) - tantrums, manhunters, and friends can chase across stairs instead of soft-locking on one floor.
- **Orphan stairs** (`orphan-stair-deconstruct-v1`) - unlinked shafts/landings can be deconstructed again (still blocked while a linked floor has your people).
- **Low Food / Low Medicine** (`alert-food-med-levels-v1`) - alerts count stockpiles on every linked floor, not just the surface.
- **Construction reserves** (`construct-reserve-probe-v1`) - builders no longer steal stacks another pawn already claimed.
- **Stuck carriers** (`haul-stuck-carry-v1` / `haul-construct-to-storage-v1`) - no more Wait loops with invisible cargo after a failed stair haul; leftovers go to storage on that floor.
- **Atmosphere** (`atmosphere-thoughts-dll-v1` / `atmosphere-v35-bugfix`) - suffocation/stuffy thoughts load correctly; sealed-room gas sim (opt-in) no longer treats new rooms as instant vacuum; CN/RU strings filled in.
- **Haulers stuck underground** - colonists and Misc. Robots keep returning upstairs for the next load.
- **Cargo dropped at stairs** - hauling / force-build keeps materials through the portal (Pick Up And Haul soft-compat on arrival).
- **Animal cage feed** - stored hay/kibble drops when the cage is removed instead of vanishing.
- **Force-build / prioritize across floors** (`force-build-commute-v1` / `V3 Complete`) - greyed-out build, mine, deconstruct, and haul options on other floors work; Ideology and turret builds included.
- **Mod Options UI** (`modoptions-column-v1`) - all toggles visible again (no more single "View level above" line); options no longer blank out.
- **Pink UI icons** - shaft power gizmos and bad Mine-icon overrides cleaned up.
- **Gravship / ReGrowth** (`regrowth-splash-v1`) - underdeck open no longer black-screens or null-refs with ReGrowth SimpleFX.
- **Stairs vanishing underfoot** (`portal-travel-no-wipe-v1`) - walking through a portal no longer destroys the landing.
- **Gravship stairs vanish on launch** (`gravship-stairs-launch-v1`) — portal `DeSpawn` immunity swallowed Odyssey’s pack, so shafts stayed spawned or were swept off the GravAnchor map without a packed copy; land then skipped `MakeThing` restore. Host shafts may `DeSpawn(WillReplace)` during takeoff/land; leftover sweep only despawns after a successful pack; land `MakeThing`s a missing shaft.

## Older notes

### [2.0] - 2026-07-16

**Strata V2** - dig down, build up, breathe deep; Odyssey gravship stacks.

#### Added
- Tower stairwells / elevators open outdoor Level +N roof decks (Page Up/Down, Levels tab).
- Odyssey gravship stacks: A+/B+ travel with the ship and reattach on landing.
- Living Below buildings (shoring, airlocks, ore hoist, fungus farm, pumps, lamps, scrubbers) plus flood seep.
- Deep threats and quest sites (firestorm, deep siege, cave breakthrough; mine / vault / vent sites).
- Mine gases and breathable-deep atmosphere (O2/CO2, pumps, cages, overlay) - opt-in where noted.
- Gas pipes and cross-level fluid shafts (DBH, VEF, Rimefeller, and friends).
- One colony column: work, food, rest, medical, joy, haul, and raid pursuit across floors.
- Native warren digs or Biomes! Caverns; optional ancient surface stairwell; rich ore / deep gas economy.
- Rotatable colony stairs (commissioned ancient shaft art).

#### Changed
- New levels match parent map size (1:1 stack).
- A+ maps are roof decks (build where roofed below), not full concrete pads.
- Performance options for background floors and throttled systems.
- Elevators research gates on Digging Down.
- Steam / About description updated for V2.

#### Fixed
- Gravship launch/landing crashes and empty-substructure previews.
- Multi-level save load (roof grid, plants, room HUD on upper decks).
- Stair rotation / landing facing.
- Underground incidents and ancient stairwell enter crashes.
- Power, oxygen, gas pipes, fluid junctions, and cross-mod duct conflicts.
- Cross-level haul spam, bill ingredients, Misc. Robots on shafts, sealed-shaft sieges.
- Broad RimWorld 1.6 startup / XML / Harmony compat cleanup.

### [1.0] - Strata V1

Initial release: excavated levels, relays, smoke sim, Levels tab, elevators, shaft power, raid pursuit, cross-level storage and construction, smoke ventilation, pursuing raids, deep insect eruptions, legacy landing migration.
