# UCH Smooth Motion 1.1.0

Ultimate Chicken Horse moves the camera, the players and the arrows only in its physics steps, 60 times per second.
On a 144/240 Hz screen the game therefore shows the same picture several frames in a row, so motion looks like 60 FPS
no matter how high your FPS is. This mod draws those objects between their last two physics positions on every
rendered frame, so the motion is as smooth as your frame rate.

- **Gameplay is unchanged.** Positions are moved only for drawing, right before the frame is rendered, and put back
  right after. No game script, hitbox or physics step ever sees a changed value. Nothing with a hitbox is moved.
- **Cost (measured on a very full map):** about 15 µs per frame for camera, players and arrows. Moving blocks are
  optional (experimental): about 0.25 ms per frame with ~660 moving parts.
- **Measured effect at ~250 FPS:** the camera picture moved 60 times per second without the mod and 226-261 times
  per second with it.
- **Trade-off:** what you see is up to one physics step (16.7 ms, about 8 ms on average) behind the true position.
  On a 60 Hz screen there is no benefit, so leave it off there.

## Menu
Press **F11** in game (change the key in the config). Switch smoothing on/off live, choose the camera, players and
arrows separately, and see how many times per second the picture of the camera/player actually moves.
It starts **off**; turn it on in the menu.

**Known issue:** clicks on the menu also reach the game behind it (for example a main-menu button, or placing a held
piece in the build phase). Change settings in the treehouse or during a round, not while placing pieces.

## What is smoothed
- Camera (paused while a mouse-driven cursor is on screen, so the cursor never trails the mouse; can be changed).
- Players: local, online and replay ghosts. Dead bodies stay as they are.
- Arrows and paper airplanes (tennis balls cannot be smoothed safely).
- Moving blocks, rotators and Ferris wheels: **experimental, off by default** (switch on in the menu). Only while
  visible and only in the play phase; held pieces in the build phase are never smoothed.

Teleports (respawn, screen wrap, teleporters, cannons) jump instantly; they are never drawn in between.

## Install / uninstall
BepInEx 5 required. Drop the `UCH Smooth Motion` folder into `BepInEx/plugins/`. Delete the folder to uninstall.
Config: `BepInEx/config/com.nexus.uch.smoothmotion.cfg`.

## Credits
nexus.
