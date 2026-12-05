# HOME ALONE — Christmas Backrooms (Unity 6 / URP)

Survival horror in first person, in a huge procedurally generated maze (46x46 cells, mostly dark, with blackouts). You are a SWAT operator filmed through your own **body camera** (fisheye lens, REC overlay,
timestamp, noise, torso lag, signal glitches). You are trapped in the Backrooms, decorated for Christmas, and Santas keep coming
in waves (nothing on screen tells you). Shoot them (headshots are lethal), grab the gift-wrapped ammo crates, survive.

## Controls
WASD move · Shift sprint · Ctrl crouch · LMB fire · R reload · F flashlight · E pick up (ammo boxes) · R restarts after the end screen. Reach the green EXIT to win.

## Run
Unity **6000.6.4f1** → open `Assets/Scenes/Backrooms.unity` → Play (the Unity window must be focused).

## Code map
- `Player/BodycamCamera.cs`, `UI/HudOverlay.cs` — body-cam look (lens, chromatic aberration and exposure drift are driven through the PostFX volume).
- `Core/GameManager.cs` — intro → endless waves → lost. `Core/AmmoCrate.cs` — supplies.
- `Enemy/Thief.cs` (generic NavMesh hunter AI), `Enemy/SantaAnimator.cs`, `Combat/SantaBody.cs` — Santa.
- `Combat/PlayerGun.cs`, `Combat/BloodSystem.cs`, `Combat/GunAudio.cs` — MP5, gore, procedural audio (shots, music-box jingle, hum).

## WebGL / GitHub Pages
`HomeAlone → Build WebGL (Pages)` then `tools/publish-webgl.sh` (pushes `Builds/WebGL` to `gh-pages`). Needs ~4 GB free disk.

## Credits
See [CREDITS.md](CREDITS.md). Large binaries use Git LFS.
