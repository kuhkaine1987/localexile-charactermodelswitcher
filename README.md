# Character Model Switcher

Switch your character's in-game model, animations, fitted equipment/MTX rig, wrist FX, class voice lines/sounds, and player clones/mirages to any of the seven playable classes while preserving your character's real gameplay class identity (server stats, passive tree `0x0033`, ascendancy, descendancy, base attributes, and gem/item requirements).

## Features

- Swap visually to any playable class (`marauder`, `witch`, `scion`, `ranger`, `duelist`, `shadow`, `templar`) or restore `default`.
- Full equipment/MTX `*SMFiles` mesh fitting, wrist FX, `.ao`/`.act` animations, server animation contact/release timing, class voice lines/sounds, and player clones/mirages follow the chosen visual class.
- Hot-swaps via same-instance reload at your exact position (preserving instance state, portals, monsters, loot, and hideout ownership).
- Saved **per character** on the server in `data/mods/charactermodelswitcher/characters.json` and synced automatically on login/character switch.
- Pure managed IL-only dual-side mod (`"rawAccess": false`, zero native memory hooks, zero unsafe code).
- Graceful fallback on vanilla clients without LECE (`/model` chat command works server-only).

## Compatibility

- **LocalExile:** `0.10.0-beta` (requires `GameEvents.PlayerVisualClassRow` from [LocalExile/LocalExile#2732](https://github.com/LocalExile/LocalExile/pull/2732), merged on `main`).
- **Client (optional, recommended):** [LocalExile-ClientExtender (LECE)](https://github.com/LocalExile/LocalExile-ClientExtender) `>= 1.7.0 < 2.0.0` on Path of Exile `3.29.3c` and `3.29.3d` for the **Pause Menu → Mods** dropdown.

## Installation

### Via Waypoint
1. Add this repository as a custom mod source in Waypoint (`https://github.com/kuhkaine1987/localexile-charactermodelswitcher`), or pick **Character Model Switcher** once indexed in Community Discovery.
2. Install **Character Model Switcher** and restart Gateway (or launch via Waypoint).

### Manual Release ZIP
Download `charactermodelswitcher-1.0.0.zip` from [Releases](https://github.com/kuhkaine1987/localexile-charactermodelswitcher/releases) and extract:
- `charactermodelswitcher.dll`, `mod.json`, `settings.json`, `icon.png` → `Mods/Binaries/charactermodelswitcher/`
- `charactermodelswitcher.Client.dll`, `mod.json`, `settings.json`, `icon.png` → `Client/Mods/charactermodelswitcher/` (if using LECE)

## Controls & Commands

- **Pause Menu → Mods → Character Model Switcher** (LECE) — select a model from the **Character Model** dropdown.
- `/model` or `/model status` — Show real class, active visual model, and available models.
- `/model list` — List all selectable models and aliases.
- `/model <class>` — Switch to `marauder`, `witch`, `scion`, `ranger`, `duelist`, `shadow`, or `templar`.
- `/model default` (or `/model reset`) — Restore your character's own class model.

## Settings

| Setting | Type | Default | Description |
|---|---|---|---|
| `model` | `choice` | `default` | Visual character model, animations, and fitted equipment/MTX rig for the active character (`default`, `marauder`, `witch`, `scion`, `ranger`, `duelist`, `shadow`, `templar`). |

## Building from Source

- **Server half:** `mods/charactermodelswitcher/Server/CharacterModelSwitcher.csproj` (IL-only, `<Precompile>false</Precompile>`).
- **Client half:** `mods/charactermodelswitcher/Client/CharacterModelSwitcher.Client.csproj` (resolves `LocalExile.Client.Sdk` via `NativeModsRoot`, `ClientSdkFeed`, or `Client/nativemods-host/LocalExile.Client.Sdk.dll`).
