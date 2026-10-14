@echo off
chcp 65001 >nul
title 龙脊传说 - Dragon Ridge Legend
cd /d "%~dp0"
echo.
echo   ⚔  龙脊传说  ⚔
echo   一个少年，一把剑，一段成为英雄的旅程
echo.
echo   正在启动...
echo.
node launch.js
pause
