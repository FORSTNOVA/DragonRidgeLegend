@echo off
cd /d "%~dp0"
if not defined GODOT4_MONO_DIR (
    echo Set GODOT4_MONO_DIR to the Godot 4.8 .NET directory. See README.md.
    exit /b 1
)
if not exist "%GODOT4_MONO_DIR%\Godot_v4.8-stable_mono_win64.exe" (
    echo Cannot find the Godot 4.8 .NET editor under "%GODOT4_MONO_DIR%".
    exit /b 1
)
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
start "" "%GODOT4_MONO_DIR%\Godot_v4.8-stable_mono_win64.exe" --editor --path . --language en
