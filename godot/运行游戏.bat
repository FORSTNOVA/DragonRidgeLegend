@echo off
if not exist "%~dp0playtest\DragonRidge.exe" (
    echo First export the game with Tools\Build.ps1 -Export. See README.md.
    exit /b 1
)
cd /d "%~dp0playtest"
start "" "DragonRidge.exe"
