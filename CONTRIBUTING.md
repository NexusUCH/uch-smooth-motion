# Contributing

Thanks for helping! A few rules keep this mod safe to use:

- **Render-only.** Values are changed only between LateUpdate and the end of rendering and are restored exactly afterwards. No game script, physics step or network message may ever see a changed value.
- **Never move anything with physics.** Only nodes with no Collider2D, Rigidbody2D or Joint2D anywhere below them may be written (`Interp.PhysicsFree` in `Source/Interp.cs`).
- **Snap, don't smear.** Anything that jumps (respawn, screen wrap, teleporters, cannons, reused projectiles) must invalidate its track (`Source/Snaps.cs`) so it is never drawn in between.
- **Fail safe.** An exception restores everything and switches the mod off. Unknown game builds stay off (`KnownGameMvid` in `Source/Plugin.cs`).
- **Never commit game files** (`Assembly-CSharp.dll`, decompiled code, other DLLs). Only our own source.

## Building

You need UCH with BepInEx 5 installed. Then in PowerShell:

```powershell
.\build.ps1                 # builds build\UCH Smooth Motion\
.\build.ps1 -Install        # also copies it into BepInEx\plugins
```

## Pull requests

Describe what you changed and how you checked it in game: the "picture moves per second" numbers from the F11 menu before and after, and that nothing with a hitbox moved.
