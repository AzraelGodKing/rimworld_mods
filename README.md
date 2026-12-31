# RimWorld Mods

A collection of RimWorld mods by AzraelGodKing.

Each mod folder has a `mod.json` for the public mod website. It records the name, version, description, preview, and download links. It is not part of the Workshop zip.

## Mods

### Homesteader

Everything a growing homestead needs: tribal survival, farm-to-table crafting, wells and irrigation, storage, food preservation, and off-grid power. Supports RimWorld 1.6 / 1.7. C# assembly for root cellar cooling and favorite foods (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)).

| Category | Content |
|---|---|
| **Tribal survival** | Curing rack (rock salt, salted meat), drying rack (+ fruit leather, dried mushrooms, pemmican without research), smokehouse, hayloft, ingredient barrel |
| **Farm-to-table** | Grain mill, butter churn (+ buttermilk), pickling crock, homestead hearth (bread, pantry meals, pumpkin pie, biscuits, stews, flapjacks) |
| **Water & irrigation** | Upgrade ladder: rain barrel trickle → cistern (stores + fills) → water tower (24 stacks); hand-dug well → deep well (20 jugs); solar still yields boiled water; irrigated soil & planter; optional [Dubs Bad Hygiene](https://steamcommunity.com/sharedfiles/filedetails/?id=836308268) plumbing bridge |
| **Favorites** | Every humanlike rolls a favorite from Homesteader + vanilla foods (+mood when eaten) |
| **Orchard & apiary** | Apple, cherry, and sugar maple trees (regrow after harvest); maple sap → syrup → flapjacks; beehives produce honey + beeswax; beeswax candle |
| **Storage** | Storage crate, storage barrel, pallet, hayloft, ingredient barrel, root cellar (passive cool ≤5°C), large storage crate, preserves shelf |
| **Food preservation** | Jerky, dried produce, fruit leather, salted/smoked meat, pickled vegetables, jam |
| **Around the farmhouse** | Nesting box (small-animal bed), harvest maypole (gathering spot), beeswax candle |
| **Research** | Homestead tree + wellcraft → irrigation / waterworks |
| **Power** | Compact battery (1×1), battery bank (2×2), advanced battery (1×2), ultratech battery (2×2), portable generator (chemfuel), wood-burning generator (wood) |

Odyssey DLC: salted fish and smoked fish recipes load automatically.

Source lives in `Homesteader/Source`. The compiled `Homesteader.dll` is produced by the **Build mod DLLs** GitHub Action and included in the [release download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Homesteader.zip) (Assemblies are gitignored).

### Strata (experimental)

Dig down and build a true multistory base — one home, many floors. RimWorld 1.6 / 1.7. C# mod (requires the [Harmony](https://github.com/pardeike/HarmonyRimWorld) mod). Not Multiplayer compatible.

Build an **excavated stairwell** and a new underground level opens beneath your base: a solid stratum of mineable rock under a thick roof, ready to be carved into bedrooms, workshops, and freezers. Build another stairwell down there and keep going deeper.

What makes it different from older multi-level mods is the **fluidity engine**: instead of treating each floor as an island, Strata relays colonists between levels on their own —

| Relay | Behavior |
|---|---|
| **Work** | Idle colonists notice mining/plant designations, blueprints, hauling, and bills on other levels and commute down (or up) the stairs to do the work |
| **Food** | Hungry pawns go find a meal on another level instead of starving next to a staircase |
| **Rest** | Sleepy pawns walk home to their own bed — or to any level with a free bed to claim |
| **Haul** | Items with no storage on their level get carried through the stairwell to a level whose stockpiles accept them |

And a touch of real physics: **heat rises, cold falls**. Stairwells exchange temperature between the rooms at their top and bottom — a warm level below convects heat upward quickly, while a warmer level above only bleeds down slowly. Put your freezer downstairs and your generators' heat will drift up, not in.

**Events know which way is up.** Underground levels are sealed rock, so the sky can't touch them — solar flares, eclipses, toxic fallout, weather, and drop-pod raids are all suppressed down there. But hiding doesn't end a fight: **raiders with nobody left to shoot at will find your stairwells and pursue** your colonists down (or up) — a **sealed** stairwell stops them cold. What else can reach you is what lives in the dark: infestations become the signature threat of the deep, alongside **cave-ins**, **gas pockets**, the occasional lucky **deep vein** of ore, and rare **burrowing raiders** who tunnel up through the stone — because nowhere is *completely* safe. On the surface, a wandering **prospector** may tip you off to a rich seam, and **ground tremors** remind you the rock below is never quite still.

**The deeper you dig, the stranger it gets.** Levels sit on a geothermal gradient — deeper is warmer — and deeper levels crawl with more bugs and hide richer ore. **Seal a stairwell** to wall a gas pocket or an infestation onto one level. Prefer a tidier shaft? Research the powered **elevator**: compact 1×1 vertical transport that needs power to descend, but always lets colonists ride back up if the power fails, so no one is ever stranded below. Empty levels quietly throttle their background simulation so a tall base doesn't tank your framerate.

To move goods between levels, just put a stockpile near the stairs on each floor — your colonists haul up and down through the stairwell on their own.

**Power runs up and down the shafts too.** An **elevator** automatically ties the two levels' power grids together, and a researched **shaft power conduit** does the same beside any stairwell — so your surface generators can light the deep (and a level's spare power can flow back up). It shares surplus to whichever level runs short, up to a cap; keep a battery on each level for it to pool across.

**Burners breathe.** Wood-fired and chemfuel generators, **campfires, torches, and open fires** all give off combustion fumes that pool in enclosed rooms as a visible **black smog** that thickens the longer they burn. Run one in a sealed room — or anywhere underground — and colonists start choking (a worsening *smoke inhalation* hediff that's fatal if ignored). The fix is airflow: an open roof or a door to the outdoors vents it for free on the surface; a powered **exhaust fan** or **duct run** clears a room underground; and **smoke rises through open stairwells and elevators** — fumes in the landing room convect upward to the level above (sealing the shaft stops it). Build an **updraft filter** in the stairwell room for a powered chimney boost. Solar, wind, geothermal, and batteries burn nothing, so they stay clean — the safe way to power a deep base. Toggle **"show smoke levels"** in the bottom-right play settings to read the exact smoke percentage under your cursor.

Design: each level is a real map linked by stairwell pairs (built on the vanilla 1.6 pocket-map/portal system), and the AI patches move the *pawn* to the level where it's needed rather than building fragile cross-map jobs — vanilla AI takes over the moment they arrive, so every failure mode degrades safely.

Source lives in `Strata/Source`. The compiled `Strata.dll` is produced by the **Build mod DLLs** GitHub Action and included in the [release download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Strata.zip) (Assemblies are gitignored; also available under Actions → workflow_dispatch).

### Stormproof

Defend your grid from everything the Rim throws at it. RimWorld 1.6 / 1.7. C# mod (requires the [Harmony](https://github.com/pardeike/HarmonyRimWorld) mod).

| Building | What it does |
|---|---|
| **Solar shield** | Idles at 100W; during a solar flare drains 2,500W continuously to keep all electronics running. If the grid runs dry mid-flare, everything goes dark until it ends. |
| **Storm spire** | Attracts lightning within a wide radius. Grounded: safe fire protection. Grid-connected: each strike stores up to 1,500 Wd, with a 5% chance of a "Zzzt!" surge (eliminated by perfect grounding research). |
| **Storm capacitor bank** | Lightning-only battery: only spire-caught strikes charge it, it never self-discharges, and "Zzzt!" surges can't touch it. Discharges up to 2,000W to cover grid deficits. |
| **Surge protector** | Absorbs one "Zzzt!" short circuit, then recharges for a day. |
| **Weather forecaster** | Shows how long the current weather will hold, announces incoming thunderstorms, and warns an hour before the weather breaks. |
| **Static discharge pylon** | Runs on bottled lightning from capacitor banks: stuns and burns hostiles in a small radius, 50 Wd per shock. |
| **Fallout scrubber** | Strips toxic buildup from pawns and animals sheltering in its enclosed room. |
| **Storm caller** | Summons a rainy thunderstorm on demand — lightning for your spires, rain for your wildfires. Five-day recharge. |
| **EMP dampener** | Colony buildings in range are immune to EMP stuns. |
| **Load shedder** | Automatic breaker: sheds a low-priority sub-grid when supply batteries drop below an adjustable cutoff, reconnects when they recover. |
| **Grid monitor console** | Live production/consumption/storage readout with time-to-empty estimates; warns at 25% battery, alarms at 10%. |
| **Armored conduit** | Fireproof, high-durability power conduit. |
| **Storm vane** | Decorative copper weather vane. Pure class. |
| **Atmospheric barrier** | Suppresses outdoor toxins and ash map-wide while powered. |
| **Climate stabilizer** | Cancels map-wide heat-wave / cold-snap / polar / heat-dome temperature swings while powered. |
| **Sky restorer** | Restores usable daylight map-wide during eclipse, ash, and volcanic winter. |
| **Fire suppressor** | Automatically extinguishes fires within a wide radius. |
| **Drought condenser** | Cancels drought plant-growth penalties map-wide while powered. |

Events: **Ion storm** (batteries bleed, EMP bursts, extra Zzzt), **Heat dome**, **Polar front**, **Toxic surge**, and **Dry lightning**. Hazard hardening research unlocks the last four. The weather **almanac** (on the forecaster) logs this map's storms by season.

Research: Stormproof → Storm protection → Flare shielding → Atmospheric control → Perfect grounding → Hazard hardening.

Source lives in `Stormproof/Source`. The compiled `Stormproof.dll` is produced by the **Build mod DLLs** GitHub Action and included in the [release download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Stormproof.zip) (Assemblies are gitignored).

### Nemesis

A named hostile becomes a personal antagonist — taunts, false leads, sabotage, and targeted assaults that flee when losing. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)). Foundation by **Dredd (Misakabob)**.

- Site: [azraelsmods.com/rimworld/nemesis](https://azraelsmods.com/rimworld/nemesis)
- [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3773562126) · [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Nemesis.zip)

### Deep Colony

Perk trees, trauma & therapy, apprenticeship, generational inheritance, and living faction reputation. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)).

- Site: [azraelsmods.com/rimworld/deep-colony](https://azraelsmods.com/rimworld/deep-colony)
- [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3773568314) · [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/DeepColony.zip)

### Date Night

Adds Date and Lovin timetable slots. Date is a walk / table hangout; Lovin still uses a shared double. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)).

- Site: [azraelsmods.com/rimworld/date-night](https://azraelsmods.com/rimworld/date-night)
- [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/DateNight.zip)

### Niceties

Small colony comforts: well-kept apparel, throne-room altars, wear any gendered cut, hide cryptosleep from the colonist bar, melee hunting, shared bedrooms, and leave a way out while building. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)). Soft / Default / Hard presets; each toggle is independent.

- Site: [azraelsmods.com/rimworld/niceties](https://azraelsmods.com/rimworld/niceties)
- [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Niceties.zip)

### NanoHive Reforged

A wall-mounted nanite port that repairs your buildings, items and colonists' gear in range while it has power. Per-hive buttons, a capped repair budget, idle power and soft Multiplayer support. RimWorld 1.6 / 1.7 (no Harmony needed). A faithful-plus rebuild of Nanohive2.

- Site: [azraelsmods.com/rimworld/nanohive-reforged](https://azraelsmods.com/rimworld/nanohive-reforged)
- [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/NanoHiveReforged.zip)

### Wave Survival Reforged

A combat run: random events are off, raids arrive on a timer and grow each wave, and supply pods land at your trade beacon every day. A rebuild of Wave Survival [Game Mode] by Justin C. RimWorld 1.6 / 1.7 (no Harmony needed).

- Site: [azraelsmods.com/rimworld/wave-survival-reforged](https://azraelsmods.com/rimworld/wave-survival-reforged)
- [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3821001515) · [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/WaveSurvivalReforged.zip)

### Living World

Off-map faction life: other settlements drift, flip ownership, feud, and make news — without a second storyteller dumping threat. Personal antagonists stay in Nemesis; player goodwill stays in Deep Colony. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)).

- Site: [azraelsmods.com/rimworld/living-world](https://azraelsmods.com/rimworld/living-world)
- [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/LivingWorld.zip)

### Azrael

Series showcase: The Deep Homestead scenario and Hub health in Mod Options. Canonical Azrael storyteller still ships with Homesteader. RimWorld 1.6 / 1.7 (requires [Harmony](https://github.com/pardeike/HarmonyRimWorld)).

- Site: [azraelsmods.com/rimworld/azrael](https://azraelsmods.com/rimworld/azrael)
- [Download zip](https://github.com/AzraelGodKing/rimworld_mods/releases/latest/download/Azrael.zip)

## Installation

A raw git clone has **no** compiled DLLs (they are gitignored). Prefer a packaged zip:

1. Download a mod zip from the [latest GitHub Release](https://github.com/AzraelGodKing/rimworld_mods/releases/latest) or [azraelsmods.com](https://azraelsmods.com/rimworld). To roll back, pick an older tag on the [Releases](https://github.com/AzraelGodKing/rimworld_mods/releases) page (`downloads-…` snapshots, or `{Mod}-v{version}` shipped builds).
2. Extract the mod folder into your RimWorld `Mods` directory:
   - Windows: `C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods`
   - Linux: `~/.steam/steam/steamapps/common/RimWorld/Mods`
   - macOS: `~/Library/Application Support/Steam/steamapps/common/RimWorld/Mods`
3. Enable the mod(s) in the in-game mod list.
4. **Homesteader**, **Stormproof**, **Strata**, **Nemesis**, **Deep Colony**, **Date Night**, **Niceties**, **Living World**, and **Azrael** require the **Harmony** mod. **NanoHive Reforged** and **Wave Survival Reforged** do not. All eleven are packed on the rolling [`latest`](https://github.com/AzraelGodKing/rimworld_mods/releases/latest) GitHub Release.

Developers: `dotnet build <Mod>/Source/<Mod>.csproj -c Release` writes `1.6/Assemblies/`; the sibling `<Mod>.1.7.csproj` writes `1.7/Assemblies/`. After the eleven builds, `dotnet test Tests/ModChecks/ModChecks.csproj -c Release` checks Harmony string targets, DefOf/defName literals, Scribe parity, Series hub roster, Keyed literals, and def XML fields against the Krafs ref pack (no RimWorld install).

Safe to add to an existing save. Before removing a mod from a save, deconstruct its buildings and consume/sell its items first (resolve an active Nemesis hunt before removing Nemesis).

## Changelogs

Each mod's `About/changelog.txt` is **latest Steam notes only**. Full history per mod is in [`docs/changelogs/`](docs/changelogs/).

Steam paste: [Homesteader](Homesteader/About/changelog.txt), [Stormproof](Stormproof/About/changelog.txt), [Strata](Strata/About/changelog.txt), [Nemesis](Nemesis/About/changelog.txt), [Deep Colony](Deep%20Colony/About/changelog.txt), [Date Night](DateNight/About/changelog.txt), [Azrael](Azrael/About/changelog.txt), [Living World](LivingWorld/About/changelog.txt), [Niceties](Niceties/About/changelog.txt), [NanoHive Reforged](NanoHiveReforged/About/changelog.txt), [Wave Survival Reforged](WaveSurvivalReforged/About/changelog.txt).

## Website

The mod pages and direct downloads live on [azraelsmods.com](https://azraelsmods.com/rimworld), which is built from its own repository. Each mod's Release & Publish run uploads the zip and asks that site to rebuild.

- **Direct downloads:** the rolling [`latest`](https://github.com/AzraelGodKing/rimworld_mods/releases/latest) GitHub Release is rebuilt on each relevant push to `main`, and each of those builds keeps an immutable snapshot (`downloads-YYYY-MM-DD-<sha7>`). Versioned GitHub Releases (`Homesteader-v1.0.2`, …) and optional Nexus uploads are the **Release & Publish** workflow — see [docs/RELEASE.md](docs/RELEASE.md) and [docs/VERSIONING.md](docs/VERSIONING.md).
- **Steam + Nexus stats:** Steam and Nexus APIs block browser CORS, so the numbers come from [`stats/live.json`](https://raw.githubusercontent.com/AzraelGodKing/rimworld_mods/stats/live.json), refreshed every 15 minutes by [`.github/workflows/live-stats.yml`](.github/workflows/live-stats.yml) with a force-push to the `stats` branch only (never commits on `main`). [`docs/data/stats-cache.json`](docs/data/stats-cache.json) is the offline fallback (`node scripts/fetch-workshop-stats.js --force`).
- **Admin stats:** unlisted [`docs/admin-stats.html`](docs/admin-stats.html) (`noindex`) is a thin reader of the same `stats/live.json`. Passphrase hash lives in [`docs/data/admin-gate.json`](docs/data/admin-gate.json) — rotate by replacing `passphraseSha256`.

## License

Everything in this repository is released under the [MIT License](LICENSE).
