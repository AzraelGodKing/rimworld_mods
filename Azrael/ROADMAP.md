# Azrael — ROADMAP

## Release

- Current public release is **1.0.1** for RimWorld **1.6 and 1.7** from one source (first public 1.0.0, decided 2026-11-07, AZR-586). No frozen 1.6 build: `1.6/Assemblies` (net472) and `1.7/Assemblies` (net10) come from the same code. The "Azrael 2" Linear tickets shipped in 1.0.0.
- Multiplayer: soft support like Date Night (decided 2026-11-07). The safe-removal Deconstruct runs through a Multiplayer sync method registered by reflection; no Multiplayer DLL ships.

## Shipped (this package)

- [x] Scenario **The Deep Homestead** (forced Azrael, MayRequire Homesteader/Strata)
- [x] Standalone **Azrael** storyteller inject when Homesteader absent (canonical teller lives in Homesteader)
- [x] Series hub (Mod Options → Azrael): loaded mods + versions, live bridges, named conflicts, copy-report
- [x] Hub health: DLC, build stamps, Dubs Bad Hygiene bridges, failed Harmony patch classes
- [x] Safe removal wizard: buildings (incl. minified, blueprints, frames), items anywhere (worn, carried, in graves and shuttles), plants, floors, conditions, hediffs, memories, world objects, factions, saved components, caravan cargo, blockers (Nemesis hunt or truce, colonists on a map the mod generated), deconstruction designated on click
- [x] Load-order conflict warning (series mod loaded after Azrael)
- [x] World-state removal scan: Deep Colony family letters, parked Nemesis world pawn, Deep Colony hediffs on map, caravan, and world pawns
- [x] RU/CN DefInjected for the scenario, forced-storyteller part, and storyteller
- [x] Optional mountain start for The Deep Homestead (default and random starting site favor large hills or mountains)
- [x] Soft Multiplayer support: safe-removal deconstruct is a synced method, applied on click

## Later

- [ ] Custom Azrael portraits (stop reusing Cassandra art) — preferably once, in Homesteader
- [x] Per-incident chance weights for series events under the Azrael storyteller (`Azrael_SeriesIncidentWeights`)
- [x] `XBuildInfo.BuildStamp` convention (AZR-588): Azrael, Strata, Deep Colony, Stormproof, Date Night here; Homesteader, Nemesis, Living World, Niceties, Wave Survival Reforged and NanoHive Reforged in their own release branches
- [x] Living World traffic weights tied to Azrael: `traffic` table + `StorytellerIncidentWeights.TrafficFactor(key)` (AZR-589). Living World reads it (`LivingWorldAzraelHub`).
