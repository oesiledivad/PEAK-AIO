# PEAK AIO Mod
An all-in-one mod menu for PEAK: player tweaks, immunities, inventory tools, teleports, lobby control and optional hotkeys, in an in-game ImGui window.

## Requirements
- [BepInEx 5.4.23.3](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3)
- [DearImGuiInjection](https://thunderstore.io/c/peak/p/penswer/DearImGuiInjection/). If you installed ImGui manually before, remove it to avoid conflicts.
- PEAK running on **DirectX 12** (not Vulkan)

## Installation
1. Extract BepInEx into your PEAK folder (Steam > PEAK > Manage > Browse Local Files).
2. Run the game once so BepInEx creates its folders, then close it.
3. Install DearImGuiInjection into `BepInEx/plugins`.
4. Put `PEAK-AIO.dll` into `BepInEx/plugins`.
5. Launch the game with DirectX 12 and press **Insert** to open the menu.

While the menu is open the cursor is free and your character stops moving, so clicks don't reach the game. Press Insert again, or **Escape**, to close it. Both keys can be changed in the Settings tab.

## Features

### Player
- Infinite stamina, freeze afflictions, no weight
- Immunities: keep Petrification, Injury, Hunger, Cold, Heat, Poison, Drowsiness, Spores or Curse at zero, each on its own switch
- Speed, jump and climb multipliers (rock, vine and rope), each with its own slider; switching one off restores the game's value
- No fall damage
- Fly mode with adjustable speed and acceleration
- Teleport to coordinates (with your current position shown), teleport to your ping, and Go back to undo the last teleport
- Revive yourself

### Items
- Searchable item list with icons, filtered as you type
- Give any item to any of your three slots
- Refill a slot's uses, fuel or charge to a chosen percentage

### Lobby
- Player list showing who is you, dead or a bot
- Revive, warp to, bring, or kill a player; revive all, bring all, kill all (with an option to spare yourself)
- Send the Scoutmaster after a player
- Kill buttons ask for a second click to confirm

Moving or killing other players and spawning the Scoutmaster only work for the **host**; those buttons are greyed out with the reason when you're not.

### World
- Luggage within 300 m, sorted by distance and updated as you move
- Warp to or open one luggage, or open all nearby

### Settings
- Optional hotkeys for fly, infinite stamina, freeze afflictions, no weight, speed, jump, no fall damage, teleport to ping, revive me and go back. Hotkeys are off by default, every key starts unassigned, and they only work while the menu is closed. Conflicting keys are flagged.
- Change the key that opens the menu and the extra key that closes it
- Reset the window size and position, or restore every mod setting to its default

The bottom of the window shows the result of your last action, including why it failed (for example, "Only the host can move other players").

All settings are saved in `BepInEx/config/com.onigremlin.peakaio.cfg`.

## Building from source
Requires the .NET SDK (any recent version; the project targets .NET Framework 4.7.2 through reference packages).

1. Create `PEAK-AIO/References/` and copy these DLLs into it:
   - From `PEAK/PEAK_Data/Managed`: `Assembly-CSharp`, `PhotonRealtime`, `PhotonUnityNetworking`, `UnityEngine`, `UnityEngine.CoreModule`, `UnityEngine.AnimationModule`, `UnityEngine.PhysicsModule`, `Unity.InputSystem`, `Zorro.Core.Runtime`
   - From BepInEx `core`: `BepInEx`, `0Harmony`
   - From the DearImGuiInjection plugin folder: `DearImGuiInjection`, `ImGui.NET`, `System.Numerics.Vectors`, `SharpDX`, `SharpDX.Direct3D12`
2. Build:
   ```
   dotnet build PEAK-AIO/PEAK-AIO.csproj -c Release
   ```
3. The plugin is written to `PEAK-AIO/bin/Release/PEAK-AIO.dll`.

## Images
Screenshots from version 1.0.2; the current menu layout differs.

![image](https://i.imgur.com/BdaiB4F.png)
![image](https://i.imgur.com/KOoMNCj.png)
![image](https://i.imgur.com/yY5JnAh.png)

## Credits
- [DearImGuiInjection](https://github.com/xiaoxiao921/DearImGuiInjection): ImGui UI injection
- HarmonyX: runtime patching
- BepInEx: modding framework
- [Penswer](https://github.com/Penswer/Peak-Everything): insight and guidance
- [Luluberlu](https://thunderstore.io/c/peak/p/Luluberlu/): FlyMod example code

## Disclaimer
Provided as-is for personal use. Not affiliated with or endorsed by the developers of PEAK.
