# literally-nothing-to-be-scared-of

First-person game set in an underground prison that only feels endless: two levels, -9 and -10, joined by two staircases. Godot 4.8 (.NET) with C#.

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
Saving: F5 saves to the current slot; the pause screen (Esc) saves to slot 1, 2 or 3. Load from the main menu.
Once you have found a pistol: Q (or 1) draw or holster, left mouse fire, R reload. Ammunition is only what you pick up.

## Two players

One player chooses "Host a two-player game" (new, or from one of their saves); the other chooses "Join a two-player game" and types the host's address, which the host's menu and pause screen show. It uses UDP port 24565. On the same network that is all; over the internet the host has to forward that port on their router and give out their public address. Both players need the same version of the game. Only the host can save.

Each player sees the other, their torch, their pistol, and what they do to doors and pickups. Inventories are separate. The spider, the running figure and the ambient sounds are not shared: each player gets their own.

## Third-party material

- Godot Engine: MIT licence. A shipped game must include the Godot licence text.
- Source texture scans in `art/textures_cc0/` are from Poly Haven, licensed CC0.
