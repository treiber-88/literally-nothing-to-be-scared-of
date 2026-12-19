# literally-nothing-to-be-scared-of

First-person game set in an endless underground building. Godot 4.8 (.NET) with C#.

## Running it (Windows 10/11, 64-bit)

1. Install the .NET 10 SDK if you don't have it: `winget install Microsoft.DotNet.SDK.10`
2. Double-click `play.bat`. The first run downloads Godot 4.8 (.NET, about 100 MB), compiles the code and imports the assets, then starts the game. Later runs start immediately.

Needs a graphics card with Vulkan support. Built and tested on a GTX 1650.

## Layout

- `play.bat` starts the game, `setup.bat` is the one-time setup it calls, and `rebuild.bat` regenerates all art and sound (needs Python with numpy/scipy/Pillow and Blender 5.2; not needed just to play).
- `game/` is the Godot project. The floor plan is the text grid in `game/scripts/Map.cs`.
- `art/make_textures.py` paints the textures (on top of CC0 scans in `art/textures_cc0/`).
- `art/make_sounds.py` synthesizes every sound.
- `art/build_kit.py` builds every 3D model in Blender (headless) and exports `game/assets/kit.glb`.
- `tools/` holds the Godot download and is not committed.

Controls: WASD move, Shift run, mouse look, F torch, E use, Tab inventory, R read (when holding a book), Esc pause, F11 fullscreen.

## Third-party material

- Godot Engine: MIT licence. A shipped game must include the Godot licence text.
- Source texture scans in `art/textures_cc0/` are from Poly Haven, licensed CC0.
