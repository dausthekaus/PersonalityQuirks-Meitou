# Personality Quirks for Meitou

Version 0.2.0 targets MeitouClient 0.59.2 on .NET 11. Extract the folder into Kenshi's mods directory, then enable **PersonalityQuirks-Meitou** in the launcher. No RE_Kenshi installation, INI file or new game is required.

In Meitou Stats, hover over or click **Personality** beside Attributes to see the passive effect and quirk in the detail panel. The right side remains free for Kenshi Origins. Hover over **Personality** in the character panel to see the effects. The Faithful stats screen also shows them below the attributes. English and Spanish follow the game's language.

## Settings

Open **Settings → Mods → PersonalityQuirks-Meitou**. Player stat effects, player panic and NPC panic start enabled. NPC stat effects start disabled. Changes apply as the simulation runs, normally within one simulation second.

| Personality | Passive effect |
| --- | --- |
| Honorable | +5% melee defence |
| Traitorous | +10% stealth, capped at 100% |
| Smart | +10% science |
| Dumb | +10% labouring |
| Brave | +10% melee defence |
| Fearful | +10% dodge |
| Warm / Kind | +10% Medic, −5% assassination |
| Cold / Cruel | +5% melee attack |
| Maniacal | +10% melee attack, −10% melee defence |

Other tags have no effect. Meitou supplies the saved personality or rolls it from the character and faction records. Changes to the personality or recruitment update the modifiers. Trained levels stay unchanged. The Medic modifier applies to Meitou's Medic skill wherever the engine uses it, including splinting. The mod never issues first aid orders.

## Panic

Fearful characters in combat have a 25% chance to flee at each eligible check, five simulation seconds apart. Player characters need blood loss trauma, blood below 40% or an organic head, torso or leg below half health. NPCs have no injury requirement.

Panic interrupts the order queue for up to ten simulation seconds. If interrupted, flight can start again during that period. The next roll is at least 25 seconds after the start of the previous panic. Timers belong to the running world and reset on load. This release targets local play.

## Build and install

Run `./build.sh` with the .NET 11 SDK and Python 3. Set `MeitouDirectory` to the release directory if it differs from `~/.local/share/Meitou/versions/0.59.2`. The checks use the game's mod loader, settings and simulation. The package is `artifacts/PersonalityQuirks-Meitou.zip`. Run `./deploy.sh [mods-directory]` to copy and verify the three runtime files without editing mods.cfg.

Recheck the Harmony targets in Ratings.cs and the order delegates in Panic.cs when updating Meitou.

For an optional offscreen check with Vulkan, set `KENSHI_PATH` and run `dotnet checks/bin/Release/net11.0/Checks.dll --native --es` from the project folder after building. On Linux include the release directory in `LD_LIBRARY_PATH`. The preview combines the native attributes and detail panels, omitting the skill grid between them.
