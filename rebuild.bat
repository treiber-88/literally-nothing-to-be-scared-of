@echo off
rem Regenerates textures, sounds and the Blender model kit, then recompiles and reimports.
rem Needs Python 3 with numpy, scipy and Pillow, and Blender 5.2. Not needed just to play.
cd /d "%~dp0"
python art\make_textures.py || exit /b 1
python art\make_sounds.py || exit /b 1
"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --python art\build_kit.py || exit /b 1
call setup.bat
