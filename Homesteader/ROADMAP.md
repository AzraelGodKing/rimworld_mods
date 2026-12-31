# Homesteader — ROADMAP

Playable core is in. Idea pool (IDs, Steam QoL, build order):
[docs/ideas/homesteader-updates.md](../docs/ideas/homesteader-updates.md).

Series-wide soft-compat, Azrael storyteller, and showcase scenario:
[../ROADMAP.md](../ROADMAP.md).

**Living World:** Homesteader does **not** own off-map faction sims. Farmstand, harvest festival, aging preserves, Diggo supplier, and livestock yard features stay here. If [Living World](../docs/ideas/living-world.md) is loaded, Homesteader may only **consume** famine/refugee chronicle flavor (optional keyed lines) — fail-open, no hard dependency.

**Goat pen:** `Homesteader_GoatPen` was removed. Do not restore it. Dairy livestock = new **dairy shed** (HS-A07).

---

## Phase 0 — Workshop QoL

- [x] **HS-Q01** Homesteader architect tab (storage/cellars off Furniture)
- [x] **HS-Q02** Keep Homestead tab (do not hijack Adaptive Storage Framework — it has no Storage category)
- [x] **HS-Q03** Texture audit (directional drying rack / missing `_north` files are in `Textures/Homesteader/Buildings`)
- [x] **HS-Q04** Player settings pack (allergies, favorites, coop, Kats, cooling)

## Phase 1 — Pantry you feel

- [x] **HS-A01** **Harvest festival** — maypole annual ritual (Ideology-aware, works without); mood, trade attraction, seasonal food. 2.0.0: per-map pantry, trader caravan pull, pumpkin pie / cider feast step, preserves named in the letter. 2.1.0: Ideology maypole festival precept (Ideology/ folder).
- [x] **HS-A02** **Well-stocked larder mood** — ThoughtWorker tiered buff from distinct preserved foods in cellars/pantries (2.0.0, 3/6/9 kinds per map)
- [x] **HS-A03** **Aging** — cheese / cider value tiers over time in cool storage (no ham def exists)

## Phase 2 — Yard & livestock

- [x] **HS-A05** **Guard geese** — tame geese and goose nests warn of hostiles within 18 cells, one message per raid (2.1.0)
- [ ] **HS-A06** **Prize livestock** — hidden quality across generations; festival + coop synergy
- [x] **HS-A07** **Dairy shed** — periodic milk (companion to chicken coop); new def, not GoatPen (2.1.0)
- [x] **HS-A08** Bees need bloom in radius (2.0.0)
- [ ] **HS-A09** Scarecrow + rare fox-on-coop incident

## Phase 3 — Trade & brand

- [ ] **HS-A04** **Farmstand** — roadside stand selling preserves to visitors + colony brand (Homesteader-local, not Deep Colony goodwill)
- [ ] **HS-A10** County-fair visitor

## Phase 4 — Power & season

- [x] **Water building ladder** — barrel trickle → cistern stockpile+catch → tower capacity; hand-dug → deep well; still = boiled sidegrade; fountain drinks jugs
- [ ] **HS-A11** **Waterwheel** — river water power; interacts with Stormproof droughts
- [x] **HS-A12** Maple sugaring season
- [x] **HS-A13** Rain-aware barrels / drought empty (2.0.0; drought = Odyssey drought condition)

## Phase 5 — Soft-compat consumers (do not move into Living World)

- [x] **HS-S01** Optional flavor when Living World reports outlander famine / refugees (string hooks only)
- [x] **HS-S02** Drought inspect on rain barrels and cisterns (2.0.0; reads the Odyssey drought condition Stormproof defends against)
- [x] **HS-S03** Deep Colony Grand Chef + Homesteader meals (defName list; DC-C09). Deep Colony ships `HomesteaderMealUtility`.
- [ ] **HS-S04** Nemesis pantry / smokehouse targeting remains a **Nemesis** soft-compat item (defName list), not a Homesteader world-sim
