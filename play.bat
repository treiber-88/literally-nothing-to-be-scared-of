@echo off
rem Starts the game. The first run sets everything up (see setup.bat).
cd /d "%~dp0"
if not exist "tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" goto setup
if not exist "game\.godot\mono\temp\bin\Debug\Nothing.dll" goto setup
if not exist "game\.godot\imported" goto setup
goto run
:setup
call setup.bat
if errorlevel 1 (
    pause
    exit /b 1
)
:run
start "" "tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path game
