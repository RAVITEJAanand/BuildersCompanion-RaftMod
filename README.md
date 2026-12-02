# Builder's Companion

Repair, reinforce and look after your raft.

**Game:** Raft 1.1.01 only · **Loader:** BepInEx 5 (5.4.x, x64)

## Features
Every feature can be used from the settings menu (`Home`), and most also with a hotkey and a `/bc` chat command.

- **Health Scanner** (on): marks every damaged foundation with its health in %, and shows a *Raft Health* panel with the number of hull blocks, damaged blocks, the lowest health, reinforced foundations, and what Repair All / Reinforce All would cost. `End` shows or hides it. You can also mark the foundations that are not reinforced yet.
- **Repair All**: repairs every damaged hull block, worst first. Each repair costs the same as with the Building Hammer: one repair cost per hammer hit the block would need. If you run out of materials it stops and says so.
- **Reinforce All**: reinforces every foundation that isn't reinforced yet, nearest first, for the hammer's reinforce cost. Sharks can't bite reinforced foundations.
- **Shark Alert** (on): the moment a shark bites a foundation you get an on-screen warning with the distance, the direction and the block's health. The block also gets a red marker, and a sound plays.
- **Full Return** (on, 100%): when you remove a building piece with the axe, the game gives back 50% of its cost. This tops it up to the share you choose (50-100%), never more than the piece cost. A full inventory drops the rest at your feet.
- **Look-at Info** (on): look at a chest to see what's inside without opening it, or at a water tank, fuel tank or battery to see how full it is.

Repair and reinforce use the game's own network messages, the same ones the hammer sends.

## Hotkeys
| Key | Action |
|---|---|
| `Home` | Open / close the settings menu |
| `L3 + R3` (controller) | Press both sticks together to open the Konduri Mods picker, then pick Builder's Companion. With no other Konduri mod installed it opens this menu directly. `B` closes the menu |
| `End` | Show / hide the Health Scanner overlay |
| (none) | Repair All. Set `RepairAllKey` in the .cfg file |
| (none) | Reinforce All. Set `ReinforceAllKey` in the .cfg file |

Repair All and Reinforce All have no key by default, so a stray key press can't spend your materials.

**Controller:** `L3 + R3` opens a small "Konduri Mods" picker that lists every Konduri mod you have installed (Sailor's Companion, Inventory Master, Farmer's Companion, Collection QoL, Builder's Companion). Move the cursor with the left stick (or jump with the D-pad) and press `A` to open a mod's menu. `B` or `L3 + R3` closes the picker or the open menu. Inside the menu, Raft's own gamepad cursor moves around, `A` presses buttons and toggles, sliders can be dragged and the right stick scrolls. The picker doesn't open over the inventory, a chest or the pause menu. Raft uses almost every button, so the game may also react to the stick clicks for a moment. You can leave this mod out of the picker with `ControllerMenu` in the .cfg file.

## Chat commands
Press `Enter` to open the chat and type:

| Command | What it does |
|---|---|
| `/bc help` | Lists the commands |
| `/bc status` | Raft health summary and costs |
| `/bc repair` | Repair All |
| `/bc reinforce` | Reinforce All |
| `/bc scan [on/off]` | Health Scanner overlay |
| `/bc info [on/off]` | Look-at Info |
| `/bc alert [on/off]` | Shark Alert |
| `/bc return [on/off/50-100]` | Full Return and its percentage |

These lines are never sent to other players, and the replies are shown only to you.

## Installation
1. Install **BepInEx 5 (x64)** into your Raft folder (`steamapps/common/Raft`). BepInEx 6 cannot load this mod.
2. Extract the release zip into the Raft folder, so the DLL ends up in `BepInEx/plugins/BuildersCompanion/`.
3. Start Raft and press `Home` in game.

To uninstall, delete the `BepInEx/plugins/BuildersCompanion` folder. The mod doesn't store anything in your save: repaired and reinforced blocks are ordinary game blocks, and they stay as they are.

## Works with
- **Sailor's Companion:** its craft-from-storage and free-crafting options apply to Repair All and Reinforce All, just as they do to the hammer. Its *Anti-Shark Raft Damage* option, on by default, stops sharks from biting at all, so Shark Alert has nothing to report while it is on.
- Inventory Master, Farmer's Companion and Collection QoL: no overlap.

## Multiplayer
- Repair All and Reinforce All use the hammer's own network messages, so other players should see the results. As a guest, Reinforce All asks the host, the same way the hammer does.
- Shark Alert and Look-at Info only show things on your own screen.
- Only tested in single player so far, because a second copy of the game wasn't available. Multiplayer is unverified.

## Help and links
- Questions, bug reports and updates: [Konduri Modding Hub on Discord](https://discord.gg/ZuehxqCU7Q). For a bug, post your `BepInEx/LogOutput.log`.
- Nexus Mods: https://www.nexusmods.com/raft/mods/173
- The zip also has a plain-text guide: `BepInEx/plugins/BuildersCompanion/README.txt`.

## Building from source
You need the .NET SDK and Raft with BepInEx 5 installed. Set `RaftDir` in `BuildersCompanion.csproj` to your Raft folder, then run `dotnet build -c Release`; the DLL lands in `bin/Release`. The shared menu, drawing and sound code (RaftModKit) is in the `RaftModKit` folder and is compiled into the same DLL.

## AI disclosure
Code and page text were written with AI assistance (Claude), then designed and tested in game by the author.

## License
MIT
