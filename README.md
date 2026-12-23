# UCH Smooth Motion 1.1.0

Smooth camera, player and arrow motion for Ultimate Chicken Horse on high refresh rate screens. Requires **BepInEx 5**; Harmony is already included with BepInEx. Render-only: gameplay is unchanged.

Ultimate Chicken Horse moves the camera, the players and the arrows only in its physics steps, 60 times per second. On a 144/240 Hz screen the game therefore shows the same picture several frames in a row, so motion looks like 60 FPS no matter how high your FPS is. This mod draws those objects between their last two physics positions on every rendered frame, so the motion is as smooth as your frame rate.

## Which version do I need?

| Your setup | Version | Where |
|---|---|---|
| BepInEx 5 without Barnyard | 1.1.0 | This page. Menu with **F11**, smoothing starts off. |
| Barnyard client ([compuch.gg](https://compuch.gg)) | 1.4.3 | [`barnyard/`](barnyard/README.md). Settings on Barnyard's Mods page, smoothing starts on. |

Use only one of them. Each needs its own setup: the plain version does not run in the Barnyard client, and the Barnyard version does not load without it. Both smooth the camera, players and arrows and leave gameplay as in vanilla.

## Install

1. Close UCH.
2. Download `UCH-Smooth-Motion-1.1.0.zip` from [Releases](../../releases) and unzip it.
3. Put the `UCH Smooth Motion` folder into `BepInEx/plugins/`.
4. Start UCH and press **F11**. Smoothing starts **off**; switch it on in the menu.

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

Press **F11** in game. Every switch applies immediately (no restart) and is saved to the config. The menu also shows how many times per second the picture of the camera and your player actually moves, and the mod's cost per frame.

**Known issue:** clicks on the menu also reach the game behind it (for example a main-menu button, or placing a held piece in the build phase). Change settings in the treehouse or during a round, not while placing pieces.

| Section / key | Default | What it does |
|---|---|---|
| General / Enabled | Off | Smooth motion on/off. |
| General / MenuKey | F11 | Opens/closes the menu. |
| Targets / Camera | On | Smooth the camera. |
| Targets / Characters | On | Smooth players (local, online and replay ghosts). |
| Targets / Projectiles | On | Smooth arrows and other flying projectiles. |
| Targets / MovingBlocks | Off | Experimental: smooth moving/rotating blocks and Ferris wheels while visible (play phase only). |
| Behaviour / CameraWhileMouseCursor | Off | Keep smoothing the camera while a mouse cursor is shown (the cursor can trail the mouse pointer by a few pixels). |

## Cost and trade-off

- **Cost (measured on a very full map):** about 15 µs per frame for camera, players and arrows. Moving blocks: about 0.25 ms per frame with ~660 moving parts.
- **Measured effect at ~250 FPS:** the camera picture moved 60 times per second without the mod and 226-261 times per second with it.
- **Trade-off:** what you see is up to one physics step (16.7 ms, about 8 ms on average) behind the true position. On a 60 Hz screen there is no benefit, so leave it off there.

Works on its own and together with other mods, including [UCH Game Performance](https://github.com/NexusUCH/uch-game-performance).

## Building from source

You need UCH with BepInEx 5 installed. Then in PowerShell:

```powershell
.\build.ps1                 # builds build\UCH Smooth Motion\ (DLL + manifest + README)
.\build.ps1 -Install        # also copies it into BepInEx\plugins\UCH Smooth Motion
```

Pass `-GamePath "D:\Games\Ultimate Chicken Horse"` if the game is not in the default Steam folder. The build uses the C# compiler that ships with Windows (.NET Framework 4, C# 5).

- `Source/Plugin.cs`: config, game-build check, menu key.
- `Source/Interp.cs`: the four player-loop steps (capture after each physics step, apply before rendering, restore after rendering, safety restore at frame start) for camera, players and projectiles.
- `Source/Blocks.cs`: optional moving-block smoothing.
- `Source/Snaps.cs`: read-only hooks that mark teleports so they are never drawn in between.
- `Source/Menu.cs`: the F11 window.
- `package/`: `manifest.json` and the README that ship inside the plugin folder.

## Changes

- **1.1.0:** new menu look (dark panel, on/off switches, sharp text at any resolution, steadier FPS readout, window stays on screen). Smoothing itself is unchanged.
- **1.0.0:** first release.

## Credits

nexus. MIT License, see [LICENSE](LICENSE).
