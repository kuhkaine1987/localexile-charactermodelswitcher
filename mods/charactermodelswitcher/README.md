# Character Model Switcher

Switch your character's in-game model, animations, fitted equipment/MTX rig, and class voice lines/sounds to any of the seven playable classes while keeping your character's actual gameplay class identity (server stats, passive tree `0x0033`, ascendancy, descendancy, base attributes, and gem/item requirements).

## Requirements

- LocalExile server with the `GameEvents.PlayerVisualClassRow` hook (`LocalExile/LocalExile#2732`, merged on `main`).
- **Optional:** LocalExile Client Extender (LECE) `>=1.7.0 <2.0.0` for the in-game **Pause Menu → Mods** dropdown. Without LECE, the `/model` chat command works as a server-only fallback.

## Usage

### Chat Command
- `/model` or `/model status` — Show your character's real class, active visual model, and available models.
- `/model list` — List all selectable models and aliases.
- `/model <class>` — Switch to `marauder`, `witch`, `scion`, `ranger`, `duelist`, `shadow`, or `templar`.
- `/model default` (or `/model reset`) — Restore your character's own class model.

### Pause Menu → Mods (LECE)
- Open **Pause Menu → Mods → Character Model Switcher** and pick a model from the **Character Model** dropdown.
- Settings are saved **per character** on the server in `data/mods/charactermodelswitcher/characters.json` and automatically synced to the dropdown when you log in or switch characters.

## Behavior Notes

- **Hot-Swap:** Switching models reloads your current instance at your exact position (preserving instance state, portals, monsters, loot, and hideout ownership) so the client binds both `ObjectType` and `PlayerClass` (`PlayerObject.ClassIndex`), fitting all equipped gear/MTX `*SMFiles` meshes, wrist FX, and class voice lines/sounds immediately.
- **Passive Tree & Ascendancy:** `S→C 0x0033 CharacterPassives` always carries your real class byte (`PackedClass`), so your real passive tree start node, allocated passives, and ascendancy allocations remain intact. (The mod intentionally does not send live `0x02bc PlayerClassUpdate` packets when toggling the Passive Tree panel, because PoE's `OnClassChanged` handler automatically reopens the Passive Tree.)
- **Animations & Clones:** Rig (`.ao`), animations (`.act`), server animation contact/release timing, class voice lines/sounds (including Nessa's Brine King intro), and player clones/mirages (Mirage Archer, Blink/Mirror Arrow clones, General's Cry / Mirage Warriors) all follow the selected visual class.
- **Town Morph MTX Precedence:** Town morph microtransactions (Goblin Shaman, Skeleton, Lunar Set, Wuzhiqi) take precedence inside towns, hideouts, and the Rogue Harbour. Removing the morph or leaving town restores your selected character model.
- **Dead / Transitioning:** Changes made while dead or leaving an area are saved and take effect on respawn or in the next area.
