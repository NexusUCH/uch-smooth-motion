# UCH Smooth Motion 1.4.3

Smooth camera, player and arrow motion for Ultimate Chicken Horse on high refresh rate screens. For **BepInEx 5** without the Barnyard client.

Vanilla moves the camera, the players and the arrows only in its physics steps, 60 times per second. On a 144 or 240 Hz screen it therefore shows the same picture several frames in a row. This mod draws those objects between their last two physics positions on every frame.

- **Gameplay stays vanilla.** Positions are moved only for drawing, right before the frame is drawn, and put back right after. Nothing with a hitbox is moved.
- **Cost (measured on a very full level):** about 15 µs per frame for camera, players and arrows. Moving blocks: about 0.25 ms per frame with ~660 moving parts.
- **Trade-off:** what you see is up to one physics step (about 17 ms) behind the true position. On a 60 Hz screen there is nothing to gain, so switch it off there.

## Install

Put the `UCH Smooth Motion` folder into `BepInEx/plugins/`. Smoothing is **on**. Delete the folder to uninstall.

**Updating from 1.1.0:** your saved settings are kept. 1.1.0 saved smoothing as off unless you switched it on, so if it is still off after the update, press **F11** and switch it on once.

## Menu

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

Config file: `BepInEx/config/com.nexus.uch.smoothmotion.cfg`.

After a game update the mod stays off until it is updated for the new version.

## Credits

nexus. MIT License. Source: https://github.com/NexusUCH/uch-smooth-motion
