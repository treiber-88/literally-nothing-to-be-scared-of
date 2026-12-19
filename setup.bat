@echo off
rem One-time setup after downloading the project: fetches the Godot engine, compiles the
rem game code and imports the assets. Needs the .NET 10 SDK and an internet connection.
setlocal
cd /d "%~dp0"
set "GODOT_DIR=tools\Godot_v4.8-stable_mono_win64"

dotnet --list-sdks 2>nul | findstr /b "10." >nul
if errorlevel 1 (
    echo The .NET 10 SDK is required. Install it with:
    echo     winget install Microsoft.DotNet.SDK.10
    echo then run this again.
    exit /b 1
)

if not exist "%GODOT_DIR%\Godot_v4.8-stable_mono_win64.exe" (
    echo Downloading Godot 4.8 .NET, about 100 MB...
    if not exist tools mkdir tools
    curl.exe -L --fail -o tools\godot.zip https://github.com/godotengine/godot/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip || exit /b 1
    tar.exe -xf tools\godot.zip -C tools || exit /b 1
    del tools\godot.zip
)

echo Compiling game code...
dotnet build game\Nothing.csproj -v q -nologo || exit /b 1

echo Importing assets, this takes a minute the first time...
"%GODOT_DIR%\Godot_v4.8-stable_mono_win64_console.exe" --headless --path game --import >nul 2>nul
if not exist game\.godot\imported (
    echo Asset import failed.
    exit /b 1
)
echo Setup complete. Run play.bat to start.
