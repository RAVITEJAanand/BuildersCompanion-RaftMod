============================================================
  BUILDER'S COMPANION  v{VERSION}
  A Raft mod by KONDURI (RAVITEJAanand)
============================================================

Game:    Raft 1.1.01 (Steam)
Loader:  BepInEx 5.4.23 (x64). BepInEx 6 cannot load this mod.


WHAT IT DOES
------------
Repair, reinforce and look after your raft.

- Health Scanner: every damaged foundation gets its health in %,
  and a Raft Health panel shows hull blocks, damaged blocks, the
  lowest health, reinforced foundations and what a full repair
  would cost.
- Repair All: repairs every damaged hull block, worst first, at
  the Building Hammer's own cost (one repair cost per hammer hit).
- Reinforce All: reinforces every foundation that isn't
  reinforced yet, nearest first (1 metal ingot + 2 nails each).
  Sharks can't bite reinforced foundations.
- Shark Alert: when a shark bites a foundation you get a warning
  with distance, direction and the block's health, a red marker
  on the block and a sound.
- Full Return: the game gives back 50% when you remove a piece
  with the axe. This tops it up to 50-100% (your choice), never
  more than the piece cost.
- Look-at Info: look at a chest to see what's inside without
  opening it, or at a tank or battery to see how full it is.


KEYS AND BUTTONS
----------------
Keyboard
  Home ............ open / close the settings menu
  End ............. show / hide the Health Scanner
  (no key) ........ Repair All and Reinforce All are buttons in the
                    menu, so a stray key press can't spend your
                    materials. You can set keys in the .cfg file.

Controller (Xbox / XInput)
  L3 + R3 ......... press both sticks together: opens the
                    "Konduri Mods" picker, pick Builder's Companion
  A ............... press a button in the menu
  B ............... close the menu

Chat commands (press Enter, type, press Enter)
  /bc help ........ list the commands
  /bc status ...... raft health summary and costs
  /bc repair ...... Repair All
  /bc reinforce ... Reinforce All
  /bc scan on|off . Health Scanner
  /bc info on|off . Look-at Info
  /bc alert on|off  Shark Alert
  /bc return 50-100 Full Return percentage (or on|off)
  These lines are never sent to other players.


HOW TO INSTALL
--------------
1. Install BepInEx 5 (x64) into your Raft folder
   (Steam > Raft > Manage > Browse local files):
   https://github.com/BepInEx/BepInEx/releases
   Extract BepInEx_win_x64_5.4.23.x.zip next to Raft.exe and
   start Raft once, so BepInEx creates its folders.
2. Extract this zip into the same Raft folder. The mod ends up in
   BepInEx/plugins/BuildersCompanion/
3. Start Raft through Steam, load a world and press Home.

Uninstall: delete the folder BepInEx/plugins/BuildersCompanion.
The mod stores nothing in your save.
Settings:  BepInEx/config/com.antigravity.builderscompanion.cfg


IF IT DOESN'T WORK
------------------
- Check that BepInEx/LogOutput.log exists. If it doesn't,
  BepInEx is not installed correctly (step 1).
- Still stuck? Post your BepInEx/LogOutput.log on Discord or on
  the Nexus page.
- Multiplayer has not been tested yet (single player is tested).


LINKS
-----
Nexus Mods:  https://www.nexusmods.com/raft/mods/173
GitHub:      https://github.com/RAVITEJAanand/BuildersCompanion-RaftMod
Discord:     https://discord.gg/ZuehxqCU7Q
             Konduri Modding Hub: help, bug reports and updates

Other Konduri mods (all share the L3 + R3 controller picker):
  Sailor's Companion .. https://www.nexusmods.com/raft/mods/155
  Inventory Master .... https://www.nexusmods.com/raft/mods/156
  Farmer's Companion .. https://www.nexusmods.com/raft/mods/157
  Collection QoL ...... https://www.nexusmods.com/raft/mods/158


CREDITS
-------
Author:   KONDURI (RAVITEJAanand)
          GitHub: RAVITEJAanand   Nexus: RAVITEJA143
          Discord: K.RAVITEJA
Made with AI help: the code and texts were written with AI
assistance (Claude), then designed and tested in game by the
author.
License:  MIT, free to use and share.
