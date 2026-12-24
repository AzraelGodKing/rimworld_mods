# Changelog

Detailed notes for Deep Colony only.

## [Unreleased]

- **Cleanup** — the mood-memory helper copied into four family utilities (estate, family beats, family life, family echo) is one `FamilyThoughts.Gain`. The faction lookup copied into the envoy, Living World and player-command code is one `FactionEnvoyUtility.FindFaction`. The 13 null-collection guards repeated in `ExposeData` and `FinalizeInit` are one `EnsureCollections`. Unused Harmony parameters dropped from seven patches (Harmony binds by name, so the patches are unchanged). The update letter's "full notes" link points at `docs/changelogs/deep-colony.md`. No gameplay or save change.
- **Cleanup** — Living World goodwill consumer registers through `LivingWorldCompatApi.Register` instead of `LivingWorldSignals.Register`. Event fields are still the frozen `WorldEvent` names. No gameplay or save change.

## [2.0.2]

Player-facing version **2.0.2** (`About.xml` `modVersion`). Stamp `deepcolony2-cleanup`. Adds one save value per colonist (`graduationCheckTick`); older saves load fine.

- **RimWorld 1.7 reference** — the 1.7 DLL builds against the stable 1.7.5028 game reference instead of the 1.7.4998 unstable one. Every patch target still resolves.
- **Performance: mentoring** — XP arrives every tick a colonist works, and each gain re-checked whether a mentored apprentice should graduate. Graduation turns on the apprentice's level, so it is now checked when the level changes, plus once an in-game hour for pairs whose lead changed another way. The hour stamp is saved (`graduationCheckTick`) so Multiplayer clients check on the same tick. The skill-lead lookup in that check only runs when no skill is focused.
- **Performance: untreated trauma alert** — checks the colonist's untreated-since timestamp before looking through their trauma.
- **Cleanup** — removed six unused interval constants, the unused `TouchAverseUtility.TraitDefName`, four unused private-method parameters, a dead assignment in the family-tree dev tool, and unused `using` lines.
- **Cleanup (comments)** — ticket-ID prefixes (C12, C18, D01–D24, AZR-65/70/71/73/97/157/622, and the rest) stripped from `Deep Colony/Source` comments. Deleted narrating comments on mentoring (`WorkGiver_BeginMentoring`, `MentorshipUtility`) and the `ModPack` class summary that restated the type name. No gameplay change.

## [2.0.1]

Player-facing version **2.0.1**. Stamp `deepcolony2-net10-tabfix`.

### Fixed
- **Deep Colony tab** — the 2.0.0 Workshop upload had the new Defs but the 1.10.0 DLLs (dated 2026-10-18, the same file in `1.6` and `1.7`). `DC_Hub` names `DeepColony.MainTabWindow_DeepColony`, which those DLLs do not contain, so the button could not open its window and none of the 2.0.0 code ran. 2.0.1 changes no gameplay code (only the build stamp); it exists so the Workshop gets freshly built 1.6 and 1.7 DLLs.

### Added (repo)
- `scripts/check_built_mod.py <mod folder>` fails when a `MainButtonDef` names a `tabWindowClass` that a shipped DLL does not contain, and warns when the 1.6 and 1.7 DLLs are identical. `pack_mod.sh` runs it before packing. Run it on the folder you upload to the Workshop.

## [2.0.0]

Player-facing version **2.0.0** (`About.xml` `modVersion`). Stamp `deepcolony2-net10`. Ships for RimWorld **1.6** and **1.7** from the same source; 1.6 is not frozen. The Linear tickets call this release "Deep Colony 3 / 3.0.0"; it ships as 2.0.0, the next major after 1.10.0.

AZR-616 AZR-617 AZR-618 AZR-619 AZR-620 AZR-621 AZR-622 AZR-623 AZR-624 AZR-625 AZR-626 AZR-627 AZR-628 AZR-629 AZR-630 AZR-631 AZR-663 AZR-664 AZR-665 AZR-666 AZR-708 AZR-709 AZR-710 AZR-711 AZR-712

### Added
- **One Deep Colony tab** (AZR-622) — the Perks, Legacy, Reputation and Body & Codex main buttons are now one `DC_Hub` button (`MainTabWindow_DeepColony`) with sub-tabs. Perks hides while perks are off, Reputation while reputation is off, Body & Codex while both are off. The old windows are `HubPanel_*` pages; their rows rebuild at most twice a second (AZR-619).
- **Inspect lines** — muscle memory (skills below their recorded peak, which learn at double speed; AZR-710), the top three counselors by sessions (AZR-711), and the skill a rivalry formed over (`lastRivalSkill` / `lastRivalId` on the comp; AZR-666).
- **Past mentors in the family tree** (AZR-712) — the comp saves `pastMentorIds` (newest last, max 8) next to `teacherLineage`. The teaching row shows them after the current mentor (two in pedigree style) with a blue-grey node and a "Past mentor" label when they are not kin. Mentors recorded before 2.0.0 are names only and stay in the inspect chain.
- **NPC perks setting** (AZR-621) — `npcPerks` (default on, so nothing changes unless you turn it off). Off: visitors, traders and raiders skip perk sync and perk hediffs, which is most of the cost when a big raid or caravan spawns; a pawn who joins the colony gets their perks then (`SetFaction` postfix).
- **Soft Multiplayer** (AZR-629) — every player action (perk switch/forget/relearn, heir, divorce, envoy, mentor, retrain, tribute, Codex notebook) goes through `DeepColonyPlayerCommand.Submit(byte, int, int, string, string)`, registered with `Multiplayer.API.MP.RegisterSyncMethod` by reflection (no DLL). Counselling is a vanilla job, which Multiplayer already syncs. Mod settings are not synced: every player needs the host's settings. The "MP-safer" queue of 1.8.1/1.9.0 was client-local and did not sync. Two-client test still to do.
- **Nemesis grudge** (AZR-630) — with Nemesis loaded, when the nemesis kills a colonist, colonists on that map who liked the victim (opinion 20+) or are related gain the new "hunted" trauma (`DC_Trauma_Hunted`, `MayRequire` Nemesis), whose thought names the nemesis, plus a grudge against its faction. Uses `Nemesis.NemesisCompatApi.IsNemesisPawn`, bound once to a delegate (fail-open).
- **`DeepColonyApi`** (AZR-630) — public read-only signals for the Azrael storyteller and other sister mods: `ColonyTraumaLoad()`, `IsColonyMourning` (5 days after a colonist death), `DaysSinceLastColonistDeath()`. ApiVersion 1. Nothing reads it yet.
- **Deep Roots in Chinese and Russian** (AZR-628) — the scenario's label, description, summary and opening text have ZH and RU DefInjected files.
- **Compatibility matrix** (AZR-625) — `Deep Colony/COMPATIBILITY.md` lists every mod and DLC bridge with its 1.6 and 1.7 status (all untested in game).
- **Save upgrade** (AZR-624) — `GameComp_DeepColony` saves `dcSchema` (2). A save without it (1.10.x and older) is upgraded once on load: every Deep Colony comp, world pawns included, drops comfort/reconcile/counsel entries for pawns that no longer exist, and the funeral set drops gone pawns; the counts go to the log. One-way: the pruned entries are not restored if the save goes back to 1.10.x. Class names, namespaces and scribe labels are unchanged.

### Fixed
- **Default preset** (AZR-622) — Default no longer resets the display and compat switches (pedigree tree, perk hediffs, visitor announcements, NPC perks, diplomacy compat); it now behaves like Soft and Hard. No preset touches the birth safety net. "Reset to defaults" still resets everything. Before the mod is constructed, `DeepColonySettings.Get` returns one shared defaults instance instead of a new object per call.
- **Odyssey crash trauma** (AZR-626) — patch `IncidentWorker.TryExecute`; allowlist Odyssey gravship-crash incidents (no bare `"Crash"` substring).
- **Touch comfort save growth** (AZR-618) — seed only colonists/prisoners/guests; daily prune of stale pawn IDs; skip empty ID-keyed collections on save.
- **Chronicle export on 1.7** (AZR-620) — the clipboard write is wrapped; if it fails the text file is still written, and if both fail a message says so (`DC_ChronicleFailed`).
- **Birth safety net setting** (AZR-620) — turning `enableBirthSafetyNet` off now also turns off the failed-birth finalizers (labor teardown, `GeneratePawn` for newborns, `ApplyBirthOutcome`); before, only the newborn pawnkind clone obeyed it. `WorldPawns.RemovePreservedPawnHediff` also swallows `NullReferenceException`, which CoreCLR can throw where Mono threw `KeyNotFoundException`.
- **Stale player commands after a load** (AZR-708) — the static command queue is cleared in the `GameComp_DeepColony` constructor (new game and load), so a perk, heir, divorce, envoy, mentor or tribute click queued just before loading can't hit the next save's pawns that reuse the same id numbers. `Drain` swaps two buffers instead of copying the list.
- **Tribute with no map** (AZR-664) — silver tribute takes the silver from the first player home map that holds 200, instead of `Find.CurrentMap ?? Find.Maps[0]`, which threw with every map gone and depended on the viewed map.
- **Wary trader block rate** (AZR-709) — `ShouldBlockTraderCaravan` uses `Rand.ChanceSeeded(0.35, HashCombineInt(faction.loadID, DaysPassed))`, so a wary faction blocks caravans on about 35% of days however often the storyteller re-checks.
- **Ideology funeral** (AZR-623) — the funeral check reads `LordJob_Ritual.Ritual.def` (a field; the old `GetProperty("def")` never matched) and the corpse from the grave or casket in `selectedTarget`. The ritual has its own processed key, so burying the body first no longer uses up the funeral's ease.
- **Strata firestorm and gas trauma** (AZR-625) — the firestorm check looked for a `Strata_Firestorm` game condition that Strata never had, and deep gas poisons through a hediff with no damage, so neither ever fired. A pawn burned while carrying `Strata_GasInhalation` now gets fire trauma (gas firestorm), and a pawn downed by deep gas poisoning gets toxic trauma.
- **Birth safety net clone** (AZR-623) — the newborn `PawnKindDef` copy uses `object.MemberwiseClone`, which copies base-class private fields too. Force-detaching stuck labor calls `hediffSet.DirtyCache()`.

### Changed
- **Settings grouped by system** (AZR-622) — Perks, Trauma and therapy, Mentoring, Family, Faction reputation, Body and Codex, Safety, Display. The "Power systems", "Later systems", "Tuning", "Family join" and "Touch traits" headings are gone (keys removed in EN/ZH/RU). Settings stay global `ModSettings`; moving gameplay toggles into a per-save component was not done (Multiplayer needs the host's settings instead).
- **Performance** (AZR-619, AZR-621, AZR-663, AZR-665) — `SkillRecord.Learn` looks the comp up once (passed Prefix → Postfix in `__state`) and the blackboard/classroom multiplier is cached per apprentice for 250 ticks, with the `Blackboard` def looked up once. Perk sync uses a startup `PerkIndex` (reverse exclusivity map, grant order) instead of rescanning every perk per perk. The rivalry sweep runs in ten slices every 250 ticks instead of one O(n²) pass an hour. One `PawnIdIndex` (built once per tick on demand) replaces six pawn-id scanners. The colonist inspect string is cached for 120 ticks or 2 s real time; the perk tree layout until the capstone/branching settings change; the family tree per pawn for 1 s. The hourly stuck-labor sweep covers only map and travelling pawns with a labor hediff (the full world sweep still runs on load). The perk gizmo icon loads once at startup.
- **Multiplayer-safe state** (AZR-629) — the founder surname comes from player home maps in `Find.Maps` order and the envoy trade bonus from the negotiator's map, not `Find.CurrentMap` (per-client view). A child's pending "left home" beat and the failed-birth recovery letter set are saved (`pendingLeaves`, `birthRecoveryLettered`) instead of being lost on save. The daily prune builds one id set instead of scanning every pawn per key.
- **Direct calls instead of reflection** (AZR-623) — `RecruitUtility.Recruit` and `ResearchManager.AddProgress` are public in both 1.6 and 1.7 and are called directly. Debug actions use internal accessors instead of reflecting into Deep Colony's own fields. `[ThreadStatic]` dropped from two main-thread counters. The tracker `pawn` fields stay on `AccessTools.FieldRefAccess` (a compiled accessor that also works on net472).
- **RimWorld 1.7 build** (AZR-617) — `DeepColony.1.7.csproj` targets net10.0 against `Krafs.Rimworld.Ref 1.7.4998-unstable` and Harmony 3.0.0-rc.4. 1.6 keeps its net472 build from the same source. `LoadFolders.xml` loads `/` plus the version folder.
- **1.7 patch targets checked** (AZR-620) — every string-named Harmony target (`CanFireNowSub`, `BirthdayBiological`, `TryExecuteWorker` ×2, `MakeDowned`, `PlantCollected`, `SuccessChance`), the tracker `pawn` fields, `ResearchManager.AddProgress`, `RecruitUtility.Recruit` and `LordJob_Ritual` members exist in both the 1.6.4871 and 1.7.4998 reference assemblies. No transpilers.
- **Stormproof compat API** (AZR-496) — the ion-storm trauma check asks Stormproof's `StormproofCompatApi.IonStormActive` (ion storm or dry lightning front) through the shared `Common/Sibling/StormproofClient.cs` (fail-open) instead of looking conditions up by def name. Needs Stormproof 2.0.0; older Stormproof counts as absent.
- **Bridge allocations** (AZR-625) — the RimPacts and Despicable 2 bridges cache their `ParameterInfo[]` when they bind instead of calling `GetParameters()` per event. The Anomaly entity check matches against a `PawnKindDef` set built once instead of eight substring tests per hit. Living World stays on reflection until its compat API is released.
- **Logic and translation tests** (AZR-628) — `Tests/DeepColony.Tests` (xUnit, run in CI) compiles `Deep Colony/Source/Pure`: touch-comfort tiers and gain (`TouchComfortMath`), unique hourly phase offsets (`TickPhaseOffsets`, which replace the magic numbers at each `TickPhase.Due` call; the prune offset 2689 is now 189, the same phase), attitude thresholds and ledger merging (`FactionRepMath`). It also fails if a Keyed key is missing or stale in ZH/RU, or a labelled def has no ZH/RU label. Not covered: presets (they live on `ModSettings`).
- **Nullable reference types** (AZR-628) — on in `Data/`, `Patches/` and `Pure/`, with no warnings. The raid postfix drops a duplicate map check, and relearning a perk on a comp with no pawn returns early instead of throwing.
- **Store copy** (AZR-631) — About.xml and the site card describe Deep Colony 2: one tab, both game versions, soft Multiplayer, the Nemesis trauma, the one-time save cleanup and `COMPATIBILITY.md`.
- **Separate 1.6 and 1.7 assemblies.** Official 1.6 loads `1.6/Assemblies`. Unstable 1.7 loads `1.7/Assemblies`.
- One Harmony patch class per vanilla method for `Pawn.Kill`, `SpawnSetup`, `MakeDowned`, `Ingested`, `SetFaction`, `AddDirectRelation`, and raid `TryExecuteWorker` (AZR-627). Same utility calls in the same order. Shared one `FieldRef` per tracker. Deleted leftover `Patch_BatchC` / `Patch_BatchD` dump files. Settings heading key is `DC_Settings_LaterSystems`. Odyssey crash hook lives in `Patch_Events` on `TryExecute`.

## [1.10.0]

Player-facing version **1.10.0** (`About.xml` `modVersion`). Stamp `colony-overview-v1`.

### Changed
- **Workshop preview** — new `About/Preview.png` (perk-tree constellation over a hearth). Docs card synced.
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.
- Removed unused save flags, perk-alert bookkeeping, unused helpers, unused NoisyRoom DefOf, and a stale build SHA. No gameplay change; old saves still load.
- Dropped unused `Thought_Trauma.rememberedFactionId` (grudges still use `GrudgeUtility` / `comp.grudgeFactionIds`; old saves ignore the removed scribe field) and unused `Comp_DeepColony.QualifiesFor`. Startup uses `ModVersionLog.Write` (stamp `colony-overview-v1`); the duplicate short version log in the Mod constructor is gone. Trimmed decorative `// ──` banners in Patch_BatchC, Patch_Events, DefOfs, and DebugActions.
- Dropped unused EN/RU/CN keyed leftovers (`DC_MentorSelf`, `DC_FamilyTree_PedigreeToggle`, `DC_InspectTouchAverseNone`, `DC_RomanceBlockedTouchAverse`, `DC_RepEnvoyShort`). Live copies remain (`DC_MentorInvalid`, `DC_FamilyTree_StylePedigree`, `DC_InspectTouchNeedNone`, `DC_RomanceBlockedTouchTier`, `DC_RepEnvoy`). Ticket-ID prefixes stripped from `Comp_DeepColony` field comments and a few utility headers. No gameplay change.
- Removed the leftover perk-points economy (always-zero Points column, Unspent filter, dead Recruits-arrive-pre-perked checkbox, unused point-grant debug). Perks still auto-grant at skill 5/10/15/20. Old saves still load: `availablePerkPoints` and `elderPerkGranted` are swallowed by dummy `Scribe_Values.Look` locals.

## [1.9.1]

Player-facing version **1.9.1** (`About.xml` `modVersion`).

AZR-457

### Changed
- Declared RimWorld **1.7** in `supportedVersions` alongside 1.6 (AZR-457). Existing 1.6 DLL; no gameplay change.

## [1.9.0]

Player-facing version **1.9.0** (`About.xml` `modVersion`). Stamp `colony-overview-v1`.

AZR-391 AZR-392 AZR-393 AZR-394 AZR-395 AZR-396 AZR-397 AZR-398 AZR-399 AZR-400

### Added
- **Body & Codex tab** — one colony-wide view of who is ill, convalescing, or weakened (and whether they are in an infirmary), archives per home map, researchers at risk, and what each notebook holds. Click a name or notebook to jump to it. Hidden while both systems are off.
- **Research at risk alert** — with the Codex on, warns while a skilled researcher (Intellectual 8+) has no archive on their map and a project is in progress, before a death costs the colony progress.
- **Forget a perk** — the perk tree has a Forget button (with confirmation) when respec is on. The perk stays off until you press Relearn; auto-allocation no longer brings it back by itself. Turning respec off lets auto-allocation restore forgotten perks.
- **Epitaphs** — remembered colonists now show their age and how they died (killer, illness, or injury) in the Legacy tab and the chronicle export. Deaths recorded before this update keep just the name.

### Fixed
- **Contagion only spreads real diseases** — roommates now catch flu, plague, and other disease-incident illnesses only. Tumors and wound infections no longer jump to healthy colonists.
- **Pawn death can no longer break on a Codex error** — if the research-loss call fails on a future game build, Deep Colony logs one warning and the death goes through normally.
- **Living World events fail open** — a changed event field type in Living World is ignored with one warning instead of throwing on every event.

### Changed
- **Perk switch and heir choice apply on the next tick** — the perk tree Switch button and the Legacy tab heir menu now go through the same queued command path as the other player actions (multiplayer-safer).
- **Mod description** lists all seven systems, including the optional body and Codex.
- Respec setting tooltip no longer mentions refunded points (perks auto-allocate).

## [1.8.1]

### Added
- CN/RU DefInjected for body hediffs, Codex notebook, counseling Ideology precepts/issue, 12 tier-1 perk hediffs, Horror + Isolation thoughts (AZR-306).
- Reputation tab per-reason ledger totals (AZR-310).
- Chronicle export includes faction reputation summary when enabled (AZR-309).
- Clickable pawn names on Legacy and Reputation tabs (Family Tree jump pattern) (AZR-311).

### Changed
- Player Codex / divorce / envoy / mentor / tribute actions enqueue and apply on the next game tick (MP-safer, no Multiplayer.API) (AZR-307).
- Assembly InformationalVersion aligned to `1.8.1+body-codex-v4` (AZR-308).

### Fixed
- Unspent perk points alert removed — perks auto-allocate; alert must never fire (AZR-305).

## [1.8.0]

### Changed
- **Version baseline** — minor bump to start the next ship cycle above current Steam / Nexus / GitHub releases. No Workshop/Nexus upload in this change.

## [1.7.0]

Player-facing version **1.7.0** (`About.xml` `modVersion`). Stamp `body-codex-v4`.

AZR-203 AZR-204

### Added
- **The body** (`body-codex-v1`, AZR-203) — optional contagion in-room + convalescence hediff. Off by default.
- **Infirmary / lingering weakness** (AZR-203) — medical-bed rooms (or vanilla hospital) slow contagion and ease convalescence; drafting outside can relapse; some recoveries leave a long-tail hediff.
- **Codex** (AZR-204) — optional notebook that records the current research project. Off by default.
- **Codex resume, graduation gift, archive** (AZR-204) — notebook can resume stored research; apprenticeship can drop a notebook; archive shelves keep the current project if a researcher dies (Codex on). CN/RU.

## [1.6.8]

Player-facing version **1.6.8** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.8 asm=… sha=… build labor-restore-v1 | birthSafetyNet=applied setting=on`.

AZR-159

### Fixed
- **Stuck labor restores a healthy pregnancy** (`labor-restore-v1`, AZR-159) — the AZR-158 load sweep force-removed every `Hediff_Pregnant` on colonists and animals. Recovery no longer aborts. Failed or wedged labor is detached without running birth teardown, then a late `Hediff_Pregnant` is put back with the same parents/genes. Healthy pregnancies are left alone. Already-wiped pregnancies from a previous load cannot be reconstructed.

## [1.6.7]

Player-facing version **1.6.7** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.7 asm=… sha=… build labor-wedge-v1 | birthSafetyNet=applied setting=on`.

AZR-158

### Fixed
- **Labor wedge after a failed birth** (`labor-wedge-v1`, AZR-158) — `ApplyBirthOutcome` NRE used to abort `Hediff_LaborPushing.PreRemoved`, so the next tick `WorldPawns.RemovePreservedPawnHediff` KeyNotFoundException-looped forever. Layered recovery: swallow birth / `PreRemoved` / `RemoveHediff` / missing preserved-pawn key; `GeneratePawn` newborn fail-open returns null; force-detach from the hediff list if vanilla remove aborts; load sweep plus immediate + periodic mid-session sweeps with a NeutralEvent letter (once per pawn). Trauma combat-habit sync no longer **adds** hediffs on a downed pawn and fail-opens per colonist. `ApplyBirthOutcome` postfix null-guards `__result`.
- **Birth safety net holds under race mods** — prefix priority is **First** so HAR sees the sanitized kind. If SafePatchAll skips the class, startup reapplies the prefix and logs `birthSafetyNet=MISSING` until it sticks. Startup now prints version, assembly, sha, stamp, prefix, and setting.

## [1.6.6]

Player-facing version **1.6.6**. Startup wrote `[DeepColony] v1.6.6 build birth-safety-v1` in Player.log.

AZR-157

### Fixed
- **Birth safety net** (`birth-safety-v1`, AZR-157) — newborns from pawnkinds that require skills a baby cannot have (AlienRace copies the mother's kind) no longer fail generation with a swallowed NRE and a missing baby. Deep Colony swaps in a cached clone with skill/work-tag gates stripped for Newborn/Baby requests only. Adults still honour the original kind. One Player.log warning per offending def. Settings toggle **Birth safety net** (default on). Soft / Default / Hard leave it on.

## [1.6.5]

Player-facing version **1.6.5** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.5 build empty-nest-floors-v1` in Player.log.

AZR-151

### Fixed
- **Empty nest on stairs** (`empty-nest-floors-v1`, AZR-151) — DeSpawn from the surface no longer fires Empty Nest during a Strata stair/elevator hop. The thought waits a tick and cancels if the adult child lands on a player-home map or a pocket under one. Real leaves (caravan / world) still fire. Living on another floor no longer stamps homecoming "time away."

## [1.6.4]

Player-facing version **1.6.4** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.4 build update-news-v1` in Player.log.

### Added
- **Update letter** (`update-news-v1`) — loading a colony sends a PositiveEvent letter with the current `About/changelog.txt` block and a Full notes link. Replaces the frozen 1.6.1 one-shot.

## [1.6.3]

Player-facing version **1.6.3** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.3 build perk-load-v1` in Player.log.

AZR-107

### Fixed
- **Perk hediffs on save load** (`perk-load-v1`, AZR-107) — `PostLoadInit` no longer runs `SyncPerksToSkillLevels`. That path re-granted perk hediffs already in the save (duplicate load IDs / `Cannot register Hediff_Perk`) and revoked others when skill checks failed mid-load. Existing hediffs are adopted; missing ones are reapplied after spawn. New colonists still auto-grant from skill levels. Soft / Default / Hard do not change this.

## [1.6.2]

Player-facing version **1.6.2** (`About.xml` `modVersion`). Startup writes `[DeepColony] v1.6.2 build identity-pack-v1` in Player.log.

AZR-102 AZR-72 AZR-71 AZR-73 AZR-97 AZR-65 AZR-70

### Fixed
- **Visitor perk popups** (`identity-pack-v1`, AZR-102) — auto-perk messages (`reached the skill for …`) no longer fire for visitors, guests, or raiders when they spawn. A caravan of skilled NPCs used to dump one message per perk and hitch low-end PCs. Colonist unlocks still show. New settings toggle **Announce perk unlocks for visitors** (default off). Soft / Default / Hard do not change this. EN/CN/RU.
- **Mid-save install** (`patch-162-v1`) — rivalry, touch-need, family life/echo, family join, and ex-lover reconcile now run off `TicksGame % 2500`. The old saved `driftTickCounter` started at 0 when you added the mod to an existing colony and never lined up with the game clock, so those systems never fired.
- **Guarded Harmony** — each patch class is applied on its own; one missing target logs and skips instead of aborting the rest of Deep Colony.
- **JobDriver Harmony** (`harmony-jobdriver-v1`, AZR-95) — mentor and counsel jobs inherit vanilla `JobDriver.Cleanup`. Harmony treated that as a patch auxiliary and logged four errors. Only types with `[HarmonyPatch]` are patched now.
- **Last of the line enumeration** (`azr-94`) — `RefreshAllLastOfTheLine` now swallows `Collection was modified` on Kill / Recruit / SetFaction as well as the interval tick. The 1.6.1 snapshot already stopped foreach on live lists.
- **Toxic trauma** — toxic-buildup checks poll from the game component every 2500 ticks instead of postfixing `Hediff.Tick` for every hediff on every pawn.

### Changed
- **Auto skill perks** (`auto-perks-v2`) — **1.6.1**. Perks at skill **5 / 10 / 15 / 20** grant themselves when the colonist reaches that level (no points). If the skill drops below the requirement, the perk lapses. Perk hediffs stay off the Health tab unless **Show perk hediffs** is on in mod settings. Skill-20 capstones default on. Shooting accuracy uses vanilla-scale bonuses (was +0.04, which the inspect rounded to **+0.0**). One-time **1.6.1** letter on load covers perks, family-tab UI, and last-of-the-line. Workshop description updated (`assets/workshop/deep-colony-description.bbcode`); the old 2.0 what's-new block is gone.

### Added
- **Known trauma triggers** (`identity-pack-v1`, AZR-72) — after the first flashback, inspect names what sets the colonist off (fire, insects, capture, mass casualties, toxins, combat, betrayal). Hidden until that first reaction, same discovery habit as Homesteader allergies. EN/CN/RU.
- **Colony chronicle export** (`identity-pack-v1`, AZR-71) — **Export chronicle** on the Legacy tab copies a written colony history (founders, mentors, trauma, wills, remembrance, family notes, heirlooms) to the clipboard and writes `DeepColony_*_chronicle.txt` next to RimWorld saves. EN/CN/RU.
- **Mentor retraining** (`identity-pack-v1`, AZR-73) — a mentor who owns the other exclusive L15/capstone branch can retrain an apprentice over **8** teaching sessions. Off on Soft/Default, on for Hard. EN/CN/RU.
- **Divorce** (`identity-pack-v1`, AZR-97) — right-click a spouse to dissolve the marriage. Writes ExSpouse so D23 breakup wound fires; children get a short thought; Legacy letter. Uses the family-join toggle. Date Night still owns romance jobs. EN/CN/RU.
- **Quiet Hours** (`identity-pack-v1`, AZR-65) — room-level noise from workbenches, generators, turrets, and mining (walls contain it). Sleeping in a loud room drains rest; counsel and mentoring are weaker. Bedroom inspect warns at 0 mood before the sleep penalty. Soft 0.6 / Default 1.0 / Hard 1.35 intensity. Not Strata infestation noise. EN/CN/RU.
- **Estate** (`identity-pack-v1`, AZR-70) — name an heir on the Legacy tab. On death, named heir (else oldest child, else spouse) inherits; other children get a passed-over thought. Sleeping in the dead colonist's bed is a small mood beat. Heirlooms remember the carrier line. Toggle default on. EN/CN/RU.
- **God-mode bring family** (`godmode-family-v1`, AZR-96) — **debug only**. With DevMode and god mode on, right-click the Family inspect tab title (all living kin) or a node (that relative, plus all-family). Spawns them on this map, recruits as colonists, skips the dead and people who are already colonists here. Also **Bring family here as colonists** on the Deep Colony debug palette. EN/CN/RU. Not shown in normal play.
- **Touch-need traits** (`touch-need-v1`) — **1.6.0**. Spec F01/F02 in [docs/ideas/deep-colony-touch-averse.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-touch-averse.md). Comfort is a named ladder (distant / familiar / at ease / fine with touch / intimate). **Touch-averse** has reserved / touch-averse / touch-intolerant (existing pawns stay degree 0). **Touch-starved** needs trusted contact and romances at "at ease." **Tactile** and **cuddly** are mood-only on the same meter. Romance waits until that person reaches the required tier (earned in touching distance, slowly in the same room; organic attempts also need to be adjacent). Existing couples, scenario pairs, and ex-lovers (D18) are not blocked. Homesteader polyarmory cannot force a bed share they still refuse. Date Night still owns romance schedules. Toggle + days / threshold sliders; Soft faster, Hard slower. EN/CN/RU. Dev: grant each trait, max nearby comfort, log dump.
- **Despicable 2 / RimPacts diplomacy** (`diplomacy-compat-v1`) — fail-open, no extra dependencies. Tribute, envoy visits, and family join/defect nudge Hero Karma and RimPacts trust when those mods are loaded. Executing kin hits trust only (Despicable already karmas execute/release). Toggle in settings, default on; Soft / Default / Hard do not change this. Empire Refactored is not hooked.
- **Family tree pedigree** (`family-tree-pedigree-v3`) — **Pedigree** / **Rows** button on the Family tab title row (and the family-tree window). Same setting as mod options. Ancestors above, descendants below, with kin lines. Off keeps generation rows. Soft / Default / Hard do not change this.
- **Family join / reconcile** (`family-join-v1`) — spec D17/D18 in [docs/ideas/deep-colony-batch-d.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-batch-d.md).
  - **D17** Kin of colonists on the player home map may join from visits or defect from raids. Spouse is the highest chance; fiancé / parent / child / lover / sibling / grandparent follow. **Ex-lovers do not join this way (0%)**. Non-hostile family recruit skips the goodwill penalty; hostile kin keep a faction grudge (`FactionRepReason.FamilyDefect`).
  - **D18** Ex-lovers and ex-spouses on the same map may get back together. More than three reunions marks a **toxic relationship** that counseling / therapy can ease. Date Night still owns romance schedules.
  - **D19** (`family-loyalty-v1`) Unwavering prisoners can be reached **only by family**, and only if they like each other (mutual opinion). A successful talk sets them recruitable again so wardens can work.
  - **D20–D24** (`family-beats-v1`) More family beats on the same join toggle: in-law welcome on colonist marriage; kin homecoming after time away; kin/ex dying while not a colonist; breakup wound; executing kin/ex (betrayal trauma).
  - **E01–E05** (`family-life-v1`) Grandchild born (grandparents + Legacy note); kin taken / returned; tended by family; last of the line / the line continues; step-family on marriage.
  - **E06–E10** (`family-echo-v1`) Prison visit; release kin (inverse of execute); family-tradition teach letter; kin downed beside you; empty nest.
- **Batch D** (`batch-d-v1`) — leftovers, fixes, and the next identity layer. Spec: [docs/ideas/deep-colony-batch-d.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-batch-d.md).
  - **C11 leftovers** First harvest as a family + marriage letters on the Legacy tab.
  - **C15 leftovers** Right-click silver / gold / jade / a valuable gift as tribute (still `AddFactionDrift`).
  - **C18 leftovers** Ideology funeral rituals ease violent-loss trauma (fail-open).
  - **D01** Family meal thought when eating in the same room as kin.
  - **D02** Parent reunion thought when an adult child returns to a parent's map.
  - **D03** Coming-of-age letter with the childhood memory.
  - **D04** Classroom extra: two or more apprentices plus a Biotech blackboard (on top of the existing 1.15).
  - **D05** Assigned envoy present at a successful trade writes extra goodwill.
  - **D06** Returning to a surface map eases Odyssey isolation.
  - **D07** Quiet indoor room (no work benches) therapy bonus.
  - **D08** Spouse / lover extra ease at funerals and remembrance day.
  - **D09** Legacy tab lists traumatized count + remembrance names.
  - **D10** Reputation tab ally / hostile filter.
  - **D11** Perks tab shows archetype on each row.
  - **D12** Right-click counsel prisoner (still settings-gated, default off).
  - **D13** Strata gas / firestorm downs use existing toxic/fire trauma with a keyed reason.
  - **D14** Inspect shows trauma types, teach progress, envoy, and rival.
  - **D16** Family tree on the pawn Character inspect pane (and a Bio-card button). Click a relative to select and jump to that pawn; dead kin included; teaching line listed separately.
- **Batch C (Phases 6–9)** (`batch-c-v1`) — post-2.0 QoL, kin memory, DLC/sibling hooks, gated envoy/tribute. Spec: [docs/ideas/deep-colony-batch-c.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-batch-c.md).
  - **C01** Untreated-trauma alert after a 1-day grace (same pattern as unspent perk points).
  - **C02** Counseling history on inspect (last counselor, session count, confidant progress).
  - **C16** Perks tab filters: all / unspent / Hard-only nodes, plus skill dropdown.
  - **C04** Royalty titles sort envoy candidates first; titled envoys add a little extra goodwill (fail-open).
  - **C11** Rare family birthday / anniversary letters, capped and listed on the Legacy tab.
  - **C12** Deathbed lesson — a dying mentor can finish one last teach or pass a tier-1 perk if the apprentice is on the map.
  - **C17** Childhood memories — colony-born kids (not growth vats) keep a short “I grew up here” thought into adulthood.
  - **C18** Funerals ease violent loss — burying or burning the body ages that trauma faster.
  - **C21** Sibling bond — colony-raised siblings get extra opinion and a further teach-gap discount.
  - **C08** Date Night lovers reach confidant in 2 counsel sessions instead of 3 (fail-open).
  - **C09** Grand Chef extra mood only on Homesteader pantry foods (fail-open).
  - **C10** Strata cave-in / Stormproof ion-storm downs apply existing trauma with a keyed reason.
  - **C03** Ideology precepts: counseling sacred (faster therapy) vs stoic (skip auto-counsel, slower fade). Fail-open.
  - **C05 / C06** Anomaly horror trauma and Odyssey isolation/crash trauma (DLC-gated defs; counseling still works).
  - **C07** Child raid witnesses get a lighter, shorter thought (slider; 0% off).
  - **C24** Gene vs blood — inspect line when xenogenes sit against a family skill tradition.
  - **C13** Prisoner counsel recruitment path (default off; does not replace Warden chat).
  - **C15** Apology / tribute — Reputation tab spends 200 silver for a ledger goodwill row.
  - **C23** Envoy visit — settings-gated goodwill pulse to an allied settlement (Hard on; no caravan form).
- **Post-2.0 idea pool (Batch C)** — 20 ideas, Phase 6–9 (QoL alerts/filters, kin memory, DLC/sibling hooks, gated envoy/tribute). Spec: [docs/ideas/deep-colony-batch-c.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-batch-c.md).
- **GitHub zip restored** — `DeepColony.zip` published again on the rolling `latest` release for non-Steam installs (alongside Workshop).
- **Load order** — `loadAfter` Living World so DC’s soft LW goodwill consumer sees LW signals when both are active (`repo-hygiene-no-debate`).
- **Deep Roots scenario** — generational-colony showcase start; locks Azrael when Homesteader is loaded.
- **CN/RU language spot-check (2.0)** — filled missing Chinese Simplified + Russian Keyed strings for settings/presets, Perks/Legacy/Reputation tabs, Phase 3–5 trauma/rep/power UI; DefInjected for main tabs, Phase 5 perks/hediffs/archetypes, specialty traumas, group counsel, confidant/rival.
- **Workshop / docs polish** — About.xml description rewritten per system for 2.0 (Perks/Legacy/Reputation tabs, capstones/branches/respec/archetypes, specialty trauma + group counsel + confidant, elders/rivalry/blackboard, heirlooms + traditions, ledger + envoys + epithets); docs site rebuilt with per-system 2.0 cards (“New in 2.0” / “Hard preset” tags, what’s-new grid, 2.0 badge) instead of a single blurb; Soft/Default keep power systems & attitude consequences off, Hard enables the heavier set. → [docs/deep-colony.html](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/deep-colony.html)
- **Nemesis soft-compat note** — capture/truce goodwill reviewed vs DC ledger: no conflict (Execute/Release = vanilla goodwill; Truce = timer only; DC does not double-buffer). Font’s later Rimesis leader-raid injection idea recorded. → [docs/ideas/nemesis-rimesis-compat.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/nemesis-rimesis-compat.md)
- **Phase 5 power systems** (`phase5-power-v1`) — settings-gated skill-20 capstones; branching L15 picks; perk forget/respec (cooldown + mood); cross-skill archetypes; conservative recruit pre-perks; heirlooms on colonist death; chronic stress hediff from untreated trauma expiry (counseling eases it). Most power toggles default off; Hard preset enables the combat/power set.
- **Phase 4 reputation transparency** (`phase4-reputation-v1`) — Reputation main tab with per-faction ledger + pending drift; personal envoy assignment (periodic goodwill / death penalty); attitude states with settings-gated trade/caravan/raid consequences (default off; Hard preset on). All events still flow through `AddFactionDrift`.
- **Phase 3 trauma depth** (`phase3-trauma-depth-v1`) — therapy quality scales with Social/opinion/room; group counsel job; fire/toxic/insect + betrayal traumas; scars + resilience/seasoned growth after recovery; contextual flashbacks; combat habits hediff; optional draft/warden penalties (default off); faction grudges; days of remembrance.
- **Phase 2 mentoring & generations** (`phase2-mentor-gen-v1`) — skill-focus mentor float menu; family mentors need −1 skill gap; Biotech blackboard in room (+15% active mentoring XP); Legacy main tab; dead parents + grandparents inheritance + Biotech gene backoff; family skill traditions; adoptive caregiver passion echo; elders (60+) labor slowdown hediff + mentoring boost + late perk point; tier-1 perk apprenticeship after 3 sessions; professional rivalry (+10% competitive XP).
- **Phase 1 quick wins** (`phase1-quickwins-v1`) — perk numeric tooltips; colony Perks main tab + unspent-points alert (1 day); skill rust slowed/stopped by perk tier + double XP reclaiming lost levels; faction settlement epithets from goodwill; founder/parent surnames on colony-born; apprentice graduation letter + optional passion; confidant relation after 3 counsel sessions (+25% therapy); teaching lineage on inspect.
- **Phase 0 foundation** (`phase0-foundation-v1`) — mod settings (per-system on/off, soft/default/hard presets, combat shock / mentor XP / drift MTB / massacre / inheritance / therapy sliders); expanded Dev tools (clear trauma, force mentor, inject drift, backfill perk gates, settings snapshot); retroactive perk-gate points for recruits who joined past skill 5/15. → [docs/ideas/deep-colony-updates.md](https://github.com/AzraelGodKing/rimworld_mods/blob/main/docs/ideas/deep-colony-updates.md)
- **Phased roadmap triage** — 42 ideas tagged Phase 0–5 on ROADMAP + ideas doc.
- **Living World soft consumer (DC1)** — fail-open register on `LivingWorldSignals`; visible decisive victories / betrayals / refugee flights nudge existing `AddFactionDrift` (shared-enemy boost / ally sympathy). No LW project reference.
- **Chinese Simplified & Russian language packs** — full Keyed + DefInjected translations (perks, trauma, mentoring, inheritance, jobs, thoughts).

### Fixed
- **Family tree close button** (`family-tree-close-v1`) — **1.6.1**. **Rows** / **Pedigree** on the Family tab sits left of the inspect **X** so the close button is fully visible.
- **Family tree Bio button** (`family-tree-bio-v1`, AZR-93) — **1.6.1**. Removed the **Family tree** button on the Bio card so it no longer covers vanilla **Banish**. Use the **Family** inspect tab. Still gone in 1.6.2.
- **Last of the line during floor open** (`lotl-tick-v1`) — **1.6.1**. The periodic last-of-the-line scan no longer foreach-walks live pawn lists. Opening a Strata floor (or any map that adds pawns mid-tick) no longer throws `Collection was modified`.
- **Empty nest** (`empty-nest-adults-v1`) — only when an adult child leaves the home map, and only if every living child is gone from that home (including carried babies and kids on linked pocket floors). Picking up a newborn no longer gives the thought.
- **Last of the line** (`last-of-line-v1`) — message only when the last living colony blood kin **dies** (on or off the map). Carried babies, caravans, and other maps still count. Starting pawns with no family stay quiet. "Blood kin again" only after last-of-the-line has fired.
- **Colony sibling thought** — `DC_Thought_SiblingBond` was missing `<defName>`, so the thought loaded unnamed and translations did not bind.
- **Family tree clip** (`family-echo-v4`) — generation headers used an 18px row with Small font, so Parents / This generation / Children were cut off. Headers now get a full line. The Family tab also no longer hangs off the inspect pane.
- **Rivalry scan** — pair checks run on a 2500-tick interval with a reused list (not a fresh scan every call).
- **Deathbed lesson** — only player-side mentors and apprentices.
- **Funeral message** — only if someone actually had violent-loss eased.
- **Untreated-trauma alert** — counseling restarts the 1-day grace if trauma remains.
- **Family birthday** — implied siblings and caravan kin count as living family.
- **Confidant inspect** — bond progress uses the last counselor (Date Night lovers still 2 sessions).
- **ISEKAI RPG Leveling traits** — inheritance skips Rank (F–SSS) and destiny traits. Growth / combat / utility aptitude traits inherit like vanilla (`general-fixes-v1`).
- **NPC birth inheritance stamp** — `ApplyBirthOutcome` no longer marks every humanlike baby processed. Only player-faction / former-colonist pawns roll; stillborns are skipped. Recruits still inherit on join.
- **Biotech gene backoff** — skips trait/passion rolls for non-Baseliner xenotypes and implanted xenogenes (endogene xenotypes were slipping through).
- **Grandparent donors** — dead non-colonist grandparents no longer donate. “Processed inheritance” is not treated as colony blood.
- **Mentor loops** — cannot assign A→B when B already mentors A.
- **Envoy uniqueness** — assign/clear/find scan caravan and transport-pod colonists, not only map pawns.
- **Envoy right-click flood** — pawn float menu is one Envoy submenu instead of a row per faction; Reputation tab can assign/clear envoy (Steam Aug 15).
- **Mentor float menu** — multiple teachable skills nest under one Mentor submenu.
- **Warden dread ThoughtDef** — removed invalid `validWhileMinified` XML field (1.6 load error).
- **Reputation tab layout** — left list is name/goodwill only; attitude, standing, envoy, and ledger show on the right after selecting a faction.
- **Fix lineage check** — `IsLineagePair` no longer calls `DirectRelationExists` on Sibling/Grandparent/Grandchild (implied relations); stops log spam on mentor float menu.

### Changed
- **Workshop preview (2.0)** — new `About/Preview.png`: glowing perk-tree constellation behind the title, same dark ember look (picked from 5 generated candidates); 900×600 at ~0.84 MB, under Steam's 1 MB limit. Docs hub card (`docs/img/DeepColonyPreview.png`) synced to match.
- **Workshop description (2.0)** — Steam BBCode description rewritten per system for 2.0 (what's-new tabs/presets section, Hard callouts); source of truth at [assets/workshop/deep-colony-description.bbcode](https://github.com/AzraelGodKing/rimworld_mods/blob/main/assets/workshop/deep-colony-description.bbcode).
- **A12 chalkboard** — mentoring room bonus uses Biotech **blackboard** instead of custom teaching-notes furniture (removed `DC_TeachingNotes`).
- **Public release** — docs site declassified (`docs/deep-colony.html`); Steam Workshop + `DeepColony.zip` on the rolling GitHub `latest` release; `PublishedFileId.txt` checked in. Mystery `ledger.html` redirects here.
- **Workshop preview** — compressed `About/Preview.png` (~1.63 MB → ~0.38 MB) so Steam Workshop accepts it (Preview must be under 1 MB).
- Deep Colony C# project uses `Krafs.Rimworld.Ref` (same CI pattern as sibling mods).

### Fixed
- **Bereavement stacks with Violent Loss** — second close violent death upgrades by removing Violent Loss before applying BereavementShock.
- **Massacre trauma latch** — massacre flag clears when the death window drops below the cluster threshold (trickle deaths no longer block future massacres forever).

### Added
- **Counsel trauma job** — doctors (and right-click) can run counseling sessions that advance trauma recovery; random therapy chat remains as a light supplement.
- **Mentoring work type** — dedicated `DC_Mentoring` work type (no longer buried under Warden), with skill-gap and no-mutual-loop rules.
- **Artistic perk tree** — inspired hand / master artisan (levels 5 / 15).
- **Faction reputation hooks** — successful trades, visitor gifts, and shared-enemy kills (fractional drift accumulates).
- **Birth inheritance** — `PregnancyUtility.ApplyBirthOutcome` plus spawn/join paths; richer passion inheritance (minor + rare major).
- **Captivity on rescue** — former player colonists returning from enemy factions get captivity trauma; mentorship links clear on death.
- Inspect readout for perk points, mentor/apprentices, and active trauma.
- Build stamp `systems-complete-v1`.

### Fixed
- **Therapy prolonged trauma** — healing incorrectly decreased thought age; vanilla memories expire when age rises, so therapy now advances age toward expiry.
- **Mentor Social XP explosion** — teaching toil awarded Social XP every tick (~80k/session). Now interval-based, and active sessions clear on job interrupt.
- **Only one mentoring pair colony-wide** — active-session registry now supports concurrent pairs and resets on load.
- **Ally goodwill collapse** — natural drift was −1 goodwill per hour for every friendly faction (~−24/day). Now rare MTB drift only above +40 / below −40.
- **Combat shock on every down** — now 40% chance and only from hostile damage (1.6 private `MakeDowned` hook).
- **Perk points every skill level** — points only at perk gate levels 5 and 15.
- **Crafting perks used WorkSpeedGlobal** — swapped to modest `GeneralLaborSpeed` so they don't accelerate all work.
- **Perk hediffs missing after load** — reapplied from unlocked perk list on spawn/load.

### Added
- **Massacre trauma** — 3+ colonist deaths in one day applies massacre survivor trauma to living colonists on that map.
- **Captivity trauma** — joining the colony after non-player imprisonment applies captivity trauma.
- **Bereavement shock** — a second close violent loss while grieving upgrades to bereavement shock.
- **Birth inheritance** — children born into the colony (no `SetFaction`) now run inheritance on spawn.
- Build stamp `ship-review-v1` logged at startup.

### Changed
- Apprenticeship XP multipliers: passive 1.25× / active 1.40× (was 1.4 / 1.6).
- Softened combat shock / violent loss / massacre mood hits; trimmed top-tier construction, research, and cooking perk magnitudes.
- Therapy social interaction weight scaled down so it doesn't dominate chat.
- Faction raid/trade drift amounts slightly reduced.
