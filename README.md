# AncientDungeon
Archipelago

**The mod manager's Install button won't work for this mod.** Use Manual Download or the installer, and follow the steps under Installation.

An [Archipelago](https://archipelago.gg) Multiworld Randomizer integration for **Ancient Dungeon VR** (Steam, PC). Chests, shop purchases, floors and bosses can be multiworld checks, and the items you receive include stat boosts that last for the whole seed.

---

## Features

- **Stat Boosts:** Each boost gives `+5` (percentage points) to Luck, Evade, Primary Crit or Secondary Crit. Boosts stack and are reapplied in every run of the seed.
- **Checks:** Progress carries over across runs, so dying does not reset it.
  - Chest openings (default `50`).
  - Purchases from the 10/30/40 coin shop pedestals (default `30`).
  - First clear of each floor (on by default) and boss kills (default `5`). These never hold progression items.
  - Acolyte and blacksmith upgrades (optional). You still get the upgrade you buy.
- **Unlocks (optional):**
  - Weapons: Sword and Knife, Crossbow and Dagger, Flail and Bomb, and Magic Wand. You start with one at random.
  - Class marks: all 17 are locked until received.
- **Filler and Traps:** Coin bags, healing, damage traps and coin-stealing traps.
- **Death Link:** Set in your YAML, and can be switched in the in-game menu.
- **Goals:** Complete runs or defeat bosses.
- **Extra Coins:** Coin pickups are multiplied (default `3`).
- **Shop Preview and Pop-ups:** See what a purchase will also send, and what you send to other players.
- **Ancient Dungeon Client:** Connect and track checks from the Archipelago Launcher.

All relics are available as normal.

---

## In-Game Menu

Use the **Archipelago** button in the main menu to connect. During a run, touch **AP MENU** above your arm map with your other hand.

| Page | What it does |
| :--- | :--- |
| Tracker | Shows your check progress and boosts. |
| Item Log | Last 8 items received and sent. The sent list clears when you restart the game. |
| Hints | Find a locked weapon, class mark or stat boost, or peek at what an upcoming chest, shop purchase, boss, floor or upgrade holds. |
| Settings | Coin multiplier (`1` to `10`), pop-ups on/off, traps on/off. A trap that arrives while traps are off is skipped for good. |

Your arm also shows the last 3 items received and sent, above the map.

**Hint cost:** Each hint costs 5 in-game keys. The Archipelago server also charges its own hint points. To make keys the only cost, the room owner can enter `/option hint_cost 0` in the room's **Server Command** box on archipelago.gg, or set `hint_cost: 0` under `server_options` in `host.yaml` before generating. This affects everyone in the multiworld, so agree on it with your group.

---

## Installation

### Installer

1. Close Ancient Dungeon VR.
2. Download `AncientDungeonAP_Installer.exe` from GitHub Releases.
3. Run it, click **Browse**, select `Ancient_Dungeon.exe` and click **Install**. It also installs BepInEx 6 if needed.
4. Double-click `ancient_dungeon.apworld` (saved in your game folder) to add it to Archipelago (`0.6.4` or later).
5. Start the game. The first launch can take several minutes, so don't close the console window.

Windows may show a warning because the installer isn't code-signed.

### Manual

1. Download **BepInEx 6 Bleeding Edge, Unity IL2CPP, Windows x64** (tested with be.794) from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be). BepInEx 5 will not work.
2. Extract it into the `Ancient Dungeon VR` game folder.
3. Launch the game once, then quit.
4. Copy `AncientDungeonAP.dll` into `Ancient Dungeon VR\BepInEx\plugins`.
5. Double-click `ancient_dungeon.apworld` to install it (Archipelago `0.6.4` or later).

### Uninstall

Delete `winhttp.dll` from the game folder to turn off BepInEx and the mod.

---

## Setup & Usage

> **Note:** Use a **spare save slot** so the randomizer does not affect your main save.

1. **Create your YAML:** In the Archipelago Launcher, run **Generate Template Options**, then copy `Ancient Dungeon.yaml` into your `Players` folder and set your name.
2. **Generate & Host:** Run **Generate**, then host the output on [archipelago.gg](https://archipelago.gg/uploads) or locally with **Host**.
3. **Connect:** Use either the **Archipelago** button in the game's main menu or the **Ancient Dungeon Client** in the Launcher. Enter the room address, port, slot name and password (if any).
4. **Play:** Start a run.

The menu and the Launcher client share one saved connection, so whichever you used last applies.

### Client Commands

- `/checks`: Shows chest checks, shop purchase checks and boost totals, plus your weapons.

---

## YAML Options

| Option | Description | Default |
| :--- | :--- | :---: |
| `chest_checks` | Chest openings that are checks (`10` to `100`). | `50` |
| `shop_checks` | Shop purchases that are checks (`10` to `60`). | `30` |
| `floor_checks` | First floor clears are checks. | on |
| `boss_checks` | Boss kills that are checks. | `5` |
| `acolyte_checks` | Acolyte upgrades are checks. | off |
| `blacksmith_checks` | Blacksmith upgrades are checks. | off |
| `weapon_unlocks` | Weapons must be unlocked by items. | off |
| `mark_unlocks` | Class marks must be unlocked by items. | off |
| `death_link` | Starting Death Link setting. | see template |
| `max_boosts_per_stat` | Most boosts per stat. | `20` |
| `filler_percentage` | Amount of useful filler. | see template |
| `trap_percentage` | Amount of traps. | see template |
| `goal` | `complete_runs` or `defeat_bosses`. | see template |
| `goal_count` | Number of runs or bosses needed. | see template |

---

## Mod Configuration

Edit `BepInEx\config\ancientdungeon.archipelago.cfg` (created on first launch), then restart the game.

| Section | Setting | Description | Default |
| :--- | :--- | :--- | :---: |
| `[Archipelago]` | `Server`, `Slot`, `Password` | Used if no connection has been saved by the menu or client. | `localhost:38281`, `Player1`, empty |
| `[Coins]` | `Multiplier` | How much each coin pickup is multiplied by. | `3` |

---

## Troubleshooting

- **Checks aren't sending:** Make sure the menu or client shows a successful connection. In `BepInEx\LogOutput.log`, look for the `Hooked` lines and `Connected as <SlotName>`.
- **"Old apworld seed":** Install the current `.apworld` and generate a new seed.

---

## Credits & Acknowledgements

- Built for the [Archipelago Multiworld Randomizer](https://archipelago.gg) framework.
- **Ancient Dungeon VR** created by Eric Thullen (ErThu).
