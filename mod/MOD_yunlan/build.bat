@echo off
setlocal enabledelayedexpansion
title YunLan MOD Build
echo ============================================
echo    YunLan MOD build  (MOD_yunlan)
echo    Chinese-path friendly / no chcp / no rsp
echo ============================================

rem ---------- 1. locate game dir ----------
set "GAMEDIR="
if exist "%~dp0game_path.txt" set /p GAMEDIR=<"%~dp0game_path.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\guigubahuang.exe" set "GAMEDIR="
set "PF86=%ProgramFiles(x86)%"
set "PFX=%ProgramFiles%"
if not defined GAMEDIR for %%S in ("!PF86!\Steam\steamapps\common\*" "!PFX!\Steam\steamapps\common\*" "C:\Steam\steamapps\common\*" "D:\Steam\steamapps\common\*" "E:\Steam\steamapps\common\*") do call :trydir "%%~fS"
if not defined GAMEDIR for %%R in (C D E F G) do call :tryroot "%%R:\"
if not defined GAMEDIR (
    echo [INFO] game folder not auto-detected.
    echo        Paste the folder that contains guigubahuang.exe, then press Enter:
    set /p GAMEDIR=^>
)
if not defined GAMEDIR goto :fail_dir
if not exist "!GAMEDIR!\guigubahuang.exe" goto :fail_dir
echo [OK] game dir: !GAMEDIR!
> "%~dp0game_path.txt" echo !GAMEDIR!

rem ---------- 2. locate C# compiler ----------
set "CSC="
for /d %%V in ("!PF86!\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PFX!\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PF86!\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PFX!\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined CSC (
    echo [ERROR] no C# compiler found.
    echo         Install VS 2022 Build Tools, or use the in-game mod editor project instead.
    pause
    exit /b 1
)
echo [OK] compiler: !CSC!

rem ---------- 3. build argument list directly (no rsp file: Unicode argv = Chinese-safe) ----------
set "ML=!GAMEDIR!\MelonLoader"
set "ILOUT=!ML!\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\cpp2il_out"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "!ILOUT!\Assembly-CSharp.dll" (
    echo [ERROR] missing cpp2il_out\Assembly-CSharp.dll
    echo         Run the game once fully first (MelonLoader generates it), then rerun this script.
    pause
    exit /b 1
)
if exist "%~dp0build.rsp" del /q "%~dp0build.rsp"
set "ARGS=/nologo /target:library /optimize+"
set "ARGS=!ARGS! /r:"!FW!\mscorlib.dll""
set "ARGS=!ARGS! /r:"!FW!\System.dll""
set "ARGS=!ARGS! /r:"!FW!\System.Core.dll""
set "ARGS=!ARGS! /r:"!FW!\Microsoft.CSharp.dll""
set "MISSING="
call :addreq "Assembly-CSharp.dll"
call :addreq "MelonLoader.dll"
call :addreq "0Harmony.dll"
call :addreq "UnityEngine.dll"
call :addreq "UnityEngine.CoreModule.dll"
call :addreq "UnityEngine.UI.dll"
call :addreq "Il2Cppmscorlib.dll"
call :addreq "Il2CppSystem.dll"
call :addreq "UnhollowerRuntimeLib.dll"
call :addopt "Il2CppSystem.Core.dll"
call :addopt "Il2CppNewtonsoft.Json.dll"
call :addopt "Newtonsoft.Json.dll"
call :addopt "UnhollowerBaseLib.dll"
call :addopt "DOTween.dll"
call :addopt "Assembly-CSharp-firstpass.dll"
if defined MISSING (
    echo [ERROR] missing required references:%MISSING%
    echo         Make sure the game folder is complete and MelonLoader ran at least once.
    pause
    exit /b 1
)
set "ARGS=!ARGS! "%~dp0ModMain.cs""
set "ARGS=!ARGS! "%~dp0AssemblyInfo.cs""

rem ---------- 4. compile ----------
echo [..] compiling...
"!CSC!" !ARGS!
if errorlevel 1 (
    echo [ERROR] compile failed - see the messages above.
    pause
    exit /b 1
)
if not exist "%~dp0MOD_yunlan.dll" (
    echo [ERROR] MOD_yunlan.dll was not produced.
    pause
    exit /b 1
)

rem ---------- 5. deploy to Mods ----------
set "MODSDIR=!GAMEDIR!\Mods"
if not exist "!MODSDIR!" mkdir "!MODSDIR!"
copy /y "%~dp0MOD_yunlan.dll" "!MODSDIR!\" >nul
if errorlevel 1 (
    echo [ERROR] copy to Mods failed.
    pause
    exit /b 1
)
echo ============================================
echo [DONE] MOD_yunlan.dll deployed: !MODSDIR!
echo Verify in game: see README.md (3 checks)
echo   - mod list: yunlan pipeline test v1.0.0.0
echo   - in-game bottom-right tip on entering world
echo   - console lines tagged with the mod prefix
echo      (add --melonloader.showconsole to the game shortcut)
echo ============================================
pause
exit /b 0

rem ========== subroutines ==========
:trydir
if not defined GAMEDIR if exist "%~1\guigubahuang.exe" set "GAMEDIR=%~1"
exit /b 0

:tryroot
if not defined GAMEDIR if exist "%~1guigubahuang.exe" set "GAMEDIR=%~1"
if not defined GAMEDIR for /d %%D in ("%~1*") do call :tryd1 "%%~fD\"
exit /b 0

:tryd1
if not defined GAMEDIR if exist "%~1guigubahuang.exe" set "GAMEDIR=%~1"
exit /b 0

:setcsc
if not defined CSC if exist "%~1" set "CSC=%~1"
exit /b 0

:finddll
set "FOUND="
if exist "!ILOUT!\%~1" set "FOUND=!ILOUT!\%~1"
if not defined FOUND if exist "!ML!\%~1" set "FOUND=!ML!\%~1"
if not defined FOUND if exist "!ML!\Dependencies\%~1" set "FOUND=!ML!\Dependencies\%~1"
if not defined FOUND if exist "!GAMEDIR!\%~1" set "FOUND=!GAMEDIR!\%~1"
if not defined FOUND for /f "delims=" %%F in ('dir /b /s /a-d "!GAMEDIR!\%~1" 2^>nul') do if not defined FOUND set "FOUND=%%F"
exit /b 0

:addreq
call :finddll "%~1"
if defined FOUND (set "ARGS=!ARGS! /r:""!FOUND!""") else set "MISSING=!MISSING! %~1"
exit /b 0

:addopt
call :finddll "%~1"
if defined FOUND (set "ARGS=!ARGS! /r:"!FOUND!"")
exit /b 0

:fail_dir
echo [ERROR] guigubahuang.exe not found in that folder.
pause
exit /b 1
