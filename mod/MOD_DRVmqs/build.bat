@echo off
rem ===== wrapper: run inner script in a persistent cmd so the window
rem ===== NEVER closes by itself (even if the inner script dies)
if /i "%~1"=="--inner" goto :inner
cmd /k ""%~f0" --inner"
exit /b 0

:inner
setlocal enabledelayedexpansion
title Mod Build MOD_DRVmqs
set "LOG=%~dp0build_log.txt"
>>"%LOG%" echo ========== build start %date% %time% ==========
echo ============================================
echo    Mod build  (MOD_DRVmqs, editor-free)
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
rem trim quotes, spaces and trailing backslash from input
set "GAMEDIR=!GAMEDIR:"=!"
for /f "delims=" %%X in ("!GAMEDIR!") do set "GAMEDIR=%%X"
if "!GAMEDIR:~-1!"=="\" set "GAMEDIR=!GAMEDIR:~0,-1!"
>>"%LOG%" echo [step1] GAMEDIR=[!GAMEDIR!]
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
>>"%LOG%" echo [step2] CSC=[!CSC!]
if not defined CSC (
    echo [ERROR] no C# compiler found.
    echo         Install VS 2022 Build Tools, then rerun this script.
    >>"%LOG%" echo [FAIL] no compiler
    pause
    exit /b 1
)
>>"%LOG%" echo [step2b] compiler ok
echo [OK] compiler: !CSC!

rem ---------- 3. references ----------
set "ML=!GAMEDIR!\MelonLoader"
set "ILOUT=!ML!\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\cpp2il_out"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if exist "!ILOUT!\Assembly-CSharp.dll" goto :ilout_ok
echo [ERROR] missing cpp2il_out\Assembly-CSharp.dll
echo         Run the game once fully first, then rerun this script.
>>"%LOG%" echo [FAIL] missing !ILOUT!\Assembly-CSharp.dll
pause
exit /b 1
:ilout_ok
>>"%LOG%" echo [step3] ILOUT ok=[!ILOUT!]
if exist "%~dp0build.rsp" del /q "%~dp0build.rsp"
set "DLLDIR=%~dp0dll"
if not exist "!DLLDIR!" mkdir "!DLLDIR!"
if not exist "%~dp0bin\Release" mkdir "%~dp0bin\Release"
set "ARGS=/nologo /target:library /optimize+"
set "ARGS=!ARGS! /out:"%~dp0bin\Release\MOD_oeEtAh.dll""
set "ARGS=!ARGS! /r:"!FW!\mscorlib.dll""
set "ARGS=!ARGS! /r:"!FW!\System.dll""
set "ARGS=!ARGS! /r:"!FW!\System.Core.dll""
set "ARGS=!ARGS! /r:"!FW!\Microsoft.CSharp.dll""
set "MISSING="
>>"%LOG%" echo [step3a] resolving references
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
>>"%LOG%" echo [step4] MISSING=[!MISSING!]
if defined MISSING (
    echo [ERROR] missing required references:%MISSING%
    echo         Make sure the game folder is complete and MelonLoader ran at least once.
    >>"%LOG%" echo [FAIL] missing refs
    pause
    exit /b 1
)
set "ARGS=!ARGS! "%~dp0ModMain.cs""
set "ARGS=!ARGS! "%~dp0AssemblyInfo.cs""
>>"%LOG%" echo [step4b] args ready

rem ---------- 4. compile (sources live next to this script) ----------
echo [..] compiling...
>>"%LOG%" echo [step5] compiling...
"!CSC!" !ARGS! >>"%LOG%" 2>&1
if errorlevel 1 (
    echo [ERROR] compile failed - see build_log.txt for details.
    >>"%LOG%" echo [FAIL] compile errorlevel
    pause
    exit /b 1
)
if not exist "%~dp0bin\Release\MOD_oeEtAh.dll" (
    echo [ERROR] MOD_oeEtAh.dll was not produced.
    >>"%LOG%" echo [FAIL] dll not produced
    pause
    exit /b 1
)
>>"%LOG%" echo [step5b] built ok

rem ---------- 5. package into ModExportData (no editor needed) ----------
rem    v6 = soft-sweet-waste mimic: same cache, same dll name, no xml
rem    Mod_DRVmqs\
rem      ModExportData.cache     <- borrowed from 2815019297 soft mod (known-good id)
rem      ModCode\dll\MOD_oeEtAh.dll <- single dll; name matches that cache's identity
set "EXPROOT=!GAMEDIR!\ModExportData"
set "EXP=!EXPROOT!\Mod_DRVmqs"
if not exist "!EXPROOT!" mkdir "!EXPROOT!"
if not exist "!EXP!\ModCode\dll" mkdir "!EXP!\ModCode\dll"
rem clean stale dlls from previous builds so only the fresh one ships
if exist "!EXP!\ModCode\dll" del /q "!EXP!\ModCode\dll\*" 2>nul
rem remove probe files from previous runs so next run's probes are fresh
if exist "!GAMEDIR!\MelonLoader\YunLan_TypeCreated.txt" del /q "!GAMEDIR!\MelonLoader\YunLan_TypeCreated.txt" 2>nul
if exist "!GAMEDIR!\MelonLoader\YunLan_Init_Probe.txt" del /q "!GAMEDIR!\MelonLoader\YunLan_Init_Probe.txt" 2>nul
copy /y "%~dp0bin\Release\MOD_oeEtAh.dll" "!EXP!\ModCode\dll\MOD_oeEtAh.dll" >nul
if errorlevel 1 (
    echo [ERROR] copy dll into ModExportData failed.
    >>"%LOG%" echo [FAIL] copy dll
    pause
    exit /b 1
)
rem v6: cache must be refreshed every build (template now = soft-sweet's cache)
copy /y "%~dp0template\ModExportData.cache" "!EXP!\ModExportData.cache" >nul
echo built v6 %DATE% %TIME%>"!EXP!\package_stamp.txt"
>>"%LOG%" echo [step6] packaged=!EXP!
echo [OK] package ready: !EXP!
echo      - ModExportData.cache (borrowed soft-sweet id)
echo      - ModCode\dll\MOD_oeEtAh.dll
if exist "!EXPROOT!" for /d %%X in ("!EXPROOT!\*") do >>"%LOG%" echo [exp] %%~nxX

echo ============================================
echo [DONE] mod package ready  (version v6, soft-sweet mimic)
echo Prove the build is fresh: Mod_DRVmqs\package_stamp.txt must exist
echo with today's date and "built v6". If missing, package step did not run.
echo IMPORTANT: move folder "2815019297 soft" OUT of ModExportData first
echo            (our cache now = its cache; duplicate id confuses the list).
echo            Move it back after the test.
echo.
echo Next: start the game, check OUR row (detail panel shows Mod_DRVmqs),
echo tick it, enter world map, walk 2 steps, then quit and check probes:
echo   YunLan_TypeCreated / YunLan_Init_Probe / YunLan_Move_Event / YunLan_GridEvent
echo in MelonLoader\ AND in Mod_DRVmqs\ModCode\dll\ (either place counts).
echo If all missing: screenshot the black MelonLoader console window.
echo ============================================
>>"%LOG%" echo [DONE] packaged ok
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
if not defined FOUND if exist "!GAMEDIR!\Managed\%~1" set "FOUND=!GAMEDIR!\Managed\%~1"
if not defined FOUND if exist "!GAMEDIR!\%~1" set "FOUND=!GAMEDIR!\%~1"
if not defined FOUND for /f "delims=" %%F in ('dir /b /s /a-d "!GAMEDIR!\%~1" 2^>nul') do if not defined FOUND set "FOUND=%%F"
exit /b 0

:addreq
call :finddll "%~1"
if defined FOUND (
    set "ARGS=!ARGS! /r:"!FOUND!""
    if not exist "!DLLDIR!\%~1" copy /y "!FOUND!" "!DLLDIR!\" >nul
    >>"%LOG%" echo [ref] %~1 FOUND=[!FOUND!]
) else (
    set "MISSING=!MISSING! %~1"
    >>"%LOG%" echo [ref] %~1 MISSING
)
exit /b 0

:addopt
call :finddll "%~1"
if defined FOUND (
    set "ARGS=!ARGS! /r:"!FOUND!""
    if not exist "!DLLDIR!\%~1" copy /y "!FOUND!" "!DLLDIR!\" >nul
    >>"%LOG%" echo [opt] %~1 FOUND=[!FOUND!]
) else (
    >>"%LOG%" echo [opt] %~1 skip
)
exit /b 0

:fail_dir
echo [ERROR] guigubahuang.exe not found in that folder.
echo         You entered: [!GAMEDIR!]
>>"%LOG%" echo [FAIL] bad GAMEDIR=[!GAMEDIR!]
pause
exit /b 1
