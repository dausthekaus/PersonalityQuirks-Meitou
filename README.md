# Personality Quirks for Meitou

<img src="docs/KenshiPQ1.png" width="288" alt="Personality Quirks for Meitou">

[Download v0.4.0](https://github.com/dausthekaus/PersonalityQuirks-Meitou/releases/download/v0.4.0/PersonalityQuirks-Meitou.zip) · [Release notes](https://github.com/dausthekaus/PersonalityQuirks-Meitou/releases/tag/v0.4.0)

Version 0.4.0 targets MeitouClient 0.59.2 on .NET 11. Extract the folder into Kenshi's mods directory, then enable **PersonalityQuirks-Meitou** in the launcher. No RE_Kenshi installation, INI file or new game is required.

In Meitou Stats, hover over or click **Personality** beside Attributes to see the passive effect and quirk in the detail panel. The right side remains free for Kenshi Origins. Hover over **Personality** in the character panel to see the effects. The Faithful stats screen also shows them below the attributes. English and Spanish follow the game's language.

## Settings

Open **Settings → Mods → PersonalityQuirks-Meitou**. Player stat effects, player panic and NPC panic start enabled. NPC stat effects start disabled. The stat switches control all effects except Panic, including giving and receiving auras. Changes apply within about one simulation second.

## Personality effects

| Personality | Quirk | Effects |
| --- | --- | --- |
| Honorable | Rallying | +15% melee defence and +5% precision shooting. In combat, gives nearby allies +5% melee defence. |
| Traitorous | Dirty Tactics | +10% stealth, capped at 100%. +10% melee damage against an enemy targeting another character. |
| Smart | Methodical | +10% science, −5% labouring and farming. Crafting critical chance ×1.2, capped at 100%. A 5% chance becomes 6% in the roll and preview. Applies after CraftCrit when present. |
| Dumb | Dumb Luck | +10% labouring. Each hostile melee hit has a 5% chance to deal double damage. Cooldown of 90 seconds. |
| Brave | Daring | +10% melee defence and +5% enemy attention. With vanilla Taunt, attention rises to +30%, attack to +10% and total defence bonus to +20%. Only the player controls Taunt. |
| Fearful | Panic | +10% athletics and +5% ranged reload speed. Seriously wounded characters may flee in combat. |
| Warm / Kind | Cheerful | +10% Medic, +5% precision shooting and −5% assassination. Nearby allies gain 5% in labouring, science, engineering, robotics, weapon smithing, armour smithing, crossbow smithing, farming and cooking. |
| Cold / Cruel | Sadistic | +10% melee attack and −5% melee defence. +10% melee damage against enemies below 75% overall health. Health uses the sum of remaining flesh HP across body parts divided by their total maximum HP. |
| Maniacal | Frenzy | +10% melee attack and −10% melee defence. During Frenzy, ignores light flinches, reloads personal crossbows 20% faster and has 20% less friendly-fire avoidance. Heavy stumbles, knockdowns and incoming damage stay unchanged. |

Meitou supplies the saved personality or rolls one from character and faction records. Other tags have no personal effect. Trained levels stay unchanged. Both auras reach 10 metres horizontally, exclude their source and do not stack with another copy. Meitou uses Medic for first aid, doctoring and splinting. No automatic medical or work orders are issued. Damage bonuses scale cut, blunt and pierce before armour and leave bleeding and armour penetration factors unchanged. Dumb Luck also doubles any stun in the blow.

## Personal crossbows

These relative changes apply to the final shot spread and friendly-fire avoidance chance. Less spread means a tighter group. Avoidance is capped at 100%. These adjustments leave turrets, training, bolt damage and reload time unchanged.

| Personality | Shot spread | Friendly-fire avoidance |
| --- | ---: | ---: |
| Traitorous | −10% | −10% |
| Smart | −5% | +5% |
| Dumb | +5% | −5% |
| Brave | +5% | +5% |
| Cold / Cruel | −5% | −5% |

## Timers

Panic checks every 30 seconds at 25% for players and every 10 seconds at one in three for NPCs. Both need blood loss trauma, blood below 40% or an organic head, torso or leg below half health. Characters with severely damaged legs, including a leg below 25%, cannot flee. Panic interrupts the order queue for up to four seconds and has a 60-second cooldown from onset.

Frenzy starts when a conscious character takes damage from a melee hit or projectile. Blocks and fully absorbed hits do not count. It lasts ten seconds. Further hits cannot extend it. The first 20 seconds after it ends are shown as recovery. Once 80 seconds have elapsed since activation, the next damaging hit triggers Frenzy again. Stats displays the current phase.

Timers use simulation time and reset on load. This release targets local play.

## Build and install

Run `./build.sh` with the .NET 11 SDK and Python 3. Set `MeitouDirectory` to the release directory if it differs from `~/.local/share/Meitou/versions/0.59.2`. The checks use the game's mod loader, settings and simulation. The package is `artifacts/PersonalityQuirks-Meitou.zip`. Run `./deploy.sh [mods-directory]` to copy and verify the three runtime files without editing mods.cfg.

Recheck the Harmony targets in Ratings.cs, NativeStats.cs and Methodical.cs and the order delegates in Panic.cs when updating Meitou. To include the sibling CraftCrit build in the loader and preview tests, run `dotnet checks/bin/Release/net11.0/Checks.dll --craftcrit` after building.

For an optional offscreen check with Vulkan, set `KENSHI_PATH` and run `dotnet checks/bin/Release/net11.0/Checks.dll --native --es` from the project folder after building. On Linux include the release directory in `LD_LIBRARY_PATH`. The preview combines the native attributes and detail panels, omitting the skill grid between them.

## Workshop release

Use the [English](docs/Workshop-en.txt) or [Spanish](docs/Workshop-es.txt) description. Upload the contents of `artifacts/PersonalityQuirks-Meitou/` with the DLL, .mod and meitou.json together at the item root. The ZIP is for manual installation. To test an extracted package with the Workshop loader, run `dotnet checks/bin/Release/net11.0/Checks.dll --workshop /path/to/item` with the directory containing the three files.
