# Changelog

## 0.14.0
- Version update.

## 0.13.0
- Added an arm log of the last 3 items received and sent, and an **AP MENU** button to open the menu during a run.
- Expanded hints: peek at upcoming chest, shop, boss, floor and upgrade checks, with pages.
- Restyled the menu.

## 0.12.0
- Added Item Log, Hints (5 keys each) and Settings pages to the in-game menu.

## 0.11.0
- Added floor and boss checks, filler and trap items, a defeat bosses goal, class mark unlocks and an in-game tracker.
- Requires the matching APWorld and a newly generated seed.

## 0.10.0
- Added optional weapon unlocks (`weapon_unlocks`).

## 0.9.0
- Added Death Link and optional Acolyte and blacksmith upgrade checks.
- Added `max_boosts_per_stat` (default `20`).

## 0.8.0
- Received items are now `+5` boosts to Luck, Evade, Primary Crit or Secondary Crit, stacking for the length of the seed.
- Removed relic locking: all dungeon relics are available from the start, and the `relics_for_goal` option is gone.
- The `checks` client command now lists boost totals instead of unlocked relics.
- Requires APWorld `0.4.0` and a newly generated seed.

## 0.5.0 to 0.7.2
- Added an in-game Archipelago menu with an on-screen keyboard and a connection result screen.
- Added pop-ups for items you send to other players.
- Added a preview in dungeon shops of what a purchase will also send.
- Added a coin multiplier, set under `[Coins]` `Multiplier` in the config (default `3`).

## 0.4.0
- Added dual-hook detection for dungeon chest openings so chest checks (`Chest 1`–`Chest 100`) reliably report across all runs.

## 0.3.0
- Added Ancient Dungeon Client to the Archipelago Launcher for connecting to online (`archipelago.gg`) and local multiworld rooms, tracking check progress, and bridging connection details to the game.
- Added `checks` client command to view sent chest and shop checks and unlocked relic counts.

## 0.2.0
- Replaced home base upgrade checks with persistent in-run checks Chest Openings (default `50`) and In-Run Shop Purchases (`10/30/40` coin pedestals, default `30`).
- Shuffled up to `158` dungeon relics into the Archipelago item pool; locked relics are withheld from runs until received from the multiworld.

## 0.1.0
- Initial prototype build with Archipelago server connection and home base upgrade check hooks.
