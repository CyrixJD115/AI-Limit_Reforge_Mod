# AI Limit Reforge

A MelonLoader mod for **AI Limit** that adds game modes and gameplay tweaks you switch on and off individually, like the module list of Elden Ring Reforged. Everything is set up from a native **Reforge** tab in the game's own Settings menu.

| Module | What it does | Default |
|---|---|---|
| **Always Backstab** | Elden Ring style backstabs: any normal enemy, any time, from behind. Never bosses | off |
| **Blood Moon** | Killed enemies stay dead through rests and deaths until the Blood Moon rises (Breath of the Wild / Tears of the Kingdom), followed by a Blood Moon Night where enemies hit harder | off |
| **Master Mode** | Enemies regenerate health when you leave them alone (Breath of the Wild Master Mode) | off |
| **Death Penalty** | Dying costs extra crystals and max HP until you rest, and brings the Blood Moon closer | off |
| **Hardcore Lives** | A limited number of lives per save; bosses give one back. Out of lives = run over | off |
| **Enemy Randomizer** | Every enemy rolls its own damage and toughness; some are Champions | off |

**Difficulty presets and multipliers** (enemy/player damage, defense, max HP, crystals, fall damage, NG+) are the separate [**AI Limit Difficulty Scaling**](https://github.com/CyrixJD115/AI-Limit_DifficultyScaling_Mod) mod. The two work together: install either or both.

## Requirements

- [MelonLoader](https://melon-loader.com/) 0.7.3+ installed for AI Limit

### Steam Deck / Linux (Proton)

If running on Steam Deck or Linux via Proton, set this launch option in Steam:

```
WINEDLLOVERRIDES="version=n,b" %command%
```

Right-click AI Limit in Steam → Properties → General → Launch Options, paste the command above.

## Installation

1. Download and install MelonLoader for AI Limit if you haven't already
2. Copy `AILimitReforge.dll` into your game's `Mods/` folder
3. Launch the game once. The mod creates its config file:
   ```
   <game>/Mods/AILimitReforge.dll
   <game>/UserData/AILimitReforge.toml   <- created on first launch, the only config file
   <game>/UserData/AILimitReforge.state  <- per-save data (Blood Moon kills, lives), safe to delete
   ```

**Coming from Difficulty Scaling 2.x:** these modules used to be part of it. On its first launch Reforge takes over their settings from `DifficultyScaling.toml` and your Blood Moon kills and Hardcore lives from `DifficultyScaling.state` (renamed to `AILimitReforge.state`). Update Difficulty Scaling to 3.0 as well, which no longer contains them.

## In-Game Menu

Open **Settings** (title screen or pause menu). There is a **Reforge** tab above *Quit Game* (below *Difficulty Scaling* if you have that mod too). It is a native page of the game's menu, so it works with mouse, keyboard and controller like the other tabs.

Clicking it swaps the tab column for the mod's own sections (and a **Back** button to return to the game's tabs). Pick a section to edit its rows:

| Section | Rows |
|---|---|
| Modules | One on/off switch per module |
| Backstab | Always Backstab on/off, Include Elite Enemies, Ignore No-Backstab Flag, Large Enemies (Experimental), Backstab Range, Backstab Angle |
| Blood Moon | Blood Moon on/off, Blood Moon Interval, Blood Moon Night, Night Enemy Damage, Status (fallen enemies, minutes to the next moon), Raise Blood Moon |
| Master Mode | Master Mode on/off, Regen Delay, Regen Speed, Bosses Regenerate |
| Challenge | Death Penalty on/off, Extra Crystal Loss, Max HP Loss per Death, Blood Moon Closer, Hardcore Lives on/off, Lives, Bosses Grant a Life, Status (lives left, max HP lost), Restore Lives |
| Randomizer | Enemy Randomizer on/off, Stat Variation, Champion Chance, Champion Strength, Randomize Bosses |
| General | Notifications, Test Notification, Debug Logging |

- A box under the rows explains whichever row is selected.
- Changes apply **immediately** and are saved to `UserData/AILimitReforge.toml` automatically.
- The game's **Restore to Default Settings** button resets the current section only.
- Messages such as "The Blood Moon rises" use the game's own HUD banner. Turn them off with **General > Notifications**.
- To hide the tab, set `settings_tab = false` under `[ui]` in `AILimitReforge.toml`.

## The Config File

Everything lives in one file, `UserData/AILimitReforge.toml`. The in-game **Settings > Reforge** tab edits the same file, so use whichever you prefer. Hand edits are picked up while the game is running (checked every 2 seconds). See [`AILimitReforge.toml`](AILimitReforge.toml) for the full default file.

```toml
debug = false
notifications = true

[modules]               # switch whole features on or off
always_backstab = false
blood_moon = false
master_mode = false
death_penalty = false
hardcore = false
randomizer = false

[backstab]              # options of each module in its own section
elites = true
any_enemy = true
force_all = false
range = 2.5
angle = 40.0

[blood_moon]
interval_minutes = 60.0
night_minutes = 5.0
night_damage = 0.25

[master_mode]
delay_seconds = 6.0
regen_percent = 0.02
bosses = false

[death_penalty]
crystal_loss = 0.25
max_hp_loss = 0.1
blood_moon_minutes = 5.0

[hardcore]
lives = 3.0
boss_lives = true

[randomizer]
variation = 0.25
champion_chance = 0.1
champion_power = 0.5
bosses = false

[ui]
settings_tab = true
```

## Always Backstab (Elden Ring style)

Formerly the separate **AlwaysBackStab** mod, then part of Difficulty Scaling 2.x. **Delete `AlwaysBackStab.dll`** from `Mods/` if you still have it (this module stays disabled while it is installed).

Get behind a normal enemy and attack: you backstab it, even if it is already fighting you, the way Elden Ring works. The game itself only allows backstabs on enemies that haven't noticed you.

- **Bosses and mini-bosses can never be backstabbed** (the game marks them as Boss / LittleBoss, or as part of a big boss).
- **Include Elite Enemies** (`elites`, on): elite variants count as normal enemies.
- **Ignore No-Backstab Flag** (`any_enemy`, on): also enemies the game never lets you backstab, as long as they have a backstab animation and aren't large.
- **Large Enemies (Experimental)** (`force_all`, off): everything except bosses, including large enemies and enemies without a backstab animation. Animations may look wrong.
- **Backstab Range / Angle**: how close behind the enemy you must stand (metres) and how far off its back (degrees).

## Blood Moon (game mode)

Like Breath of the Wild / Tears of the Kingdom: enemies you kill **stay dead** when you rest at a save point, die or reload the area. After **Blood Moon Interval** minutes of play time (menus and loading screens don't count) the Blood Moon rises with an on-screen message, and every fallen enemy returns at your next rest.

- Bosses aren't affected; the game already keeps them dead. Summoned enemies return with their summoner.
- **Blood Moon Night** (5 min, `night_minutes`): after the moon rises, enemies deal **Night Enemy Damage** (+25%, `night_damage`) extra until it sets. 0 minutes = off.
- **Raise Blood Moon > Raise Now** brings everything back right away; **Status** shows how many enemies are down and the time left.
- Kills are tracked per save slot (and per NG+ cycle) in `UserData/AILimitReforge.state`. The game's own save files are **never modified**: turn the module off or delete that file and every enemy is back.

## Master Mode (regeneration)

Like Breath of the Wild's Master Mode: an enemy that hasn't been hurt for **Regen Delay** seconds heals **Regen Speed** percent of its max HP per second until it is full again. Keep up the pressure. Bosses only regenerate with **Bosses Regenerate** on.

## Death Penalty

Dying hurts more. All three parts can be set to Off on their own:

- **Extra Crystal Loss** (25%): this share of the crystals you carry is lost on death, on top of what the game itself takes.
- **Max HP Loss per Death** (10%): every death lowers your max HP, down to half. **Resting at a save point** restores it (a message says so).
- **Blood Moon Closer** (5 min): with Blood Moon on, every death brings the next Blood Moon this much closer.

## Hardcore Lives

Each save gets **Lives** (3). Every death costs one, and a message tells you how many are left. When the last one goes, the run is over: you're returned to the title screen, and loading that save sends you back again while the module is on.

- **Bosses Grant a Life**: defeating a boss or mini-boss gives one lost life back.
- **Nothing is ever deleted.** To keep playing a finished run, raise **Lives**, turn the module off, or use **Challenge > Restore Lives** in game.
- Deaths are counted the moment you die (quitting from the death screen doesn't undo them), per save slot and NG+ cycle, in `UserData/AILimitReforge.state`.

## Enemy Randomizer

Every enemy rolls its own **damage** (how hard it hits you) and **toughness** (how much damage it takes to bring down), up to **Stat Variation** (±25%) either way. **Champion Chance** (10%) of enemies become Champions with **Champion Strength** (+50%) more of both, announced with a message the first time you trade blows. Enemies roll again when they respawn (rest, death, area change). Bosses only roll with **Randomize Bosses**, and never become Champions.

## Changelog

**v1.0.0**
- First release. Always Backstab, Blood Moon and Master Mode move here from Difficulty Scaling 2.0, with their settings and save data taken over automatically.
- New **Blood Moon Night**: enemies hit harder for a few minutes after the Blood Moon rises.
- New **Death Penalty** module: extra crystal loss, max HP loss until you rest, deaths bring the Blood Moon closer.
- New **Hardcore Lives** module: limited lives per save, bosses restore one, the run ends when they're gone (nothing is deleted).
- New **Enemy Randomizer** module: per-enemy damage and toughness, Champions.
- Works side by side with Difficulty Scaling 3.0: both tabs share the Settings column, and both mods' damage changes stack on the same hit.

## Debug Logging

Toggle **Debug Logging** in Reforge > General, or set `debug = true` in `AILimitReforge.toml`, for verbose logging in the MelonLoader console.

The mod also writes `UserData/AILimitReforge.log` every launch (hooks installed, errors with full stack traces). Attach it to bug reports.

## Building

`dotnet build -c Release` in `AILimitReforge/`, or `python3 release.py` for a release zip in `../Release/`. The mod compiles against the Il2Cpp interop assemblies MelonLoader generates on first launch (`<game>/MelonLoader/Il2CppAssemblies`); override the paths with `-p:GameDir=...` / `-p:InteropDir=...`. Reverse-engineering helpers (`tools/`) live in the Difficulty Scaling repository.
