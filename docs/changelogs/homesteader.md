# Changelog

Detailed notes for Homesteader only.

## [Unreleased]

- **Cleanup** — the update letter's "full notes" link points at `docs/changelogs/homesteader.md` (the old site path is gone). Forced-storyteller `Apply()` swaps `storyteller.def` in place and calls `Notify_DefChanged()`, matching Azrael, so incident history survives. Living World flavor registers through `LivingWorldCompatApi.Register`. No save-format change.

## [2.0.1]

Player-facing version **2.0.1** (`About.xml` `modVersion`). Stamp `homesteader-2-cleanup`. No save-format change.

- **RimWorld 1.7 reference** — the 1.7 DLL builds against the stable 1.7.5028 game reference instead of the 1.7.4998 unstable one. Every patch target still resolves.
- **Performance: wellsprings** — the drought check a wellspring runs every tick no longer looks up the two drought conditions by name each time; they are bound once.
- **Performance: preserving bills** — whether a bill is a preserving recipe is worked out once per recipe instead of with up to 11 name scans on every ingredient search, and the rot-first sort scores each stack once instead of on both sides of every comparison.
- **Performance: pantry** — home maps rescan their pantry for the larder mood on their own tick (offset by map id) instead of all on the same tick, and the storage buildings are looked up once instead of on every rescan. Running-water vanities look up their fuel once instead of on every beauty check.
- **Fixed (Multiplayer)** — opening the Pantry tab cleared the per-map pantry the larder mood reads, so the player who opened it could see a different larder mood until the next refresh. It now only refreshes the tab's own view.
- **Cleanup** — removed `GetDiscoveredAllergyIds`, the unused `PolyarmoryUtility.TraitDefName`, an allergy roll parameter no caller passed, and unused `using` lines. Dropped the empty `Source/RimWorld17/.gitkeep`.
- **Docs** — Languages README: backstories and the Homesteaders scenario live in `Defs/`, not versioned `1.5/` / `1.6/` folders.

## [2.0.0]

Player-facing version **2.0.0** (`About.xml` `modVersion`). Stamp `homesteader-2-v1`. Ships for RimWorld **1.6** and **1.7** from the same source; 1.6 is not frozen.

AZR-512 AZR-525 AZR-527 AZR-541 AZR-543 AZR-544 AZR-561 AZR-576 AZR-581 AZR-679 AZR-680 AZR-681 AZR-682 AZR-694 AZR-695 AZR-696 AZR-697 AZR-698

### Added
- **Well-stocked larder** (AZR-576, HS-A02) — `ThoughtWorker_WellStockedLarder`, thought `Homesteader_WellStockedLarder`: +2 / +4 / +6 mood at 3 / 6 / 9 distinct preserves in the colonist's own map's Homesteader storage. Per-map pantry snapshots refresh every 250 ticks from the game tick only (`PantryUtility.RefreshMap`), never from UI. Toggle `larderMood`.
- **Rain-aware water** (AZR-576, HS-A13, HS-S02) — `CompProperties_HomesteaderSpawner` / `CompHomesteaderSpawner` extend the vanilla spawner. The rain barrel runs up to 2.5× and the cistern up to 2× in a downpour (unroofed), and both stop during the Odyssey `Drought` / `DroughtInitial` conditions. The inspect pane says why. Toggle `rainAwareWater`.
- **Bees need bloom** (AZR-576, HS-A08) — beehive honey and wax pause unless four flowering plants (food, medicine or decorative, at least half grown, not leafless or dying, in growing season) are within 9.9 cells. Checked every 1,000 ticks. Toggle `beesNeedBloom`.
  - Both use the vanilla countdown and the existing `saveKeysPrefix` values (`rainwater`, `cistern`, `honey`, `beeswax`), so old saves keep their progress. No new saved fields.
- **Festival completion** (AZR-581, AZR-682) — the festival counts only its own map's pantry. Pumpkin pie or cider in that pantry lifts it one step. A trader caravan is queued one to three days later. The letter names the preserves on the table. The Ideology precept and maypole ritual are not done yet (ticket stays open).
- **Pantry tab** — stock rows show the best landrace bonus held (AZR-698). The sort choice is kept between sessions in mod settings (AZR-696). The festival letter already has vanilla's "Jump to location" button for the maypole (AZR-697; no code change).
- **Soft Multiplayer** (AZR-527) — `HomesteaderMultiplayer` registers `HomesteaderSync.SetGameplay`, `RerollTastes` and `AddBill` through `Multiplayer.API.MP.RegisterSyncMethod`, found by reflection (no DLL), the Date Night pattern. Every UI action that changes the game goes through `HomesteaderSync`. The two-client test is still to do.
- **Visuals** (AZR-577) — `HomesteaderVisuals`: a panning heat haze (`SkyOverlay.DrawWorldOverlay`) during `GameCondition_KatsHeatDome`, and two spreading water rings on the stone fountain while it has water (`CompFountainWater`, reusable by a waterwheel; the fountain now draws `MapMeshAndRealTime`). Selecting a passive cooler outlines every cooled cell with `GenDraw.DrawFieldEdges` from the per-map grid. Vanilla shaders and two new textures only (no custom shader, RenderTexture or AssetBundle), so it runs the same on 1.6 and 1.7. Draw-only, no `Rand`, nothing ticks. Settings `showCoolingOverlay` and `showEffects` (per computer).
- **Living World flavor** (AZR-722, HS-S01) — `LivingWorldFlavor` registers with `LivingWorld.LivingWorldSignals` by reflection (Deep Colony's pattern). A `FamineRumor` or `RefugeeFlight` the player has heard of shows a neutral message about the home map's pantry. Messages only, no state; the pantry rescan runs inside Living World's sim tick, so it is the same on every Multiplayer client.
- **Compatibility matrix and frozen names** (AZR-562) — `COMPATIBILITY.md` lists every soft link with 1.6 and 1.7 columns, the defNames, class and `saveKeysPrefix` values other mods and saves rely on, and `Homesteader.ScenPart_ForcedStoryteller` as the canonical forced-storyteller part. `Tests/ModChecks/HomesteaderContract.cs` fails if any frozen name changes. `About.xml` marks standalone Wellspring (`AzraelGodKing.Wellspring`) incompatible. The Azrael hub's `Wellspring_HandDugWell` check is correct (that def ships in Homesteader), so the hub needs no change.
- **Build stamp** (AZR-588) — `HomesteaderBuildInfo.BuildStamp` follows the series convention the Azrael hub reads.
- **Per-save gameplay settings** (AZR-527) — `GameComponent_HomesteaderGameplay` saves spoilage triage, allergy flare, favourite-food mood, coop egg interval, the Kats toggle and the three content toggles as `hsGameplay`. New games copy the mod-settings defaults; a pre-2.0 save copies them on its first load (`hsGameplaySeeded`). In game, the settings window edits this save and applies on close through the synced `SetGameplay`, and the choice also becomes the new-game default. Mod settings keep the same flat keys, so 1.x settings files keep their values. Display options (cooling inspect line, refresh pack, reveal allergies) stay per computer.

### Changed
- **Tastes only for pawns the colony feeds** (AZR-527) — favourites and allergies roll for colonists, prisoners, slaves and hosted guests (`IsTasteEligible`), on spawn or on the first food event. Raiders, visitors and traders are never rolled. Saving drops tastes for pawns that no longer exist; a pre-2.0 save also drops non-colony tastes once on its first load (`hsTastesPruned`). Kidnapped colonists keep theirs.
- **Tastes tab is read-only** (AZR-527) — `TryPeekTastes` never rolls, so opening the tab cannot advance `Rand`. A pawn with no tastes yet shows "Not known yet". The god-mode reroll goes through `HomesteaderSync`.
- **Stale caches** (AZR-527) — the cooling lookup and the pantry stock and Make caches are cleared when a game is created or loaded (map ids repeat across saves). A cache from a later tick is never treated as fresh.
- **Harvest festival** (AZR-680) — saving drops festival years for maps that no longer exist.
- **Outlander trader patch** (AZR-541) — `PatchOperationConditional`: if `OutlanderFactionBase` is gone, the supplier goes onto `OutlanderCivil` / `OutlanderRough` lists when they have one, otherwise it is skipped without an error.
- **Performance** (AZR-561, AZR-679) — behaviour unchanged:
  - Def flags by `ThingDef.index` (rottable, landrace, maple sap, aging) let the `AmbientTemperature`, plant growth/yield and market-value hooks leave before any comp or map lookup.
  - Cooled cells are a per-map `float[]` by cell index instead of a `Dictionary<IntVec3,float>`. Each map keeps its own set of coolers, maintained on spawn and despawn, so a room rebuild no longer walks every artificial building.
  - Food allergen matching uses a per-`ThingDef` 13-bit mask computed once; pawns with no discovered allergy skip the matcher. The favourites component is cached instead of `GetComponent` per food candidate.
  - The landrace and maple `YieldNow` postfixes are merged. Polyarmory binds its trait through `HomesteaderDefOf` and reuses its search buffers.
  - The pantry Make page indexes Homesteader recipes and their work tables once; stock and Make rows build their text once per scan. The Tastes tab re-reads at most twice a second.
  - Chicken coop, beehive and solar still tick Rare (spawner only). The rain barrel, cistern and water tower stay Normal because Dubs Bad Hygiene adds its comps to them.
- **Package layout** (AZR-525) — one set of defs for both game versions. The Homesteaders scenario (was `1.6/Defs`) and the backstories (was `1.5/Defs`) moved to root `Defs/`. `LoadFolders.xml` loads `/` plus `1.6` or `1.7` (assemblies only) plus `Odyssey` when Odyssey is active. Def names and classes are unchanged.
- **.NET 10 build for 1.7** (AZR-543) — `Homesteader.1.7.csproj` targets net10.0 against `Krafs.Rimworld.Ref` 1.7.4998-unstable and Lib.Harmony 3.0.0-rc.4. The 1.6 build stays net472.
- **Private fields** (AZR-543, AZR-695) — `PrivateAccess` binds `RegionAndRoomUpdater.map` and `GraphicData.cachedGraphic` with `[UnsafeAccessor]` on 1.7 and Harmony `FieldRef`s on 1.6, probed once at startup. No `FieldInfo.GetValue` on the room-rebuild path. A missing field logs one warning; the room hook then falls back to the 250-tick rescan, and the refresh pack logs an error and keeps the original art instead of silently doing nothing.
- **Refresh texture pack is startup-only** (AZR-541, AZR-577) — swaps def art once at startup, before any map exists. `Thing.graphicInt` is no longer touched and spawned things are never rebuilt. The toggle takes effect on the next start.
- **Kats Effect** (AZR-694, AZR-681) — the heat-dome def is looked up silently, and a pawn-generation failure (a third-party race or xenotype) is caught: Kats does not appear and the letter says so. The fallback race word is translated.
- **Save compatibility** (AZR-544) — no class, namespace or save key was renamed. New keys only: `hsGameplay`, `hsGameplaySeeded`, `hsTastesPruned`.
- **Allergen plurals** (AZR-578) — a token followed by a plural `s` still matches (`ScrambledEggs`, `Walnuts`), so modded plural food names are no longer missed. Word and camelCase boundaries are unchanged: `Eggplant`, `RawVeggies`, `Donuts` and `Crabapple` never match. Masks are computed at startup, so this needs no save change.
- **Translations** (AZR-578) — Russian and Chinese DefInjected for the `Azrael` storyteller, `Homesteader_ForcedStoryteller`, the `Homesteader_Homesteaders` scenario (label, description, summary, start text), the four backstories, and the Odyssey `Homesteader_CureFish` / `Homesteader_SmokeFish` recipes (under `Odyssey/Languages`, so they load only with Odyssey). The Azrael storyteller description now mentions the day-30 first raid, matching Azrael's standalone copy.
- **Logic tests** (AZR-578) — `Source/Pure/HomesteaderPure.cs` holds the rules that need no game: allergy token matching (and the token table), taste-list `Pack`/`Unpack`, aging tiers and value factors, maple yield, larder and festival stages. `Tests/Homesteader.Tests` runs them in CI, plus a check that every `Patches/*.xml` xpath naming a Homesteader def finds it.
- **Nullable reference types** on every Homesteader file, no warnings on either build. `HomesteaderMod.Settings` is never null. `AllergyCatalog` and `PreserveCatalog` indexes are built eagerly.

### Internal
- Removed unused `LandraceUtility.DropSavedSeed(Plant, CompLandrace)` overload. Harvest still calls the four-argument form. No gameplay change.

## [1.5.1]

Player-facing version **1.5.1** (`About.xml` `modVersion`). Startup writes `[Homesteader] v1.5.1 loaded from ...` in Player.log (`landrace-aura-kats-v1`).

AZR-526 AZR-528

### Changed
- **Separate 1.6 and 1.7 assemblies.** Official 1.6 loads `1.6/Assemblies/Homesteader.dll` with the 1.6 scenario folder. Unstable 1.7 loads `1.7/Assemblies/Homesteader.dll` and still reads the Homesteaders scenario from `1.6/Defs` without loading the 1.6 DLL.

### Fixed
- **Landrace seed save** (AZR-526) — harvesting mature landrace crops that despawn on collect still drops an improved saved seed.
- **Maypole / statue auras** (AZR-526) — maypole, 27 statues, and monuments now tick so the cheer hediff refreshes instead of vanishing after 50 ticks.
- **Kats Super Chat silver** (AZR-528) — takes silver from stockpiles when there is no orbital trade beacon; letter only claims silver when it was actually removed.
- **Allergy matcher** (AZR-528) — Egg / Nuts / Crab tokens use word and camelCase boundaries so Veggie meals, donuts, and crabapples no longer false-match.

## [1.5.0]

Player-facing version **1.5.0** (`About.xml` `modVersion`). Startup writes `[Homesteader] v1.5.0 loaded from ...` in Player.log (`harvest-aging-v1`).

### Fixed
- **Landrace drought** — the drought bonus now offsets drought.

### Changed
- **Workshop preview** — new `About/Preview.png` (farmstead and root cellar). Docs card synced.
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.
- Removed unused content: the old Legacy scenario def, an empty Adaptive Storage patch, the leftover Adaptive Storage `loadAfter` entry, unused allergy helpers, and the unread `letterText` on the Kats incident (plus its Chinese and Russian lines). Pointed monument comments at `Thoughts_Homestead.xml`. No gameplay change.
- Languages README no longer lists `1.5/` as a scenario folder (`1.5/` is backstories only; scenarios live under `1.6/`).

## [1.4.1]

Player-facing version **1.4.1** (`About.xml` `modVersion`).

AZR-457

### Changed
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.

## [1.4.0]

Player-facing version **1.4.0** (`About.xml` `modVersion`). Startup writes `[Homesteader] v1.4.0 loaded from ...` in Player.log (`harvest-aging-v1`).

AZR-263 AZR-264 AZR-362 AZR-363 AZR-364 AZR-365 AZR-366 AZR-367 AZR-368 AZR-369 AZR-370
### Added
- **Harvest festival** (AZR-263, HS-A01) — once a year, on the first autumn day a home map has a harvest maypole, colonists there celebrate. Mood lasts 3 days and scales with pantry variety: lean (+3), festival with 3+ preserve kinds (+6), bountiful with 6+ (+10). Letter points at the maypole. Biomes without autumn hold it in Septober. Not an Ideology ritual yet.
- **Cellar aging** (AZR-264, HS-A03) — cheese, waxed cheese, smoked cheese, and cider age while stored in a root cellar, springhouse, or icehouse range: aged at 5 days (x1.1 value), well-aged at 15 (x1.25), vintage at 30 (x1.5). The icehouse ages at half speed. Tier shows in the item label and inspect pane; stacks merge as a weighted average.
- **Maple sugaring season** (AZR-363, HS-A12) — sugar maple sap yield follows the season: strongest in a cool spring, slower in fall and winter, nearly dry in summer. The tree's inspect pane says how the sap is running.
- **Pantry Contents sort** (AZR-370) — sort the In store list by most stock, name, or spoiling soonest.
- **Pick the workbench** (AZR-369) — on What I can make, Add bill opens a list when more than one station qualifies (with map name and current bill count); hovering highlights the station.
- **Saved seed progress** (AZR-368) — landrace yield / frost / drought bonuses and generation now show on seeds and crops for every player, not only in Developer mode.

### Fixed
- **Pantry jump button** (AZR-362) — the "closest to spoiling" row has its Jump button back.
- **Passive cooling after a game update** (AZR-364) — the room-rebuild hook targets the public method by compile-checked name. If the hook is ever missing, cooled cells rescan every 250 ticks instead of going stale.
- **Landrace frost/drought after a game update** (AZR-365) — growth hooks use compile-checked property names. If either hook is missing, the inspect pane says those bonuses are inactive instead of showing numbers that do nothing.
- **Spoilage-first bills after a game update** (AZR-366) — if the private bill-ingredient hooks fail to apply, the settings page says preserving bills no longer sort rot-first, and Player.log gets a warning.

### Changed
- **Settings window** (AZR-367) — gameplay dials are pushed into defs only when a value changes, not every frame the page is open.

## [1.3.1]

AZR-260 AZR-261 AZR-262 AZR-265 AZR-266

### Added
- **Gameplay settings pack** (AZR-265, HS-Q04) — allergy flare intensity, favorite-food mood strength, chicken-coop egg interval multiplier, Kats Effect on/off, and passive-cooling inspect verbosity. EN/CN/RU keyed strings.
- **Composted soil default texture** (AZR-266) — `Homesteader_CompostedSoil` uses `Homesteader/Terrain/CompostedSoil` instead of sharing `Wellspring/Terrain/IrrigatedSoil`.

### Fixed
- **Homestead supplier caravan** (AZR-260) — patch appends to `OutlanderFactionBase`/`caravanTraderKinds` so every outlander faction inherits the supplier without replacing the inherited list.
- **Passive cooling cache** (AZR-261) — cooled-cell map rebuilds when `RegionAndRoomUpdater` rebuilds rooms (layout changes), not only on cooler spawn/despawn.
- **Research tab CN/RU** (AZR-262) — DefInjected `generalTitle` / `generalDescription` for `ResearchTabDef` Homesteader.

### Deferred
- **Harvest festival ritual** (AZR-263 / HS-A01) — Ideology-aware maypole ritual is a larger feature ship.
- **Aging preserve quality tiers** (AZR-264 / HS-A03) — cellar aging quality tiers need dedicated tick/comp work.

## [1.3.0]

### Changed
- **Version baseline** — minor bump to start the next ship cycle above current Steam / Nexus / GitHub releases. No Workshop/Nexus upload in this change.

## [1.0.4]

Player-facing version **1.0.4** (`About.xml` `modVersion`). Startup writes `[Homesteader] v1.0.4 loaded from ...` in Player.log (`pantry-make-v1`).

AZR-108 AZR-147

### Added
- **What can I make** (`pantry-make-v1`, AZR-147) — pantry tab page against player-home slot-group stock (stockpiles and storage, not caravans). Homesteader recipes, recipes on Homesteader worktables, and recipes with an explicit Homesteader product or fixed ingredient, split into can-make-now (batch count + add bill on the first matching work table), one ingredient short (name + amount), and locked (research or unbuilt station). Cached 60 ticks; invalidated on tab open.

### Changed
- **Little guy announcement letter** — the trait stays. The one-time “new trait” mail on load is gone.

### Fixed
- **UTF-8 BOM on storage defs** (`xml-bom-v1`, AZR-108) — `Defs/ThingDefs_Buildings/Buildings_Storage.xml` started with a UTF-8 BOM. Nexus load logs named later files (`Recipes_Fish`, the Homesteaders scenario, 1.5 backstories, designation categories) as `unknown parse failure` during `CombineIntoUnifiedXML`; those files are well-formed. Stripped the BOM. `scripts/validate_mods.py` now fails on a BOM in any mod XML.

## [1.0.3]

Player-facing version **1.0.3** (`About.xml` `modVersion`). Startup wrote `[Homesteader] v1.0.3 loaded from ...` in Player.log (`update-news-v1`).

### Changed
- **Optional art pack** — `Textures/HomesteaderRefresh/` stays in git but is `export-ignore` for Workshop / CI zips (~7 MB). `TextureRefresh.PackPresent()` looks for `HomesteaderRefresh/Apparel/Overalls`; if missing, originals stay on and the settings toggle is replaced with a keyed tip (EN/RU/CN). Drop the folder into the installed mod to enable Use refreshed textures.

### Added
- **Update letter** (`update-news-v1`) — loading a colony sends a PositiveEvent letter with the current `About/changelog.txt` block and a Full notes link. Little-guy trait letter is unchanged.
- **Pantry tab** — colony tab over root cellar / icehouse / springhouse / preserves shelf / crates / barrels: distinct preserved kinds, days of food at 1.6 nutrition per colonist, next stack to rot. EN/RU/CN.
- **Spoilage triage** — same `FoodOptimality` postfix as favorites (AZR-36); `CompRottable.RotProgressPct` bias. Preserving bills sort ingredient lists rot-first. Setting on by default.
- **Preserve crate** — `Homesteader_PackPreserveCrate` at jam cauldron and canning kitchen (15 mixed pantry goods). Homestead supplier may stock 0–3 crates.
- **Seed saving / landrace** — harvest of barley, pumpkin, herbs, sugar beet, flax drops a seed with hidden `CompLandrace`. Sowing consumes the best matching seed on the map. Yield / frost / drought caps at +25%. DevMode inspect only.
- **Which station FAQ** — Workshop description and docs spell out drying rack vs curing rack, cellar vs icehouse vs springhouse, and hearth vs wood stove so similar names are not treated as duplicates.
- **Homestead architect tab** — crates, barrels, pallet, hayloft, cellars, icehouse, springhouse, cistern, and water tower moved off Furniture (Steam Aug 6). Adaptive Storage Framework does not get those buildings (it has no Storage tab); the Homestead tab stays.
- **Update idea pool** — Workshop QoL (architect tab, ASF Storage patch, texture audit, settings) plus pantry/yard/farmstand/waterwheel phases. Goat pen stays removed; dairy shed is the livestock follow-up. Spec: [docs/ideas/homesteader-updates.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/homesteader-updates.md).
- **Optional texture refresh** — Mod Options → Homesteader → "Use refreshed textures" (off by default). Original sprites are kept. The new pack gives every building, item, plant, and floor its own unique texture (no more shared jam/cellar/etc. placeholders); orchard trees and composted soil get dedicated art too. `_*_{north,south,east,west}` files are one building from four camera angles, not four different objects. Curing rack refresh redone as one mixed-charcuterie rack (hams, sausages, bacon slab, netted salami) with matching facings. Diggo keeps brought `art/brought/HippoDogPlushie.png`; the 27 statue keeps brought `art/brought/27_2.0.png` (neither is in the refresh swap). Outliers that read as product photos, RPG loot, or true-isometric renders (apparel, power buildings, maypole, monuments, grand 27, shark plushie, chicken coop, beehive, icehouse/root cellar/springhouse, solar still, water tower, orchard trees, crops, jam/mason jar/pie/cans) were redrawn against actual Core sprites (wood-fired generator, cowboy hat, oak/maple, chess table, sculptures): thick dark outlines, muted palette, flattened top-down 3/4 camera. EN/CN/RU settings strings. Restart if sprites look stale after toggling.
- **Azrael storyteller** — Cassandra-style pacing with slightly more Misc / ThreatSmall (series flavor). Canonical package; the optional Azrael showcase mod only injects this teller if Homesteader is not loaded.
- **ForcedStoryteller scen part** — Homesteader.ScenPart_ForcedStoryteller so Homesteaders (and sibling mod scenarios via MayRequire) can lock Azrael.
- **Homesteaders scenario** — locks Azrael storyteller on start.
- **Little guy trait** — flavor-only trait (`Homesteader_LittleGuy`) with no gameplay effects; one-time mail on first load after update announcing it.
- **CN / RU language packs** — Chinese Simplified and Russian Keyed + full DefInjected (buildings, items, plants, recipes, research, thoughts, hediffs, incidents, and related defs).

### Fixed
- **RimWorld 1.6 only** — dropped 1.4 / 1.5 from `supportedVersions` and `LoadFolders`. The shipped DLL is built against 1.6 refs; those older listings loaded a mismatched assembly.
- **Guarded Harmony** — each patch class is applied on its own; one missing target logs and skips instead of aborting cooling and favorite foods. Classes without `[HarmonyPatch]` are skipped (JobDriver `Cleanup` is not a Harmony auxiliary).
- **Food search** — favorite / discovered-allergy checks use a runtime `HashSet` per pawn instead of splitting packed strings on every `FoodOptimality` candidate.
- **Root cellar ambient temp** — map cooler is cached; non-rottable defs skip the postfix; `HasAnyCooling` stays the first real gate.
- **27 statue / monument textures** — downsampled to 256² (512² for the 2×2 grand statue), including the refresh pack copies.
- **CN / RU Keyed** — added the missing `Homesteader_ScenPart_ForcedStorytellerSummary` string.
- **Azrael storyteller (1.6)** — comps rewritten to match Cassandra Classic (valid disease / quest / raid-beacon fields); portraits use `CassandraClassic` art so the teller loads without XML / missing-texture errors.
- **ASF hid Homestead storage** — Adaptive Storage Framework has no `ASF_Architect` tab. The old patch moved crates/cellars/cisterns there and deleted `Homesteader_Storage`, so those buildings vanished whenever ASF was a dependency.
- **Meal allergies** — flares and food AI now inspect `CompIngredients`, so simple/fine meals cooked with milk, wheat, eggs, or fish match.
- **Storage capacity copy** — descriptions use per-cell `maxItemsInCell` totals (hayloft 8, large crate 24, root cellar 24, icehouse 16, springhouse 6).
- **Handheld soap** — wash consumes a bar (`CompUseEffect_DestroySelf`); the tub already used fuel.
- **Allergy catalog** — pumpkin pie, ploughman's lunch, bread, flapjacks, and toast-and-jam match milk and/or wheat.
- **Root cellar description** — UTF-8 dash and `5°C` instead of mojibake.
- **Cistern / water tower** — ShelfBase storage parity so bills/hauling see contents.
- **Dubs Bad Hygiene plumbing** — `PatchOperationFindMod` matches the Workshop display name so pipe comps actually attach.
- **Quilted bed blanks Furniture UI** — added `CompProperties_AffectedByFacilities` (BedWithQualityBase PlaceWorker NRE without it, same class of bug as bedroll).
- **Crates / barrels invisible to cook & cure bills** — Homesteader `Building_Storage` defs now match vanilla ShelfBase parity (`ignoreStoredThingsBeauty`, `Blueprint_Storage`, `storageGroupTag`, `disallowNotEverStorable`), including icehouse / springhouse. Should also unstick curing-rack “only salt works” when meat was parked in ingredient barrels.
- **Allergy flare without eating** — food allergy hediff / discovery no longer run from `ThoughtsFromIngesting` (also used by food AI and ingest menus). Reactions apply only on real `Thing.Ingested`.

### Changed
- **Water building ladder** — each step earns the upgrade: rain barrel is a cheap weathering trickle; cistern stores eight stacks, stops rot, and fills itself; water tower holds twenty-four stacks, catches faster, and hauls as Critical. Hand-dug well stays five jugs on demand; deep well hauls twenty for little extra work. Solar still is the arid sidegrade (boiled water, not a faster barrel). Stone fountain drinks ~2 water jugs/day (auto-refuel); +32 beauty only while flowing.
- **Refresh wood-burning generator** — redrew `HomesteaderRefresh/Buildings/WoodGenerator.png` to match Core wood-fired generator packing (compact 1x1 firebox + cylinder, log hopper, grate glow, chimney) with clean alpha instead of the muddy outlined-eaten blob.
- **Refresh wood stove** — redrew `HomesteaderRefresh/Buildings/WoodStove.png` as a compact Core-style 1x1 cast-iron stove (cook plate, chimney, grate glow, side logs) instead of the photoreal render.
- **Refresh battery bank** — redrew `HomesteaderRefresh/Buildings/BatteryBank.png` as a 2x2 industrial cell rack (wood frame, beige tops, copper posts) instead of a grid of AA-battery icons.
- **Refresh compact battery** — redrew `HomesteaderRefresh/Buildings/CompactBattery.png` as a chunky Core-style 1x1 industrial cell (beige top, copper posts, wood cradle) instead of the tiny UI battery icon.
- **Refresh curing rack** — redrew all four Graphic_Multi facings as one 2x1 mixed-charcuterie rack (ham, sausages, bacon slab, netted salami, salt bowls) from four camera angles, Core outlines instead of the painterly still.
- **Refresh drying rack** — redrew all four Graphic_Multi facings as one 3x1 low slatted table (jerky strips, fruit leather, dried mushrooms) from four camera angles, Core outlines instead of the photoreal lattice.
- **Refresh grain mill** — redrew `HomesteaderRefresh/Buildings/GrainMill.png` as a compact Core-style 1x1 hand mill (millstone, grain hopper, crank, flour spout) instead of the photoreal stone basin.
- **Refresh harvest maypole** — redrew `HomesteaderRefresh/Buildings/HarvestMaypole.png` as a Core-style tall pole with wheat and ribbons; ribbon gaps are true alpha instead of filled white.
- **Refresh hayloft** — redesigned all four Graphic_Multi facings as one 2x1 open elevated wood loft (hay bales, stilts, peaked roof, ladder) from four camera angles; gaps under the loft are true alpha instead of filled white.
- **Refresh icehouse** — redesigned as four Graphic_Multi facings of one 2x2 thick-walled ice cellar (stone, wood frame, packed ice, sawdust, roof vent). Refresh swap uses `Graphic_Multi` and enables rotation; the original def stays `Graphic_Single` / non-rotatable so toggle-off still works.
- **Refresh compost heap** — redrew `HomesteaderRefresh/Buildings/CompostHeap.png` as a compact Core-style 2x2 open-front wooden slat bay (dark compost mound, straw, steam, pitchfork) instead of the photoreal two-bay isometric bin.
- **Refresh beehive + beeswax candle** — redrew as compact Core-style 1x1s: wooden Langstroth hive box (matches the def, not a straw skep) and a fat outlined candle in a dish instead of the photoreal paint.
- **Refresh brewing bench** — redrew all four Graphic_Multi facings as one wood bench (copper kettle, keg, bottles) from four camera angles, Core outlines instead of the painted still.
- **Refresh butter churn** — redrew `HomesteaderRefresh/Buildings/ButterChurn.png` as a compact Core-style 1x1 wooden dash churn (stave barrel, hoops, lid, T-handle dasher) instead of the photoreal render.
- **Refresh canning kitchen** — redrew as four Graphic_Multi facings of one 2x1 wood-fired canning station (water-bath pot on a grate, mason-jar rack). Refresh swap uses `Graphic_Multi`; the original def stays `Graphic_Single` so toggle-off still works.
- **Refresh checkers table** — redrew `HomesteaderRefresh/Buildings/CheckersTable.png` as a compact Core-style 1x1 wooden table with a carved board, red/cream pieces, and short wood legs instead of the white chess-table pedestal.
- **Refresh cheese press + cider press** — redrew as compact Core-style 1x1s with distinct silhouettes: low table + hoop mold + cheese wheels versus fat slatted barrel + juice bowl + apples (not matching gallows-style screw frames).
- **Chicken coop** — replaced hay-bin placeholder sprite with a proper henhouse graphic (`Textures/Homesteader/Buildings/ChickenCoop.png`).
- **27 statue** — replaced in-game sprite with brought `27_2.0` art (installed as-is at `Textures/Homesteader/Buildings/Statue27.png`).
- **Diggo the plushie** — replaced in-game sprite with brought `HippoDogPlushie42` art (installed as-is at `Textures/Homesteader/Buildings/HippoDogPlushie.png`).

### Removed
- **Goat pen** — building and texture removed (`Homesteader_GoatPen` / `GoatPen.png`).

### Fixed
- **Passive cooling performance** — root cellar / icehouse / springhouse cell cache rebuilds only when a cooler spawns or despawns (dirty flag), not every 250 ticks; `AmbientTemperature` early-outs when the map has no cooled cells.
- **Environmental allergy scans** — check one colonist per pulse (rotated) so Mold/PetDander map scans no longer hit everyone on the same tick.
- Favorite-food Harmony patch updated for RimWorld 1.6 (`FoodUtility.ThoughtsFromIngesting` now returns `List<ThoughtFromIngesting>` instead of `List<ThoughtDef>`), stopping the Homesteader static-constructor crash.
- Wellspring research nodes use non-negative `researchViewY` (negative coords are treated as unset by the game).
- Lard no longer has Nutrition without ingestible properties; apple juice sets `socialPropernessMatters` to avoid warden prison-cell food loops.
- Pawns can work homestead production stations again (jam cauldron, hearth, drying rack, mill, brewery, etc.). Stations had bills and recipes but no `WorkGiverDef` with `fixedBillGiverDefs`, so `WorkGiver_DoBill` never considered them — colonists could build and set "do forever" bills but would not interact. Note: wood-fired stations (jam cauldron, hearth, smokehouse) still need fuel before work starts.
- **Sugar, butter, and cream are used in recipes again.** Jam needs sugar; bread and flapjacks need butter; cheese is pressed from cream + rock salt; butter is churned from cream (skim milk first); porridge and cider use sugar. Cider no longer accepts hay or fungus.
- **Rock salt** now trains Cooking (matches the Cooking workgiver) instead of Construction.
- **Research gates match the tree:** curing rack, smokehouse, hayloft, and ingredient barrel need Primitive homestead; mill, churn, pickling crock, and hearth need Farmstead crafting; washer toss, log bench, and 27 statues need Homestead comforts.
- **Root cellar** now passively cools stored food (C#): items on the cellar use ambient temperature capped at 5°C for spoilage, so summer heat no longer cooks the pantry. Requires Harmony.
- **Advanced battery** can be rotated; **washer toss barrel** is no longer rotatable (single graphic).
- About and research blurbs updated for dairy/sugar pipelines, costs, and unlocks.
- 27 monument/statue aura now grants a visible **statue of 27** moodlet (+27) in the Mood tab. The aura hediff includes `HediffCompProperties_Disappears` (required by vanilla `CompCauseHediff_AoE` to refresh while in range), and the mood uses Core `ThoughtWorker_Hediff` like joywire.
- Renamed `Homesteader_Statue27` to `Homesteader_StatueTwentySeven` — RimWorld rejects ThingDef names ending in a digit (blueprint/frame/install defs inherit the suffix and fail validation too).
- Restored shark plushie and 27 monument/statue sprites from the original concept art references (replacing the tiny regenerated placeholders that lost the intended look).
- Overalls now draw on the pawn again. They previously pointed at the vanilla `Pants/Pants` worn texture, which doesn't exist (vanilla pants have never been rendered on pawns), so nothing was drawn and render errors were logged. Overalls now use the TribalA worn graphic - the only stuff-colored torso+legs worn art in the game - so they read as work clothes covering torso and legs in the fabric/leather they're made from.
- Removed invalid `harvestDestroys` tag from apple, cherry and maple orchard plants (not a PlantProperties field in 1.6; regrowth is already handled by `harvestAfterGrowth`).
- Bread, porridge, trail stew and hearty stew now inherit from the correct vanilla meal base (`MealBase` instead of the non-inheritable `MealSimple`/`MealFine` defNames), restoring their thingClass, food type, rot ticking and eat sounds/effects.
- Homestead supplier caravan patch now targets the `OutlanderCivil` def node directly; the old xpath failed because `caravanTraderKinds` only exists on the abstract outlander base def.
- Homesteaders scenario: corrected the starting pawns config page def name (`ConfigPage_ConfigureStartingPawns`) and added the RimWorld 1.6 `surfaceLayer` block. The scenario now ships as version-specific copies (`1.6` and `Legacy` load folders) so 1.4/1.5 remain supported.
- Checkers and washer toss joy givers now declare the joy kind matching their vanilla jobs (Gaming_Cerebral / Gaming_Dexterity) and require manipulation.
- Beehive uses the `Building` thing class so it can be deconstructed and minified without config errors.
- Removed duplicate thing categories inherited from parents (log bench, rocking chair, quilted bed: BuildingsFurniture; cider, mead: Drugs).
- Root cellar no longer lists thing categories, since it is intentionally not minifiable.
- Honey is now flagged with `socialPropernessMatters`, preventing warden food-delivery loops in prison cells.

### Added
- **Polyarmory trait** — pawns with it treat their polycule (lovers and polyarmory metamours) as fine bedmates: no SharedBed jealousy, and `WillingToShareBed` allows multi-person / Polyamory Beds setups.
- **Tastes tab** on humanlike pawns — lists **5 favorite foods** and allergies. Allergies stay hidden as “Unknown sensitivity” until discovery.
- **Rare allergies** — roll heavily favors **None**; otherwise Big-9 style food (milk, eggs, peanuts, tree nuts, wheat, soy, fish, shellfish, sesame) or environmental (pollen/hay fever, dust mites, pet dander, mold). Soft-medium flare (mood −10 + short hediff); food AI avoids discovered food allergens. Never lethal.
- Allergy **None** stays hidden as “Unknown sensitivity” (same as real allergies) so an empty list does not reveal immunity; DevMode reveal still shows None.
- Favorites list removed from the pawn inspect/basic info string; favorites only appear on the **Tastes** tab.
- Mod settings (DevMode): **Reveal allergies** — show names on the Tastes tab before discovery.
- Tastes tab **DEV: Reroll tastes** only appears when God mode is on.
- **Kats Effect** — rare Misc storyteller event that only fires when a finished 27 statue/monument is on the home map. Hybrid anomalous-broadcast letter (with a short Foundation addendum), temporary heat dome (~+10°C), short brain-rot hediff, 27-silver Super Chat (or hostile Kats if unpaid), and a personal Kats directive mood (+12, ~1 day). Min refire 27 days.
- `Languages/English/Keyed/Homesteader.xml` — all C# player strings (wash tub, passive cooling, favorite food inspect, Kats Effect letter body) with `.Translate()` wiring.
- `Languages/README.md` — translator guide (Keyed + DefInjected layout, package id).
- **Homestead livestock:** chicken coop (periodic eggs); animal mash recipe at the hearth (barley/pumpkin/hay).
- **Charcuterie:** render lard or tallow from meat; stuff sausage from salted/smoked meat or jerky + fat + herbs (hearth).
- **Homestead textiles:** flax crop, spinning wheel (flax/wool → homespun cloth), loom (quilt); quilted bed now costs a homestead quilt (comforts + textiles).
- **Soil & cold storage:** compost heap (compost → fertilizer), composted soil terrain (1.45 fertility), icehouse (≤0°C), springhouse (≤8°C) — reuse root-cellar cooling.
- **Pantry craft:** canning kitchen (mason jars, canned stew/jam), cider press (apple juice) + ferment juice at the brewing bench, wash tub (refuel with soap, use for freshly washed mood).
- Research: livestock, textiles, soil and cold storage, pantry craft. Crafting workgiver covers spinning wheel, loom, and compost heap.
- Soap can render with lard or tallow as well as butter. Preserves shelf accepts sausage, canned goods, juice, and rendered fats.
- **Dubs Bad Hygiene soft-compat** — when DBH is loaded, rain barrel / cistern / water tower gain plumbing pipe + water storage (caps 100 / 2000 / 8000); hand-dug well acts as a primitive groundwater source; deep well is a piped deep inlet. Jug water for irrigation is unchanged. Optional only (soft `loadAfter`).
- **Dedicated research tab** — all Homesteader projects live under their own *Homesteader* tab (no longer on Main).
- Preserves shelf now also accepts butter, cream, beeswax, bread, flapjacks, pantry meals, and Odyssey salted/smoked fish.
- Homesteader C# assembly (`Homesteader.dll`) for root cellar cooling; requires the Harmony mod.
- **Pantry meals** at the hearth: toast and jam (bread + jam), ploughman's lunch (bread + cheese + pickles), and honey porridge (grain + honey, joy bonus).
- **Honey and maple syrup** can stand in for sugar in jam, porridge, and cider.
- Dried herbs now season trail stew and hearty stew.
- Homestead supplier also stocks butter, maple syrup, bread, soap, waxed cheese, and cider vinegar.
- **Pumpkin pie** and **buttermilk biscuits** at the hearth; churning butter now also yields **buttermilk**.
- **Cider vinegar** (from cider) and **vinegar pickles**; dedicated **apple cider** brew from orchard apples.
- **Waxed cheese** (cheese + beeswax) and **smoked cheese** (smokehouse).
- **Homestead soap** (beeswax + butter) — use a bar for a freshly washed moodlet.
- **Harvest maypole** grants nearby harvest cheer (+6 mood).
- Taste thoughts for jam, cheese, flapjacks, toast, pie, and biscuits.
- **Favorite food** (C#): every humanlike with a mood (colonists, guests, raiders, etc.) rolls a favorite from Homesteader foods plus vanilla meals/treats. Shown on inspect; eating it gives +8 mood and a food-preference bonus.
- Root cellar cooling now also chills spoilables in adjacent indoor cells.
- **27 monuments (two styles):** build either a golden or a harvest-stone statue of the number 27. Both share the same aura — colonists within range gain +27 mood — so you pick the look that fits your yard. Unlocked with homestead comforts research; golden costs gold and granite, harvest costs granite and hay.
- **27 statue + grand 27 statue:** gilded dripping-27 sculptures on vanilla-style stone plinths (1×1 and 2×2). Quality-scaled beauty via `FurnitureWithQualityBase`; +27 mood aura to pawns in range (same reach as the monuments).
- **Sharkira the plushie:** a chonky stuffed shark sewn from cloth. Same comforts as Diggo — high beauty (scales with quality), sittable, and cuddling for meditative recreation. Buildable from the start; homestead supplier caravans occasionally carry one.

#### The orchard
- **Plants:** apple tree, cherry tree, and sugar maple - slow-growing sowable trees that regrow after each harvest instead of dying (sowing gated behind primitive homestead research).
- **Items:** apples, cherries (raw fruit that feeds the existing cider, jam, and drying recipes), maple sap, maple syrup (never spoils), flapjacks (simple meal with a joy bonus).
- **Recipes (homestead hearth):** boil maple syrup (8 sap → 2 syrup), bake flapjacks (4 flour + 1 syrup).

#### The apiary
- Beehives now also produce **beeswax** on a slow second cycle, alongside honey.
- **Beeswax candle:** a refuelable, chemfuel-free light source built from and fueled by beeswax (homestead brewing research).

#### Around the farmhouse
- **Preserves shelf:** 2×1 display storage (3 stacks per cell, +8 beauty) fixed-filtered to preserved goods - jam, pickles, cheese, honey, syrup, jerky, dried goods, cured meats, sugar, hardtack (homestead storage research).
- **Nesting box:** a straw-lined animal bed for small animals (body size ≤ 0.6, comfort 0.7).
- **Harvest maypole:** a +12 beauty gathering spot - colonists hold parties and celebrations around it (homestead comforts research).

#### Winter pantry (food preservation)
- **Buildings:** curing rack, hayloft (bulk farm storage), ingredient barrel (meat, milk, eggs).
- **Items:** rock salt, fruit leather, dried mushrooms, salted meat, smoked fish, salted fish, pemmican (via drying rack, no research).
- **Recipes:** fruit leather, dried mushrooms, pemmican, rock salt from chunks, salt-cure meat, smoke fish.
- **Odyssey:** salted fish and smoked fish recipes when the Odyssey DLC is active.

#### From the field (farm-to-table)
- **Buildings:** grain mill, butter churn, pickling crock, homestead hearth (wood-fired oven).
- **Items:** flour, butter, pickled vegetables, hardtack, bread, trail stew, hearty stew.
- **Recipes:** mill flour, churn butter, pickle vegetables, bake bread/hardtack, cook trail stew and hearty stew.

#### Growing settlement (research & progression)
- **Research:** primitive homestead, homestead food preservation, farmstead crafting, homestead storage, advanced homestead, homestead brewing, homestead comforts.
- **Buildings:** root cellar (2×2 food storage, 6 stacks), large storage crate (2×2, 6 stacks), jam cauldron (wood-fired), wood-burning generator (300W, burns wood).
- **Items:** jam (180-day shelf life).

#### Crops & beekeeping
- **Crops:** barley, pumpkin, herb bush and sugar beet as growable plants, with raw barley, raw pumpkin, dried herbs and sugar beet harvest items.
- **Items:** sugar (milled from sugar beets), honey, porridge.
- **Buildings:** beehive (slowly produces honey).
- **Recipes:** cook porridge, mill sugar.

#### Brewing & dairy
- **Drinks:** cider, mead and herbal tea brewed at the new brewing bench (cider and mead are social alcohol, tea is a soothing hot drink).
- **Items:** cream, cheese.
- **Buildings:** brewing bench, cheese press.
- **Recipes:** skim cream, press cheese, brew cider/mead/herbal tea.

#### Furniture, floors & recreation
- **Buildings:** log bench, rocking chair, quilted double bed, oil lamp (refuelable light), wood stove (refuelable heater).
- **Diggo the plushie:** a small chonky hippo-dog plushie sewn from cloth, celebrating a dognamedKats reaching 1k followers. High beauty for its size (scales with quality), sittable for a bit of comfort, and colonists can cuddle it for a little meditative recreation. Buildable from the start and occasionally carried by the homestead supplier caravan.
- **Floors:** wooden deck, straw matting, packed gravel.
- **Joy:** checkers table and washer toss barrel recreation buildings.

#### Apparel
- Straw hat, work apron, overalls, wool poncho.

#### Scenario & flavor
- **Scenario:** "Homesteaders" start — three settlers with farm animals, seeds and tools, but no advanced tech.
- **Backstories:** farmhand, homestead cook and beekeeper backstories (RimWorld 1.5+).
- **Trading:** homestead supplier caravan carrying preserved foods, dairy, drinks and farm goods, added to outlander factions.

#### Art
- Hand-painted textures for all new content: 4 plants, 38 item sprites, 31 buildings (with directional variants for the curing rack, homestead hearth, hayloft, brewing bench, log bench, rocking chair and quilted bed), 4 apparel icons and 3 seamless terrain tiles.
- Regenerated the drying rack (with directional variants), hayloft (with directional variants), preserves shelf, jerky, salted meat and smoked meat sprites in the newer painterly style; docs page images refreshed to match.
- Regenerated the compact battery, battery bank, advanced battery, ultratech battery and portable generator sprites in the newer painterly style; docs page images refreshed to match.

### Changed
- **Workshop preview makeover** — cinematic painted `About/Preview.png` in the Strata style (farmstead + root-cellar cutaway; Grow • Preserve • Power), replacing the old sprite-collage banner.
- Favorites expanded from 1 to **5** per pawn (legacy single favorite migrates and fills remaining slots).
- **Docs site redo** — Homesteader overview and item catalog rebuilt with a dedicated orchard-dusk layout (`docs/homesteader.css`): full-bleed hearth hero, lean feature sections, catalog for the full item list. Shared hub `style.css` left alone for other mods. Site `docs/img` assets for the Homesteader page refreshed from current Homesteader/Wellspring textures (south-facing buildings where available).
- **Kats Effect Super Chat** is a flat **27 silver** (was 27–81). Pay in full or the colony gets nothing taken — unpaid manifests hostile **Kats** (SCP-27272727) at the map edge on an assault lord. Prefers Wolfein race/xenotype when that mod is loaded; otherwise any humanlike pawn (villager/colonist fallback) with orange hair named Kats.
- Replaced empty `Languages/English/.gitkeep` scaffolding with real Keyed files.
- Organized Homesteader sources: C# merged into `PassiveCooling.cs`, `WashEffects.cs`, and `FavoriteFood.cs`; expansion XML renamed into domain files (livestock/soil/textiles/pantry/yard-and-pantry); hediffs/thoughts consolidated; composted soil lives under homestead terrain.
- Passive coolers (root cellar / icehouse / springhouse) now apply the **coolest** overlapping ceiling to a cell instead of an arbitrary cooler’s temp.
- Docs: full item catalog moved to its own page (`docs/homesteader-catalog.html`).
- **Merged Wellspring into Homesteader.** Wells, rain barrels, cisterns, solar stills, water towers, irrigated soil/planters, boiled water, mud bricks, and clean bandages now ship with Homesteader. Research (wellcraft / irrigation / waterworks) lives on the Homesteader tab. Hand-dug and deep wells are on the homestead cooking workgiver. `Wellspring_*` defNames are preserved for save continuity — disable any old standalone Wellspring mod.
- Renamed **shark plushie** to **Sharkira the plushie** (in-game label).
- **Diggo the plushie** — updated hippo-dog sprite art; build cost lowered to **20 cloth** (same as Sharkira).
- Regenerated orchard and beeswax sprites (maple sap, maple syrup, raw apples, raw cherries, beeswax, beeswax candle) to match the painterly Homesteader art style with proper transparent backgrounds.
- Regenerated flapjacks icon to match painterly homestead meal style (maple syrup stack with butter).
- Regenerated salted meat, sugar, and sugar beet icons after batch alpha-clean damaged their white salt/crystal surfaces.
- Regenerated smokehouse (all four facings) and storage barrel building sprites in painterly homestead style (stone foundation, wood walls, brick chimney).
- Batch alpha-cleaned all Homesteader PNGs (buildings, items, apparel, plants) to strip baked white/gray backgrounds, interior voids, and edge halos. Seamless terrain tiles left untouched; flour, cream, porridge, rock salt, salted meat, sugar and ultratech battery used conservative cleanup to preserve intentional white subjects.
- Regenerated flour icon after alpha-clean damaged the white powder surface.

## [1.0.0] — Initial release

### Added
- Storage crate, storage barrel, pallet.
- Drying rack with jerky and dried produce.
- Smokehouse with smoked meat.
- Compact battery, battery bank, advanced battery, ultratech battery, portable generator.
