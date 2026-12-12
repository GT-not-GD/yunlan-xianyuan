@echo off
chcp 65001 >nul
title YunLan Mod Toggle
setlocal enabledelayedexpansion
echo ============================================
echo    云岚模组 开/关 切换
echo ============================================
rem -- locate game dir: remember path from build.bat first, then the same
rem -- raw if-exist direct checks (CJK-safe) as build.bat's findnear
set "GAMEDIR="
if exist "%~dp0game_path.txt" set /p GAMEDIR=<"%~dp0game_path.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\guigubahuang.exe" set "GAMEDIR="
if not defined GAMEDIR if exist "%~dp0guigubahuang.exe" set "GAMEDIR=%~dp0"
if not defined GAMEDIR if exist "%~dp0..\guigubahuang.exe" set "GAMEDIR=%~dp0.."
if not defined GAMEDIR if exist "%~dp0..\Tale of Immortal\guigubahuang.exe" set "GAMEDIR=%~dp0..\Tale of Immortal"
if not defined GAMEDIR (
    echo [X] 找不到游戏目录。
    echo     请先双击 build.bat 成功一次（它会记住路径），再运行本脚本。
    echo.
    pause
    exit /b 1
)
set "MODSDIR=!GAMEDIR!\Mods"
set "DLLNAME=YunLanXianYuan.dll"
set "ON=!MODSDIR!\!DLLNAME!"
set "OFF=!ON!.off"
echo 游戏目录: !GAMEDIR!
echo.
if exist "!ON!" (
    echo 当前状态: [开]  dll 在 Mods\ 里，ML 会加载它
) else if exist "!OFF!" (
    echo 当前状态: [关]  dll 已改名 .off，ML 不会加载
) else (
    echo [X] Mods\ 里没有我们的 dll —— 还没构建过？
    echo     请先双击 build.bat。
    echo.
    pause
    exit /b 1
)
echo.
if exist "!ON!" (
    ren "!ON!" "!DLLNAME!.off"
    if exist "!ON!" (
        echo [X] 切换失败 —— 游戏多半还开着（运行中的 dll 被占用）。
        echo     请先退出游戏，再双击本脚本。
    ) else (
        if exist "!GAMEDIR!\MelonLoader" del /q "!GAMEDIR!\MelonLoader\YunLan_*.txt" 2>nul
        del /q "!MODSDIR!\YunLan_*.txt" 2>nul
        echo [OK] 已关闭。下次开游戏生效：黑窗应只显示 1 Mod（GGBH）。
    )
) else (
    ren "!OFF!" "!DLLNAME!"
    if exist "!OFF!" (
        echo [X] 切换失败 —— 文件被占用，退出游戏后重试。
    ) else (
        if exist "!GAMEDIR!\MelonLoader" del /q "!GAMEDIR!\MelonLoader\YunLan_*.txt" 2>nul
        del /q "!MODSDIR!\YunLan_*.txt" 2>nul
        echo [OK] 已开启。下次开游戏生效：黑窗应显示 2 Mods Loaded。
    )
)
echo.
pause
exit /b 0
