# UCH Smooth Motion 1.4.3

Smooth camera, player and arrow motion for Ultimate Chicken Horse on high refresh rate screens. Requires **BepInEx 5**; Harmony is already included with BepInEx. It changes only the picture; gameplay stays vanilla.

Ultimate Chicken Horse moves the camera, the players and the arrows only in its physics steps, 60 times per second. On a 144/240 Hz screen the game therefore shows the same picture several frames in a row, so motion looks like 60 FPS no matter how high your FPS is. This mod draws those objects between their last two physics positions on every rendered frame, so the motion is as smooth as your frame rate.

## Which version do I need?

| Your setup | Version | Where |
|---|---|---|
| BepInEx 5 without Barnyard | 1.4.3 | This page. Settings in the **F11** menu. |
| Barnyard client ([compuch.gg](https://compuch.gg)) | 1.4.3 | [`barnyard/`](barnyard/README.md). Settings on Barnyard's Mods page. |

Use only one of them. Each needs its own setup: the plain version does not run in the Barnyard client, and the Barnyard version does not load without it. Both use the same smoothing code, start with smoothing on, share one config file and leave gameplay as in vanilla.

## Install

1. Close UCH.
2. Download `UCH-Smooth-Motion-1.4.3.zip` from [Releases](../../releases) and unzip it.
3. Put the `UCH Smooth Motion` folder into `BepInEx/plugins/`.
4. Start UCH. Smoothing is **on**. Press **F11** for the menu.

**Updating from 1.1.0:** your saved settings are kept. 1.1.0 saved smoothing as off unless you switched it on, so if it is still off after the update, press **F11** and switch it on once.

Delete the folder to uninstall. Config: `BepInEx/config/com.nexus.uch.smoothmotion.cfg`.

## Gameplay stays the same

- Positions are moved only for drawing, right before the frame is rendered, and put back right after. No game script, hitbox or physics step ever sees a changed value.
- Nothing with a collider, rigidbody or joint is ever moved, only collider-free visual parts.
- Teleports (respawn, screen wrap, teleporters, cannons) jump instantly; they are never drawn in between.
- If anything unexpected happens, the mod puts everything back and switches itself off (see the BepInEx log).
- Only the supported game build is touched. After a game update the mod logs a warning and stays off until it is updated.
- Online it only changes what you see on your own screen; it sends nothing and other players are not affected.

## What is smoothed

- Camera (paused while a mouse-driven cursor is on screen, so the cursor never trails the mouse; can be changed).
- Players: local, online and replay ghosts. Dead bodies stay as they are.
- Arrows and paper airplanes (tennis balls cannot be smoothed safely).
- Moving blocks, rotators and Ferris wheels: **experimental, off by default**. Only while visible and only in the play phase; held pieces in the build phase are never smoothed.

## Menu and config

Press **F11** in game (the key can be changed in the config). Every switch applies at once and is saved. The menu also shows how many times per second the picture of the camera and your player actually moves, and the mod's cost per frame.

A left click on the menu stays in the menu: the game behind it does not get it. Right clicks and the mouse wheel still reach the game.

| Setting | Default | What it does |
|---|---|---|
| Smooth motion (`Enabled`) | On | The whole mod on or off. |
| Camera | On | Smooths the camera. |
| Players | On | Smooths players: local, online and replay ghosts. |
| Arrows | On | Smooths arrows and other flying projectiles. |
| Moving blocks (experimental) | Off | Smooths moving and rotating blocks and Ferris wheels while visible, in the play phase only. |
| Camera while a cursor is shown | Off | Keeps smoothing the camera while a mouse cursor is on screen. The cursor can trail the pointer by a few pixels. |
| Snap on jump | Off | Draws your own player at its true position in the step where it jumps, so the jump shows at once. |
| `MenuKey` (config only) | F11 | Opens and closes the menu. |

## Cost and trade-off

- **Cost (measured on a very full map):** about 15 µs per frame for camera, players and arrows. Moving blocks: about 0.25 ms per frame with ~660 moving parts.
- **Measured effect at ~250 FPS:** the camera picture moved 60 times per second without the mod and 226-261 times per second with it.
- **Trade-off:** what you see is up to one physics step (16.7 ms, about 8 ms on average) behind the true position. On a 60 Hz screen there is no benefit, so leave it off there.

Works on its own and together with other mods, including [UCH Game Performance](https://github.com/NexusUCH/uch-game-performance).

## Building from source

You need UCH with BepInEx 5 installed. Then in PowerShell:

```powershell
.\build.ps1                 # builds build\UCH Smooth Motion\ (DLL + manifest + README + icon)
.\build.ps1 -Install        # also copies it into BepInEx\plugins\UCH Smooth Motion
```

The script finds the game through Steam; if it does not, pass `-GamePath "D:\Games\Ultimate Chicken Horse"`. The build uses the C# compiler that ships with Windows (.NET Framework 4, C# 5).

- `Source/Plugin.cs`: start-up, game-build check, menu key.
- `Source/Options.cs`: the config file.
- `Source/Interp.cs`: the four player-loop steps (capture after each physics step, apply before rendering, restore after rendering, safety restore at frame start) for camera, players and projectiles.
- `Source/Blocks.cs`: optional moving-block smoothing.
- `Source/Snaps.cs`: read-only hooks that mark teleports so they are never drawn in between.
- `Source/Responsive.cs`: Snap on jump.
- `Source/Menu.cs`: the F11 window. `Source/MenuClicks.cs` keeps clicks on it away from the game.
- `package/`: `manifest.json`, the README and the icon that ship inside the plugin folder.

## Changes

- **1.4.3:** the plain version now has the same smoothing code and settings as the Barnyard version.
  - New: smoothing is on by default for new players.
  - New option "Snap on jump" (off by default).
  - Fixed: a left click on the menu no longer reaches the game behind it.
  - Not part of it: exclusive fullscreen, snapping on input changes and early input. The mod changes the picture only.
- **1.1.0:** new menu look (dark panel, on/off switches, sharp text at any resolution, steadier FPS readout, window stays on screen). Smoothing itself is unchanged.
- **1.0.0:** first release.

## Credits

nexus. MIT License, see [LICENSE](LICENSE).
