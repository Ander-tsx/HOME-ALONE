# HOME ALONE (Unity 6 / URP)

First-person survival game inspired by *Home Alone*: a kid alone in a big snowy house, a black van arrives,
burglars come in waves. Set a few traps, hide, run… or find the hidden weapon (nobody tells you it exists).

## Controls
WASD move · Shift sprint · Ctrl crouch · E interact / hide / open doors · 1-4 select trap · LMB place trap / fire · R reload (or restart after the end screen)

## Run
Open the project with **Unity 6000.6.4f1**, open `Assets/Scenes/Main.unity`, press Play (Unity window must be focused).

## WebGL / GitHub Pages
1. In Unity: **HomeAlone → Build WebGL (Pages)** (output: `Builds/WebGL`, ~needs 4+ GB free disk).
2. Publish: `tools/publish-webgl.sh` (force-pushes `Builds/WebGL` to the `gh-pages` branch).
3. GitHub → Settings → Pages → Source: *Deploy from a branch* → `gh-pages` / `(root)`.

The browser build uses the lightweight "Mobile" quality level automatically (see `PlatformTuning.cs`).
Gzip + JS decompression fallback is enabled because GitHub Pages cannot send `Content-Encoding` headers for Unity's compressed files.

## Credits
See [CREDITS.md](CREDITS.md). Large binaries are stored with Git LFS.
