#!/bin/bash
# Starts the game on macOS. The first run sets everything up (see setup.sh).
cd "$(dirname "$0")"
GODOT="tools/Godot_mono.app/Contents/MacOS/Godot"
if [ ! -x "$GODOT" ] || [ ! -f game/.godot/mono/temp/bin/Debug/Nothing.dll ] || [ ! -d game/.godot/imported ]; then
    if ! bash setup.sh; then
        read -n 1 -s -r -p "Press any key to close."
        exit 1
    fi
fi
"$GODOT" --path game >/dev/null 2>&1 &
