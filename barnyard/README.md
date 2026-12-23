# UCH Smooth Motion 1.4.3 for Barnyard

Smooth camera, player and arrow motion for Ultimate Chicken Horse on high refresh rate screens. This is the version for the **Barnyard client** ([compuch.gg](https://compuch.gg)). It is built on Barnyard's mod framework and does not load without it. For BepInEx without Barnyard, use the plain version in the [root of this repository](../README.md).

Vanilla moves the camera, the players and the arrows only in its physics steps, 60 times per second. On a 144 or 240 Hz screen it therefore shows the same picture several frames in a row. This mod draws those objects between their last two physics positions on every frame.

## Install

1. Install the Barnyard client, 1.0.3 or newer.
2. Put `UCHSmoothMotion.dll` into `Ultimate Chicken Horse\BepInEx\plugins\mods\UCH Smooth Motion\`.
3. Start the game. Smooth motion is **on**.

To change something, open Barnyard's window with **Shift+C** and pick this mod, or use the Mods tile on a tablet. Every switch applies without a restart.

If the config file of the plain version is still there, its settings are kept. If smoothing was off there, it stays off.

While a build is not on Barnyard's approved list, its badge says "Casual only" and Barnyard switches it off in competitive matches.

## Settings

| Setting | Default | What it does |
|---|---|---|
| Smooth motion | On | The whole mod on or off. |
| Camera | On | Smooths the camera. |
| Players | On | Smooths players: local, online and replay ghosts. |
| Arrows | On | Smooths arrows and other flying projectiles. |
| Moving blocks (experimental) | Off | Smooths moving and rotating blocks and Ferris wheels while visible, in the play phase only. |
| Camera while a cursor is shown | Off | Keeps smoothing the camera while a mouse cursor is on screen. The cursor can trail the pointer by a few pixels. |
| Snap on jump | Off | Draws your own player at its true position in the step where it jumps. |

The config file is `BepInEx/config/com.nexus.uch.smoothmotion.cfg`.

## What it changes and what it does not

It changes the picture on your own screen, nothing else. In Barnyard's terms it is declared `Scope.Local`, `Effect.Cosmetic`, `MatchPolicy.Allowed`.

- Positions are written after all game scripts and physics, right before the frame is drawn, and put back right after it.
- Only visual parts without a collider, rigidbody or joint are moved. Hitboxes stay where vanilla has them.
- It does not read or change input, game speed, the FPS limit, VSync or the display mode. It smooths every frame the game draws, so it follows your FPS.
- Teleports (respawn, screen wrap, teleporters, cannons) jump at once. They are never drawn in between.
- It sends nothing online, and other players do not need it.
- After a game update it stays off until it is updated for the new version.

**Trade-off:** what you see can be up to one physics step (about 17 ms) behind the true position. On a 60 Hz screen there is nothing to gain, so switch it off there.

## For reviewers

- **Frame loop:** the mod adds four steps to Unity's player loop at start-up: remember the poses after each physics step, move the visuals before drawing, put them back after drawing, and a safety restore at the start of the frame. The steps stay in the loop while the mod is off and return at once. Barnyard's scan does not look at the player loop, so this is stated here.
- **Patches:** all go through `Feature.Patch` and only read game state. They tell the mod that something jumped or teleported. See `Source/Snaps.cs` and `Source/Responsive.cs`.
- **Side effect 1:** "became visible" sounds and the clean-up of one debris sprite depend on what the camera sees, so they can happen slightly earlier or later than in vanilla.
- **Side effect 2:** with the flipped camera modifier *and* "Camera while a cursor is shown" on, the cursor may be off by a tiny amount while the camera zooms. This comes from reading the code and has not been tested.

## Build

You need Windows, the game, and the Barnyard client installed in it. In PowerShell:

```powershell
.\build.ps1
```

The result is `build\UCH Smooth Motion\UCHSmoothMotion.dll`. The script finds the game through Steam. If it does not, or if Barnyard is not installed in that folder:

```powershell
.\build.ps1 -GamePath "D:\Games\Ultimate Chicken Horse" -CompUchPath "D:\Downloads\CompUCH.dll"
```

It uses the C# compiler that ships with Windows (.NET Framework 4, C# 5). Two builds of the same source have different hashes, because the compiler stamps each one.

`tests\run-tests.ps1` checks the "Snap on jump" logic against small stand-in classes. It needs neither the game nor Barnyard.

| File | What is in it |
|---|---|
| `Source/Plugin.cs` | Registration, settings, game version check |
| `Source/Interp.cs` | The four frame loop steps for camera, players and arrows |
| `Source/Blocks.cs` | Moving blocks (experimental) |
| `Source/Snaps.cs` | Hooks that mark teleports |
| `Source/Responsive.cs` | Snap on jump |

## Licence

MIT, see [LICENSE](../LICENSE). Author: nexus.
