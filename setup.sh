#!/bin/bash
# One-time setup on macOS after downloading the project: fetches the Godot engine, compiles the
# game code and imports the assets. Needs the .NET 10 SDK and an internet connection.
set -e
cd "$(dirname "$0")"

case "$(uname -m)" in
    arm64) ARCH=arm64 ;;
    *) ARCH=x86_64 ;;
esac
GODOT="tools/Godot_mono.app/Contents/MacOS/Godot"

# the installer from Microsoft and Homebrew do not always put dotnet on the path of a double-clicked script
export PATH="$PATH:/usr/local/share/dotnet:/opt/homebrew/bin:/usr/local/bin:$HOME/.dotnet"
if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
    echo "The .NET 10 SDK is required. Install it with:"
    echo "    brew install --cask dotnet-sdk"
    echo "or from https://dotnet.microsoft.com/download/dotnet/10.0 and then run this again."
    exit 1
fi

if [ ! -x "$GODOT" ]; then
    echo "Downloading Godot 4.8 .NET, about 100 MB..."
    mkdir -p tools
    curl -L --fail -o tools/godot.zip "https://github.com/godotengine/godot/releases/download/4.8-stable/Godot_v4.8-stable_mono_macos.$ARCH.zip"
    rm -rf tools/Godot_mono.app
    ditto -x -k tools/godot.zip tools
    rm tools/godot.zip
fi

echo "Compiling game code..."
dotnet build game/Nothing.csproj -v q -nologo

echo "Importing assets, this takes a minute the first time..."
"$GODOT" --headless --path game --import >/dev/null 2>&1 || true
if [ ! -d game/.godot/imported ]; then
    echo "Asset import failed."
    exit 1
fi
echo "Setup complete. Run play.command to start."
