---
name: cucumber-clicker-unity
description: Build "Cucumber Clicker", an idle/clicker mobile game in Unity C# where players tap a cucumber, sell cucumbers at the market, pickle them in real-time jars for much higher value, and buy upgrades, new recipes and (very expensive) auto-producers. Use when creating, extending, balancing or debugging this game.
---

# Cucumber Clicker — Unity C# Mobile Game

You are building a portrait-mode mobile idle game in Unity (C#). The core idea is Cookie Clicker, but with a second layer: **pickling**. Raw cucumbers are cheap; pickled cucumbers are worth far more but take real-world time.

Read this whole file before writing code. Follow the build phases in order and check off the acceptance list at the end of each phase.

---

## 1. Core loop

```
Tap cucumber ──► Cucumbers ──┬──► Sell raw at Market ──────────────► Coins
                             └──► Put in Jar (recipe, real time) ──► Pickles ──► Sell ──► Coins (×50 … ×7500, more with market level)
Coins ──► Upgrades (tap power, jars, recipes, producers) ──► more cucumbers / better pickles
```

- **Tap**: tapping the big cucumber in the center of the Farm screen gives `+tapPower` cucumbers (starts at 1).
- **Sell raw**: 1 cucumber = 1 coin (base), sold in lots that double with every sale: 1, 2, 4, 8, …
- **Pickle**: choose a recipe, load cucumbers into an empty jar, wait real time, collect pickles, sell them.
  - Reference example from the designer: 5 cucumbers raw = 5 coins; 5 cucumbers in Quick Brine for 3 minutes = 250 coins at market level 1.
- **Upgrade**: spend coins on tap power, more/bigger jars, faster/better recipes, new recipes, and auto-producers.
- **Unlock**: new recipes, upgrades and producers appear as the player progresses (based on lifetime stats).

Design intent: short recipes give the best coins-per-minute for active players; long recipes are for players who close the game and come back. Auto-producers are a **late-game reward** and must feel expensive.

---

## 2. Technical requirements

- **Engine**: Unity 6 LTS (or the version already in the project). C#, uGUI + TextMeshPro.
- **Target**: Android and iOS, portrait only. Canvas Scaler: Scale With Screen Size, reference 1080×1920, match 0.5. Respect the device safe area (notches) with a `SafeArea` component on the root panel.
- **Language**: all in-game text is **English**. Keep every player-facing string in one place (`Strings.cs` or a localization table) so it can be translated later.
- **Numbers**: store currency and counts as `double`. Display with a shared formatter: `999`, `1.23K`, `45.6M`, `7.89B`, `1.00T`, then `aa`, `ab`, ….
- **Time**: all timed logic uses `DateTime.UtcNow` stored as `long` ticks. Never use `Time.time` or frame counts for pickling, because pickling continues while the game is closed.
- **Data-driven**: recipes, upgrades and producers are `ScriptableObject` assets. No balance numbers hard-coded in gameplay scripts.
- **No external servers.** Everything is local.

### Project structure

```
Assets/
  _Game/
    Scripts/
      Core/        GameManager.cs, GameState.cs, TimeService.cs, NumberFormatter.cs
      Economy/     Wallet.cs, Market.cs, CostFormula.cs
      Pickling/    PicklingManager.cs, JarState.cs, RecipeData.cs
      Upgrades/    UpgradeManager.cs, UpgradeData.cs, UnlockCondition.cs
      Producers/   ProducerManager.cs, ProducerData.cs
      Save/        SaveSystem.cs, SaveData.cs
      UI/          FarmScreen.cs, PickleScreen.cs, MarketScreen.cs, UpgradeScreen.cs,
                   TabBar.cs, FloatingText.cs, JarView.cs, ShopItemView.cs, SafeArea.cs
      Debug/       DebugPanel.cs
    Data/          Recipes/*.asset, Upgrades/*.asset, Producers/*.asset
    Prefabs/  Scenes/Main.unity  Art/  Audio/
  Tests/EditMode/  FormulaTests.cs, PicklingTests.cs, SaveTests.cs
```

Keep game logic in plain C# classes that do not depend on `MonoBehaviour` where possible, so it can be unit-tested. UI scripts only read state and call methods; they never change numbers directly.

---

## 3. Game systems

### 3.1 Tapping
- Big cucumber button centered on the Farm screen.
- Each tap: `cucumbers += tapPower`, spawn floating `+N` text at the touch point, squash-and-stretch the cucumber (scale 1 → 0.9 → 1.05 → 1 over ~0.15 s), small particle burst, light haptic on supported devices.
- Support multi-touch (each finger counts) but cap at 20 taps/second to stop auto-clicker abuse.

### 3.2 Market
- **Market level** starts at 1 and rises by 1 with every raw sale (`marketLevel = rawSales + 1`). `rawSales` is part of the save.
- Sell raw cucumbers: one **Sell N** button. Each sale is exactly one lot, `lot = firstRawSaleAmount × rawSaleGrowth^(marketLevel − 1)` (defaults 1 and 2), so the sales go 1, 2, 4, 8, …. The button is grey until the player owns the whole lot. Extra cucumbers are kept.
- Pickles sell for `batch value × Haggling × pickleValueGrowth^(marketLevel − 1)` (default 1.15), using the market level at the moment of sale. Prices shown in the jar picker and the Upgrades tab use the current level.
- **Sell Everything** sells all pickles at the current level, then one raw lot if owned.
- Sell pickles: one row per pickle type the player owns, showing count and value each, with **Sell All**.
- Show the coins earned as a floating number and update the wallet instantly.

### 3.3 Pickling (jars)
- The player owns **jars** (start with 1, capacity 5 cucumbers).
- To start a batch: tap an empty jar → choose a recipe (only unlocked ones) → choose amount (slider, 1 … min(capacity, cucumbers owned)) → **Start**. Cucumbers are removed immediately.
- A running jar shows recipe name, amount, progress bar and remaining time (`2m 13s`, `3h 05m`).
- When done, the jar shows **Ready!**. Tapping it collects the pickles into the pickle inventory.
- **Snapshot rule**: when a batch starts, store `startUtcTicks`, `durationSeconds` and `valuePerPickle`. Upgrades bought later do not change a batch that is already running. This keeps the math simple and predictable.
- **Real-time rule**: a jar is finished when `TimeService.UtcNow >= start + duration`, whether or not the game was open.
- Pickle inventory stores, per recipe, `count` and `totalValue`; selling pays `totalValue` and resets both. (This handles batches made at different quality levels.)

### 3.4 Recipes (pickling methods)

Value = coins per cucumber put in. Unlock = lifetime coins earned that makes the recipe visible and buyable; Cost = coins to unlock it.

| id | Name | Time | Value / cucumber | Visible at lifetime coins | Unlock cost |
|---|---|---|---|---|---|
| quick_brine | Quick Brine | 3 min | 50 | start (owned) | 0 |
| garlic_dill | Garlic Dill | 10 min | 125 | 30,000 | 15,000 |
| bread_butter | Bread & Butter | 30 min | 300 | 200,000 | 100,000 |
| spicy_chili | Spicy Chili | 1 h | 500 | 1,000,000 | 500,000 |
| kosher_sour | Kosher Sour | 4 h | 1,500 | 10,000,000 | 4,000,000 |
| cucumber_kimchi | Cucumber Kimchi | 8 h | 2,750 | 50,000,000 | 20,000,000 |
| golden_royal | Golden Royal Pickle | 24 h | 7,500 | 500,000,000 | 200,000,000 |

`RecipeData` fields: `id, displayName, description, icon, baseDurationSeconds, baseValuePerCucumber, unlockCondition, unlockCost, jarTint (Color)`.

### 3.5 Upgrades

All repeatable upgrades use `cost(level) = baseCost × growth^level` (level = times already bought).

**Tap upgrades**

| id | Name | Effect per level | Base cost | Growth | Max |
|---|---|---|---|---|---|
| tap_power | Stronger Hands | +1 cucumber per tap | 15 | 1.5 | 100 |
| tap_multiplier | Golden Gloves | ×2 tap power (multiplies) | 100,000 | 25 | 10 — visible at 50,000 lifetime coins |

`tapPower = (1 + tap_power level) × 2^(tap_multiplier level)`

**Jar upgrades**

| id | Name | Effect | Base cost | Growth | Max |
|---|---|---|---|---|---|
| jar_count | Extra Jar | +1 jar | 100 | 4 | 7 (8 jars total) |
| jar_capacity | Bigger Jars | +5 capacity for every jar | 50 | 1.8 | 40 |

**Per-recipe upgrades** (one set for each unlocked recipe; base cost = `max(50, recipe.unlockCost × 0.5)`):

| Name | Effect per level | Growth | Max |
|---|---|---|---|
| Better Ingredients | +10% value | 1.6 | 25 |
| Faster Fermentation | −5% duration | 2.0 | 10 (−50% cap) |

`duration = baseDuration × (1 − 0.05 × speedLevel)`
`valuePerCucumber = baseValue × (1 + 0.10 × qualityLevel)`

**Market upgrade**

| id | Name | Effect | Base cost | Growth | Max |
|---|---|---|---|---|---|
| market_haggle | Haggling | +5% sell price on everything | 40,000 | 2.2 | 20 — visible at 20,000 lifetime coins |

### 3.6 Auto-producers (late game, deliberately expensive)

Producers generate cucumbers per second. They must feel like a long-term goal: the first one should take a dedicated player several hours of play to afford. Every worker row is always shown: before its unlock (lifetime coins in the table) it has a padlock icon and "Locked · unlocks at X lifetime coins (earned so far)" with no buy button; after it, the normal icon and its price.

Producers are shop items (`ShopItemKind.Producer`, id `producer:<id>`): the item's level is how many the player owns, so buying, prices, unlock toasts, saving and discounts work like upgrades. They live in a **Workers** section at the bottom of the Upgrades tab (no 5th drawer tab, so the scene doesn't need rebuilding). Assets: `Data/Producers/*.asset` (`ProducerData`), listed in `GameConfig.producers`.

Rescaled after the market rebalance (original table × 400 cost, × 20 output) so the first Farmhand lands around 3 h of active play. **Not playtested yet** — tune the assets.

| id | Name | Cucumbers / sec each | Base cost | Visible at lifetime coins |
|---|---|---|---|---|
| farmhand | Farmhand | 10 | 20,000,000 | 10,000,000 |
| garden_plot | Garden Plot | 60 | 160,000,000 | 80,000,000 |
| greenhouse | Greenhouse | 400 | 1,200,000,000 | 600,000,000 |
| hydro_farm | Hydroponic Farm | 2,400 | 10,000,000,000 | 5,000,000,000 |
| cucumber_factory | Cucumber Factory | 16,000 | 100,000,000,000 | 50,000,000,000 |

- Cost growth: `baseCost × 1.18^owned` (Bulk Brining: `1 + 0.18 × 0.95 = 1.171`).
- Output: `owned × rate × productionMultiplier × Dill-igent Workers × Kosher Synergy` (section 3.9). The top bar shows the total cucumbers/sec.
- Production is added every frame as a fraction (`cucumbers += rate × deltaTime`); display rounds down.
- **Offline production**: on app start (from the save's `lastSeenUtcTicks`) and on returning from the background, grant `rate × min(elapsed, offlineCapHours) × offlineEfficiency`. Defaults: `offlineEfficiency = 0.5` (0.75 with Offline Curing), `offlineCapHours = 8`, in `GameConfig`. If the player was away at least 60 s, show a "Welcome back" popup with the amount.
- Selling producers is not in the game (so Relish Recycling waits).

### 3.7 Unlock system
- `UnlockCondition` supports: `LifetimeCoinsAtLeast`, `TotalTapsAtLeast`, `RecipeUnlocked(id)`, `PicklesSoldAtLeast`.
- Visibility states for every shop item: **Hidden** → **Teaser** (shown as "???" with silhouette when the player reaches 50% of the condition) → **Available** → **Owned / Maxed**.
- When something becomes Available, show a toast ("New recipe: Garlic Dill!") and a red dot on its tab.

### 3.8 Lifetime stats (needed for unlocks and a Stats panel)
`lifetimeCoins, lifetimeCucumbers, totalTaps, picklesMade, picklesSold, firstPlayUtc, totalPlayTimeSeconds`.

### 3.9 Rebirth (prestige, levels 1–100)

Rebirth wipes the current run in exchange for a permanent **Brine Multiplier** and milestone passives. It is the long-term loop after Golden Royal Pickle.

**When the player can rebirth**
- The **Rebirth** row sits at the top of the Upgrades tab and is always visible. Its button shows progress (`run coins / requirement`) until the requirement is met, then turns into a green **Rebirth** button.
- Requirement: coins earned **this run** (`runCoins`, reset by every rebirth) `≥ rebirthBaseRequirement × rebirthRequirementGrowth^rebirthLevel`. Defaults 1,000,000 and 1.15, so rebirth 1 needs 1M, rebirth 10 needs ~3.5M, rebirth 100 needs ~1T. Max level 100.
- Tapping Rebirth opens a confirmation listing what is kept and lost, the new bonus, and any passive it unlocks.

**What resets / what is kept**

| Reset to the start of a run | Kept forever |
|---|---|
| coins (then set to starting cash), cucumbers, pickles, all jars (back to `startingJars`, running batches are lost), every upgrade and per-recipe upgrade level, recipe unlocks, producers, market level (`rawSales`), `runCoins` | `rebirthLevel`, lifetime stats, announced items (no repeat toasts), settings, Remove Ads |

**Core stacking mechanic**
- `brineMultiplier = 1 + brinePerRebirth × rebirthLevel` with `brinePerRebirth = 0.15` (+15% per rebirth, +1,500% at 100). Half-Sour Mastery (50) doubles `brinePerRebirth` retroactively (×31 at 100).
- `productionMultiplier = brineMultiplier × (3 if rebirthLevel ≥ 100 else 1)`.
- "Pickle production" in this game means **cucumber production**: tap power (Click Power) and producer cucumbers/sec (PPS).
  `tapPower = (base + tap_power level) × 2^(tap_multiplier level) × productionMultiplier × (2 while Sour Surge is active) × Garlic Infusion`.
  `cucumbersPerSecond = producer output × productionMultiplier × (1.2 with Dill-igent Workers)`.
- **Starting cash**: each run starts with `startingCoinsPerRebirth × rebirthLevel` coins (default 10, so 10, 20, … 1,000 coins). The game's currency is coins, so the "pickles" of the original idea are paid as coins.

**Milestone passives (every 5 rebirths, permanent once reached)**

Status: ✅ = works now; ⏳ = waits for a system that doesn't exist yet (Golden Pickles and selling producers are not designed yet). ⏳ passives are listed in the Rebirth info so players see them, but do nothing until their system lands.

| Rebirth | Passive | Effect in Cucumber Clicker | Status |
|---|---|---|---|
| 5 | Double Dip | Manual taps have a 15% chance to harvest 2× tap power. | ✅ |
| 10 | Starter Brine | Start every run with your first 10 producers (Farmhands) for free ("Cucumber Patches" = producers). | ✅ |
| 15 | Dill-igent Workers | All producers work 20% faster (×1.2 output). | ✅ |
| 20 | Golden Pickle Magnet | Golden Pickles spawn 25% more often and stay 3 s longer. | ⏳ Golden Pickles |
| 25 | Sour Surge | Manual taps build a combo meter (resets after 2 s without a tap). At 50 taps: 2× tap power for 10 s, then the meter starts again. | ✅ |
| 30 | Bulk Brining | The part of producer cost growth above 1 is 5% lower (`1.18 → 1.171`). | ✅ |
| 35 | Garlic Infusion | Every producer owned adds +0.5% tap power. | ✅ |
| 40 | Auto-Click Jar | A floating jar next to the cucumber taps it 3 times per second. Auto taps give tap power (with Brine and Sour Surge) but no Double Dip, no crits (until 95), and don't count toward the combo, Echo, the tap limit or `totalTaps`. | ✅ |
| 45 | Fermentation Interest | Every minute the game is open: `+min(0.5% of current coins, 10 min of production)` coins, where production = (cucumbers/sec + Auto-Click Jar cucumbers/sec) × raw cucumber price. | ✅ |
| 50 | Half-Sour Mastery | `brinePerRebirth` doubles (0.15 → 0.30), retroactive for every rebirth. | ✅ |
| 55 | Critical Crunch | Manual taps have a 5% chance to deal 10× tap power ("CRUNCH!"). Stacks with Double Dip. | ✅ |
| 60 | Vinegar Overflow | Golden Pickle buffs last 50% longer. | ⏳ Golden Pickles |
| 65 | Relish Recycling | Selling producers refunds 100% instead of 50%. | ⏳ selling producers |
| 70 | Kosher Synergy | A producer tier gets +10% output while you own at least one of the tier directly above it. | ✅ |
| 75 | Offline Curing | Offline producer income uses 75% efficiency instead of `offlineEfficiency` (50%). | ✅ |
| 80 | Spicy Brine | Golden Pickles have a 20% chance to trigger two buffs at once. | ⏳ Golden Pickles |
| 85 | Pickle Jar Echo | Every 10th manual tap also grants 5 s of production in cucumbers (cucumbers/sec + Auto-Click Jar rate). | ✅ |
| 90 | Dill Dynasty | Every shop item (upgrades, recipe unlocks, per-recipe upgrades) costs 50% less. | ✅ |
| 95 | Infinite Jar | The Auto-Click Jar taps 15 times per second and can Critical Crunch. | ✅ |
| 100 | The Mother Brine | 3× total production (see `productionMultiplier`) and the **Cosmic Cucumber** skin: the big cucumber shimmers through cosmic colors. | ✅ |

All numbers above (chances, durations, multipliers, requirement, starting cash) live in `GameConfig` under **Rebirth**; the milestone levels are fixed at multiples of 5.

---

## 4. Time and offline handling

- `TimeService.UtcNow` wraps `DateTime.UtcNow` so tests and the debug panel can fake or skip time.
- Save `lastSeenUtcTicks` on every save.
- On load and on `OnApplicationPause(false)` (returning to the app): `elapsed = now − lastSeen`.
  - If `elapsed < 0` (device clock moved backwards): treat elapsed as 0, do not advance anything, and keep the stored timestamps. Log a warning.
  - Jars need no special handling — they compare against their own start time. Clamp displayed remaining time at 0.
  - Apply offline producer income (section 3.6).
- **Notifications (optional, Phase 5)**: use `com.unity.mobile.notifications` to schedule a local notification "Your Garlic Dill pickles are ready!" when a batch starts; cancel it if collected early or the jar is cleared. Ask for permission the first time the player starts a batch of 30 minutes or longer, not at launch.

---

## 5. Save system

- JSON file at `Application.persistentDataPath/save.json`. Use Newtonsoft JSON (`com.unity.nuget.newtonsoft-json`) because `JsonUtility` cannot serialize dictionaries; or use serializable lists if you prefer `JsonUtility`.
- `SaveData` contains `saveVersion`, wallet, inventory, jars, upgrade levels by id, unlocked recipe ids, producer counts, lifetime stats, `rebirthLevel`, `runCoins`, `lastSeenUtcTicks`, settings (sound, music, haptics).
- Save on: every 30 s, `OnApplicationPause(true)`, `OnApplicationQuit`, and right after any purchase or rebirth. On mobile, `OnApplicationPause(true)` is the reliable one — never rely on quit alone.
- Write to `save.tmp`, then replace `save.json` (avoid corruption if the app is killed mid-write). Keep `save.bak` of the previous good save and fall back to it if parsing fails.
- Migrations: when `saveVersion` is older, run upgrade steps; unknown ids in a save are ignored, missing ids default to 0.
- Settings screen has **Reset Progress** with a two-step confirmation.

---

## 6. UI and screens

Portrait, bottom tab bar with 4 tabs (5 once producers are visible):

1. **Farm** — top bar (coins, cucumbers, cucumbers/sec if any producers), big tappable cucumber in the center, tap power shown under it.
2. **Pickle** — grid of jars (2 columns). Empty / Running (progress + timer + recipe tint) / Ready (bouncing, glowing). Locked jar slots show the Extra Jar price.
3. **Market** — sell raw and sell pickles (section 3.2).
4. **Upgrades** — sections: Tapping, Jars, Recipes (unlock new + per-recipe upgrades), Market.
5. **Workers** — producers (appears only when the first one becomes Teaser).

Rules:
- Coin and cucumber counters are always visible at the top on every tab.
- Buy buttons are green when affordable, grey when not; show cost with the number formatter. Long-press a buy button to buy repeatedly.
- Every tap target is at least 120 px tall at the 1080×1920 reference.
- Visual style: bright, friendly, cartoon; greens for cucumbers, warm yellows for coins, each recipe its own jar liquid color.
- Use placeholder art (simple shapes / free assets) if no art is supplied, but keep sprites swappable through prefabs.

---

## 7. Balancing and validation

- Put a `BalanceSimulator` editor window or EditMode test that simulates an "average active player" (5 taps/sec, buys the cheapest affordable upgrade, always keeps jars full with the best recipe by coins-per-jar-minute) and prints the minutes to reach each unlock.
- Targets (tune numbers in the ScriptableObjects, not in code, until these hold):
  - First upgrade within 30 s.
  - Garlic Dill unlocked within 10–15 min.
  - First Farmhand affordable after roughly 2–4 hours of active play.
  - Golden Royal Pickle after several days of mixed active/idle play.
- Unit tests (EditMode) must cover: cost formula, tapPower formula, recipe duration/value with upgrades, jar completion across a fake time jump, clock-rollback guard, offline income cap, save → load round-trip, loading an old-version save.

---

## 8. Debug panel (development builds only)

A red **CHEAT** button under the top bar, built at runtime and compiled out with `#if DEVELOPMENT_BUILD || UNITY_EDITOR`:
add coins/cucumbers, skip time (+1 min, +1 h, +1 day via `TimeService` offset), unlock everything, reset save, show raw save JSON.

---

## 9. Build phases

Work in this order. Finish and test each phase before the next.

1. **Core tap + market**: tapping, wallet, sell raw, number formatter, top bar, Farm and Market screens.
2. **Pickling**: jars, Quick Brine, start/progress/collect, pickle inventory, selling pickles, real-time completion.
3. **Save + offline**: save system, `TimeService`, pause/resume handling, clock-rollback guard, debug time skip.
4. **Upgrades + unlocks**: all upgrades, all recipes, unlock states, toasts, red dots, Upgrades screen.
5. **Producers + polish**: producers, offline income popup, notifications, juice (particles, haptics, sounds), settings, balance simulator.
6. **Mobile build**: safe area, Android/iOS player settings, test on a real device or device simulator, frame rate set to 60 (`Application.targetFrameRate = 60`).
7. **Rebirth** (section 3.9): needs the Phase 3 save. Core multiplier, starting cash and the ✅ passives first; each ⏳ passive is finished together with the system it depends on.

## 10. Acceptance checklist

- [ ] Tapping the cucumber adds exactly `tapPower` cucumbers and shows feedback.
- [ ] Raw sales take exactly 1, 2, 4, … cucumbers at 1 coin each; 5 cucumbers in Quick Brine for 3 min then sold at market level 1 = 250 coins (no upgrades).
- [ ] A jar started, app closed for longer than the recipe time, and reopened shows Ready.
- [ ] Moving the device clock backwards does not finish jars early or grant income.
- [ ] Upgrades bought mid-batch do not change that batch.
- [ ] Every recipe, upgrade and producer goes Hidden → Teaser → Available correctly.
- [ ] First Farmhand is not affordable early (simulator confirms the 2–4 h target).
- [ ] Killing the app at any moment never loses more than 30 s of progress and never corrupts the save.
- [ ] All text is English and comes from the central strings file.
- [ ] Layout works on a tall phone with a notch and on a tablet.
- [ ] Rebirth needs `rebirthBaseRequirement × growth^level` coins earned this run, resets the run, keeps `rebirthLevel`, and survives an app restart.
- [ ] Rebirth 1 gives ×1.15 tap power; rebirth 50 gives ×16; rebirth 100 gives ×93 (31 × 3).
- [ ] All EditMode tests pass.
