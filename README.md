# literally-nothing-to-be-scared-of

First-person game set in an underground prison that only feels endless: levels -9, -10, (past the lasers) -11, -12 under its flooded cistern, the laboratory on -13, -14 under that, -15, -16, -17 at the bottom of a long slide, -18, -19 over a second cistern, -20, -21, -22, -23, -24, and the beginning of -25, joined by staircases and, once it has power, an elevator. Godot 4.8 (.NET) with C#.

## Running it (Windows 10/11, 64-bit)

1. Install the .NET 10 SDK if you don't have it: `winget install Microsoft.DotNet.SDK.10`
2. Double-click `play.bat`. The first run downloads Godot 4.8 (.NET, about 100 MB), compiles the code and imports the assets, then starts the game. Later runs start immediately.

Needs a graphics card with Vulkan support. Built and tested on a GTX 1650.

## Running it (macOS, Apple silicon or Intel)

1. Install the .NET 10 SDK if you don't have it: `brew install --cask dotnet-sdk`, or the installer from https://dotnet.microsoft.com/download/dotnet/10.0
2. Double-click `play.command`. As on Windows, the first run downloads Godot 4.8 (.NET), compiles the code and imports the assets, then starts the game. If macOS will not open it because it was downloaded, right-click it and choose Open, or run `bash play.command` in Terminal from the project folder.

The macOS scripts were written on Windows and have not been run on a Mac.

## Layout

- `play.bat` starts the game, `setup.bat` is the one-time setup it calls (`play.command` and `setup.sh` are the same two for macOS), and `rebuild.bat` regenerates all art and sound (needs Python with numpy/scipy/Pillow and Blender 5.2; not needed just to play).
- `game/` is the Godot project. The floor plan is the text grid in `game/scripts/Map.cs`.
- `art/make_textures.py` paints the textures (on top of CC0 scans in `art/textures_cc0/`).
- `art/make_sounds.py` synthesizes every sound, and the title music that plays once when the game is opened.
- `art/build_kit.py` builds every 3D model in Blender (headless) and exports `game/assets/kit.glb`.
- `tools/` holds the Godot download and is not committed.

Controls: WASD move, Shift run, mouse look, F torch, E use, Tab inventory, M map, R read (when holding a book), Esc pause, F11 fullscreen.
In the inventory: H takes the chosen thing into your hand, G drops it at your feet, T throws it where you are looking. With something in your hand you walk and aim as usual; a click or T throws it, G puts it down, and the next one of the same kind comes to hand. Drawing the pistol puts it away. Whatever you put down stays there until someone picks it up.
The map (M) only shows what you have seen. Page Up / Page Down switch between levels.
Saving: F5 saves to the current slot; the pause screen (Esc) saves to slot 1, 2 or 3. Load from the main menu.
Once you have found a pistol: Q draw or holster, left mouse fire, R reload. 1 takes up the pistol and 2 the rifle; the rifle has its own rounds, and one of them does what four pistol rounds do. Ammunition is only what you pick up.
There is a third level, -11. The stair down to it is on -10, behind a row of lasers. Somewhere on -10 is a breaker box; coloured cables run from it along the ceilings to everything it feeds. Work out which ones reach the lasers.
There are guns on some of the ceilings. They shoot at whoever they can see. Three pistol rounds destroy one; so does a lump of concrete, thrown at it. If you are shot too many times you wake up at the start of the level you were on (the foot of the stair you came down by), still carrying everything. Left alone, you recover.
Level -12 is entered by the gallery round a flooded cistern. The water leaves by one of five lines on the valve wall up on -9 (the small room by the east stair); only one valve opens at a time, and one of the others fills the cistern again. A book on the gallery says which. Something on three legs stands in the cistern and shoots a great deal harder than the ceiling guns. The door at the bottom leads to the rest of -12: more ammunition, many more guns.

Level -13 is the laboratory the prison was built round: containment rooms, observation, records, and the office of Jack Petrov, the last man down here. The books on this level say what was kept and what got out. The stair to -14 is behind a door with a keypad: two windows of two figures each. Click the keys or type, Enter to try it, E to step back. An arrow on the armoury wall of -12 points at where the code is written down.

Level -14 has a laboratory that was burned and then shot up, an armoury with a rifle and the one magazine of twenty rounds there is for it, a study, and a flooded plant room. The hall to the way out is on fire. The sprinklers over it are worked from three wheels in the plant room, and a book on this level says how; set them wrong again and the hall relights. The door to -15 stands open at the end of a long hall until you see it. After that it wants a number, which is in the open book on the desk in the study.

Level -15 is where it stops making sense. The first hall is very long; half way along it somebody is punched out of one doorway and into another, and the door he came out of shuts. It says DO NOT ENTER, and its number is written on the wall beside it. The man behind it shoots anyone who is slower than he is. The book on his desk has an address in it: L opens it in your browser. Past the hall are more ceiling guns and a white room with pictures on the walls, a second rifle, ammunition for both guns, and the record of a court sitting. None of that is needed to get anywhere.

The way down to -16 is along the hall west of the white room, behind a door with no pad and no handle. A computer in the recess beside it holds the door shut with a C# file: E to use it, type to change the file, F5 to ask the door, F8 to put the file back as it was, Esc to step back. The door opens when the file says it is not locked. A book in the white room, "C# Code", explains enough of the language to do it.
Tin bombs can be picked up, held (H) and thrown. They go off where they land: one destroys a ceiling gun, two the tripod, and they hurt you if you are close.
Bottom left of the screen: a life bar, and the rounds in the pistol and spare.

Level -16 starts with a hall that another hall crosses. The first time you come near the crossing, people at both ends of the other hall are shooting at each other across it; when you get there both ends are empty and there are holes in the ceiling. There are guns on most of the ceilings, a second tripod in the long room on the east side (smaller, to fit under a ceiling; the same music), and a good deal more ammunition than on any level above. The last door wants a number. The writing by it says across + down = code, and two walls on the level have rows of small lights with one of those words beside each.

Behind that door is the slide: a steel trough that winds round a column for seventeen turns and sixty-eight metres. You get on by walking onto it and you get off at the bottom, on -17. On the way down somebody shoots at you several times and misses, and in five rooms that open off the shaft there are dark figures fighting who do not look round.

Off the main hall of -17 are two rooms and a hall. The computer room is lined with desks and monitors, and on its far wall is a big screen with a camera on the entrance of every level from -1 to -25; most of them have no signal. The elevator room has no door on the main hall. The way to it is a hall north, a guard room, a second hall, a big room with a third tripod at the far end of it, a third hall and a last small room: twelve ceiling guns and the tripod, with columns to stand behind and ammunition and bombs left along the way. The elevator room holds the elevator, which stops at every level from -9 to -18. On each of those levels the way in to it is behind a barred gate with an electric lock, and neither the gates nor the car have power: the supply box on the wall of the elevator room has been pulled apart. It is a 480 volt three-phase supply, five wires and five terminals. Look in the box with **E**; click a wire and then a terminal (or **1**-**5** for a wire, **6 7 8 9 0** for a terminal, **X** to let it hang), and **Space** throws the disconnect. Wrong wiring trips, runs the motor backwards, or worse, and the box says which; wires moved while the disconnect is closed are live. *On Electricity*, on a desk in the computer room, says what each wire is and how to read what the box does, but not where each one goes. With power the gates open on every level and the car can be called and ridden, down to -18.

Every desk in the computer room of -17 is a numbered workstation that can be sat at with **E**. Number 02 has been left signed in, and it sends the travelling barriers: **1** for the one on -18, **2** for the one on -20. The others want a password.

-18 has more rooms, more ceiling guns and more ammunition. The way down is behind a door at the east end of a long hall, and across the hall in front of that door are five beams on a carriage that hangs from rails. Sent from desk 02, the carriage runs the length of the hall, turns and comes back; the door can be reached only while it is away, and from desk 02 that is just possible at a run. There is a release button on the stair side of the door, so nobody is shut in below.

-19 is where the turrets that walk are: a smaller tripod head on two legs. Three of them go up and down a length of hall each. They go to what they hear (a shot, a door opened or shut, something thrown, somebody running, if it is not too far off), they follow and fire at what they see until it is out of sight, and they cannot open doors. The stair down is at the bottom of a cistern. A hand wheel in the plant room drains it, and a fourth walker is standing under the water.

-20 has four walkers, two tripods, each in a long room of its own, and three ceiling guns. Its way down is behind a second travelling barrier, and at the speed the barriers are set to nobody can send it from -17 and be at the door in time. On a table behind the first tripod is a book, *Who Sits Where*, with a plan of the computer room, the passwords, and which desk is the laser backend. That desk opens `lasers.cruc`, a short file in CRUC (the plant's own code) that the carriages go by; **F5** saves it and restarts the service, **F8** puts it back. One line of it, `StopAtEnd=false`, has to be made `StopAtEnd=true`: a barrier that is sent then stops at the far end of its hall instead of coming back.

-21 and -22 each have four walkers, a tripod in a long room and six ceiling guns; -23 has eight walkers, and more for the rifle than any level above it. A walker takes six pistol rounds, or three from the rifle.

On -21 the door to the stair down is held shut by current. In the control room is a machine running CRUC (Contemplative Recognisable Usable Code) and, on the wall beside it, the box it speaks for: 60 amperes in, and four lines out, to the stair door, to the beams across the way to the armoury, and to the locks of two stores with nothing in them worth having. A line holds while it is fed 10 or more. `cruc.cs` says what each line gets; **F5** saves it. The box will not close on a file that loses current or invents it, and no line carries more than it is rated for, so the stair door's current has to be sent somewhere else.

On -22 there are three more walkers and three more ceiling guns on the way round to a door marked EMPLOYEES ONLY (NO EXCEPTIONS). A black laptop is on a ledge beside it. Its file has the line `MustBeEmployee=true`; change it to `false`, **F5**, and the door swings open for anyone and for anything, and every horn on the level goes off. **F9** unplugs the laptop and takes it. A minute after that first door opens, twelve walkers arrive, and the horns go on sounding while they are out. A minute later the horns stop, the twelve walk back the way they came, and they are not sent for again. If the door has been told to check again by then (the laptop still talks to the last door it was plugged in beside: look at it in the inventory and press **R**) they stand outside it. If not, they come in. A door that is not checking can be pushed shut by hand (**E**), but it is not locked: it opens again for the first walker to come up to it. Each of the three doors has a second ledge on its far side that talks to the same door, so the laptop can be carried through, plugged in there and the door told to check again. Two more doors work the same way: put the laptop on the ledge marked for it, open, go through, shut. The last leads to the stair to -23. On the walls: `MustBeEmployee=true=safe`.

On -23 there is a fourth such door, with a skull and crossbones stencilled on it over the words EMPLOYEES ONLY, and a ledge in the hall beside it for the laptop brought down from -22. Its file, `EmployeesOnly_4.cs`, has been told one thing more than the other three, and changing `MustBeEmployee` alone does not open it. Behind it, standing switched off in a frame on the far wall, is the laboratory's assistant: the dark figure that has been running across the far end of the halls all the way down. It is a robot the shape of a tall person, with a gun. It wakes when it sees someone through the open door, and from then on it runs, stops, raises its arm, fires three rounds and runs again, and it does not leave its room. Thirty pistol rounds destroy it, or four from the rifle; its head counts double. While it works it holds the lock on the door at the far side of its room, which is the only way to the stair down to -24. Once it is scrap the figure is not seen in the halls again.

On -24 there are ten walkers, eleven ceiling guns, and more ammunition than on any level above it. The way on is at the far end of a test hall seven metres high, and three full-size tripods stand in the hall. They can be shot like any other tripod, but nobody lasts long enough in front of three of them to do it. Up a short stair at the west end of the hall is a small control room, a metre and a half above the hall's floor, whose windows look down its length at all three; neither the tripods nor anybody else can see or shoot through the glass. Under the hall's ceiling hangs a grid of beams on two rails. In the control room `power.cs` (CRUC, the same scheme as on -21: 60 amperes in, 60 out, nothing over its rating) gives the grid's button 5 amperes, and the button wants 15; `grid.cs` says how many centimetres above the floor the grid stops when the button sends it down. The heights are painted up the walls of the hall. Stopped anywhere across the heads of the tripods, the beams set them smoking, then burning, and after eight seconds they burst, one after another. The grid burns whoever it is brought down on, too, and its beams go out if its fans are starved. A third machine shows where the grid is and what the button is getting.

Level -25 is the last. It begins in a room of seventeen desks, with a table in front of its door and a book on the table, "Eight Doors", which says how the level works. Beyond the door is a hall with eight doors. Doors 1, 3, 5 and 7 each ask a file, which is edited at the machine on the shelf beside the door (there is one on each side). Doors 2, 4, 6 and 8 work only while their box feeds them: four wires to four screws, as written on the wall opposite, and a bullet through the box stops the door as it stands. A door that works opens for anything near it. From the first step into the hall something is on its way: two minutes to arrive, forty seconds through a door whose file says no, a minute through a dead door that is shut, and no time at all through one that works. Past the eighth door there are five minutes to give the elevator its current at the desk in the last room. Eleven walkers patrol the level. Nothing on -25 is saved, and dying there begins the level again.

The pause screen on -23 and -25 offers R (twice) to begin the level again.

## Achievements

The list is in `game/scripts/Achievements.cs`, taken from `steam achievments.md`. Earning one shows a card at the top right, and "Achievements" on the title screen lists them all. They belong to the player and not to a saved game, and are kept in `achievements.json` in the game's user folder. Each has an id of the form `ACH_...`, to be used as its API name on Steam, and everything that earns one goes through `Achievements.Unlock()`, which is the one place Steam will have to be told.

## Two players

One player chooses "Host a two-player game" (new, or from one of their saves); the other chooses "Join a two-player game" and types the host's address, which the host's menu and pause screen show. It uses UDP port 24565. On the same network that is all; over the internet the host has to forward that port on their router and give out their public address. Both players need the same version of the game. Only the host can save.

The Multiplayer menu has a box for your name. The others see it over your head when you are near, and beside what you write. Enter, while playing, opens the message board: type a line and press Enter to put it up for everybody; Enter on an empty line, or Esc, goes back to the game. New lines also show for a few seconds in the top left corner. Somebody who joins late is given what was already on the board.

Hold V to talk. The others hear you from the direction you are in, as loud wherever you are in the building. The Multiplayer menu has a "Microphone" row that steps through the microphones the computer has (the built-in one, or one plugged in); "Default" is whichever Windows is using. The microphone is open only during a multiplayer game, and is sent only while V is held. Windows has to allow desktop apps to use the microphone (Settings, Privacy, Microphone).

Each player sees the other, their torch, their pistol, and what they do to doors and pickups. Things put down or thrown, turrets destroyed, the breaker box, and the valves and water level are shared too. You can shoot each other. Inventories are separate. The spider, the running figure and the ambient sounds are not shared: each player gets their own.

## Third-party material

- `art/textures_cc0/ramesh.jpg` is the owner's own photograph (the framed picture on -25). The goggles in it carry a maker's logo: worth a look before the game is sold.
- Godot Engine: MIT licence. A shipped game must include the Godot licence text.
- Source texture scans in `art/textures_cc0/` are from Poly Haven, licensed CC0.
