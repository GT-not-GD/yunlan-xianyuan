@echo off
chcp 65001 >nul
title YunLan Mod Toggle
setlocal enabledelayedexpansion
echo ============================================
echo    YunLan mod ON/OFF toggle
echo ============================================
rem -- locate game dir: remember path from build.bat first, then the same
rem -- raw if-exist direct checks as build.bat's findnear
set "GAMEDIR="
if exist "%~dp0game_path.txt" set /p GAMEDIR=<"%~dp0game_path.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\guigubahuang.exe" set "GAMEDIR="
if not defined GAMEDIR if exist "%~dp0guigubahuang.exe" set "GAMEDIR=%~dp0"
if not defined GAMEDIR if exist "%~dp0..\guigubahuang.exe" set "GAMEDIR=%~dp0.."
if not defined GAMEDIR if exist "%~dp0..\Tale of Immortal\guigubahuang.exe" set "GAMEDIR=%~dp0..\Tale of Immortal"
if not defined GAMEDIR if exist "%~dp0..\TaleofImmortal\guigubahuang.exe" set "GAMEDIR=%~dp0..\TaleofImmortal"
if not defined GAMEDIR (
    echo [X] Game folder not found.
    echo     Run build.bat successfully once first (it remembers the path),
    echo     then run this script.
    echo.
    pause
    exit /b 1
)
set "MODSDIR=!GAMEDIR!\Mods"
set "DLLNAME=YunLanXianYuan.dll"
set "ON=!MODSDIR!\!DLLNAME!"
set "OFF=!ON!.off"
echo Game dir: !GAMEDIR!
echo.
if exist "!ON!" (
    echo Current state: [ON]   dll is in Mods\, ML will load it
) else if exist "!OFF!" (
    echo Current state: [OFF]  dll renamed to .off, ML will skip it
) else (
    echo [X] Our dll is not in Mods\ - not built yet?
    echo     Run build.bat first.
    echo.
    pause
    exit /b 1
)
echo.
if exist "!ON!" (
    ren "!ON!" "!DLLNAME!.off"
    if exist "!ON!" (
        echo [X] Toggle failed - the game is probably still running
        echo     (dll file is locked). Exit the game, then run this script.
    ) else (
        if exist "!GAMEDIR!\MelonLoader" del /q "!GAMEDIR!\MelonLoader\YunLan_*.txt" 2>nul
        del /q "!MODSDIR!\YunLan_*.txt" 2>nul
        echo [OK] Turned OFF. Effective next launch: console should show 1 Mod (GGBH only).
    )
) else (
    ren "!OFF!" "!DLLNAME!"
    if exist "!OFF!" (
        echo [X] Toggle failed - file is locked, exit the game and retry.
    ) else (
        if exist "!GAMEDIR!\MelonLoader" del /q "!GAMEDIR!\MelonLoader\YunLan_*.txt" 2>nul
        del /q "!MODSDIR!\YunLan_*.txt" 2>nul
        echo [OK] Turned ON. Effective next launch: console should show 2 Mods Loaded.
    )
)
echo.
pause
exit /b 0
