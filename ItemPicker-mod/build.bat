@echo off
rem ===== wrapper: run inner script in a persistent cmd so the window
rem ===== NEVER closes by itself (even if the inner script dies)
if /i "%~1"=="--inner" goto :inner
rem -- launcher (StartBuild.bat) sets YUNLAN_NO_WRAPPER=1: run in THIS window
if defined YUNLAN_NO_WRAPPER goto :inner
cmd /k ""%~f0" --inner"
exit /b 0

:inner
setlocal enabledelayedexpansion
chcp 65001 >nul
title ItemPicker Mod Build v1.3.0
set "LOG=%~dp0build_log.txt"
>>"%LOG%" echo ========== build start %date% %time% ==========
echo ============================================
echo    ItemPicker mod build  v1.3.0  (ModExportData package mode)
echo ============================================

rem ---------- 1. locate game dir ----------
set "GAMEDIR="
if exist "%~dp0game_path.txt" set /p GAMEDIR=<"%~dp0game_path.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\guigubahuang.exe" set "GAMEDIR="
rem search near this script first: script dir, then ancestor dirs (each scanned
rem recursively for guigubahuang.exe) -- put this bat anywhere near the game
if not defined GAMEDIR call :findnear "%~dp0"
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
rem -- normalize to a clean absolute path (resolves ".." segments: the
rem -- "ItemPicker\..\TaleofImmortal" form broke for /r candidate logging)
for %%I in ("!GAMEDIR!") do set "GAMEDIR=%%~fI"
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
set "ARGS=!ARGS! /out:"%~dp0bin\Release\ItemPicker.dll""
set "ARGS=!ARGS! /r:"!FW!\mscorlib.dll""
set "ARGS=!ARGS! /r:"!FW!\System.dll""
set "ARGS=!ARGS! /r:"!FW!\System.Core.dll""
set "ARGS=!ARGS! /r:"!FW!\Microsoft.CSharp.dll""
set "MISSING="
>>"%LOG%" echo [step3a] resolving references
call :addreq "Assembly-CSharp.dll"
call :addreq "MelonLoader.dll"
call :addreq "0Harmony.dll"
rem -- UnityEngine.dll(UI) facade refs previously caused
rem -- MissingMethodException(Debug.Log): keep only UnityEngine.CoreModule.dll
rem -- (real implementation); logging now uses MelonLogger instead.
rem -- v7.2.1: REQUIRED now - the dialogue popup UI binds UnityEngine types
rem -- (GameObject/Canvas/Image/Text). finddll validates every candidate and
rem -- prefers the UnityDependencies pack, so a readable copy is guaranteed.
call :addreq "UnityEngine.CoreModule.dll"
call :addreq "Il2Cppmscorlib.dll"
call :addreq "Il2CppSystem.dll"
call :addreq "UnhollowerRuntimeLib.dll"
call :addopt "Il2CppSystem.Core.dll"
call :addopt "Il2CppNewtonsoft.Json.dll"
call :addopt "Newtonsoft.Json.dll"
call :addopt "UnhollowerBaseLib.dll"
call :addopt "DOTween.dll"
call :addopt "Assembly-CSharp-firstpass.dll"
call :addopt "UnityEngine.dll"
call :addreq "UnityEngine.UI.dll"
rem -- v7.2.1 dialogue popup also needs these two modules:
rem -- Font/TextAnchor/wrap modes = TextRenderingModule, Canvas/RenderMode = UIModule
rem -- (same set Fatury references; without them csc fails the UI build)
call :addreq "UnityEngine.TextRenderingModule.dll"
call :addreq "UnityEngine.UIModule.dll"
rem -- v1.0.0: Input (F9 hotkey, mouse poll, scroll delta) lives here
call :addreq "UnityEngine.InputLegacyModule.dll"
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
if not exist "%~dp0bin\Release\ItemPicker.dll" (
    echo [ERROR] ItemPicker.dll was not produced.
    >>"%LOG%" echo [FAIL] dll not produced
    pause
    exit /b 1
)
>>"%LOG%" echo [step5b] built ok

rem ---------- 5. deploy as ModExportData package (game channel ONLY) ----------
rem    The game instantiates namespace ItemPicker / class ModMain when the
rem    checkbox is ON (namespace == cache modNamespace). No MelonLoader Mods\
rem    install at all: this mod stays 100% separate from YunLan-mod.
rem    Folder name comes from PackageName.txt (DATA file, UTF-8, Chinese OK).
powershell -NoProfile -Command "$n=[IO.File]::ReadAllText('%~dp0PackageName.txt',[Text.Encoding]::UTF8).Trim(); $root=Join-Path '%GAMEDIR%' ('ModExportData\'+$n); $d=Join-Path $root 'ModCode\dll'; New-Item -ItemType Directory -Force -Path $d | Out-Null; Copy-Item -Force '%~dp0bin\Release\ItemPicker.dll' (Join-Path $d 'ItemPicker.dll'); $src='%~dp0ModExportData.cache'; if (Test-Path $src) { $sz=(Get-Item $src).Length; Copy-Item -Force $src (Join-Path $root 'ModExportData.cache'); $dz=(Get-Item (Join-Path $root 'ModExportData.cache')).Length; if ($sz -eq $dz) { '[pkg] OK (dll+cache '+$sz+'B)' } else { '[pkg] FAIL size src='+$sz+' dst='+$dz } } else { '[pkg] FAIL no source cache (ModExportData.cache missing next to build.bat)' }; $fac=Join-Path '%GAMEDIR%' 'MelonLoader\Dependencies\Il2CppAssemblyGenerator\UnityDependencies\UnityEngine.InputLegacyModule.dll'; if (Test-Path $fac) { Copy-Item -Force $fac $d; '[pkg] +InputLegacyModule' }" >>"%LOG%" 2>&1
>>"%LOG%" echo [step6] packaged to ModExportData\[PackageName]
echo ============================================
echo [DONE] ItemPicker packaged  (version v1.3.0, ModExportData package mode)
echo.
echo Next steps:
echo   1. start the game - Mods list - enable the ItemPicker checkbox
echo   2. enter the world map, press F9 to open the item browser
echo   3. search by name or ID, click a card to get the item into your bag
echo Probes: MelonLoader\ItemPicker.txt  (init / open / grant / icon probe)
echo The log line [pkg] OK above proves the build is fresh.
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

rem ---- find game near this script: descend nowhere first, then walk UP the
rem ---- directory tree; at every ancestor scan its whole subtree once.
rem ---- e.g. bat extracted into "<games root>" finds
rem ---- "<games root>\Tale of Immortal\guigubahuang.exe".
:findnear
if defined GAMEDIR exit /b 0
rem -- direct hits with raw strings: plain if exist is the exact pattern that
rem -- already proved to work with this CJK path (post-prompt validation).
rem -- covers: bat next to exe / bat in a child of the game dir / bat in a
rem -- child of the folder that holds "Tale of Immortal" (the usual layout).
if exist "%~1guigubahuang.exe" set "GAMEDIR=%~1"
if not defined GAMEDIR if exist "%~1..\guigubahuang.exe" set "GAMEDIR=%~1.."
if not defined GAMEDIR if exist "%~1..\Tale of Immortal\guigubahuang.exe" set "GAMEDIR=%~1..\Tale of Immortal"
rem -- no-space folder variants (user renamed game dir to "TaleofImmortal")
if not defined GAMEDIR if exist "%~1TaleofImmortal\guigubahuang.exe" set "GAMEDIR=%~1TaleofImmortal"
if not defined GAMEDIR if exist "%~1..\TaleofImmortal\guigubahuang.exe" set "GAMEDIR=%~1..\TaleofImmortal"
if defined GAMEDIR exit /b 0
rem -- then walk UP the tree; at every ancestor check itself, its standard
rem -- "Tale of Immortal" subfolder, and (best effort) its whole subtree.
set "CAND=%~1"
set /a _fnLv=0
:fn_ascend
if not defined CAND exit /b 0
if exist "!CAND!\guigubahuang.exe" (
    set "GAMEDIR=!CAND!"
    exit /b 0
)
if exist "!CAND!\Tale of Immortal\guigubahuang.exe" (
    set "GAMEDIR=!CAND!\Tale of Immortal"
    exit /b 0
)
if exist "!CAND!\TaleofImmortal\guigubahuang.exe" (
    set "GAMEDIR=!CAND!\TaleofImmortal"
    exit /b 0
)
for /r "!CAND!" %%F in (guigubahuang.exe) do if not defined GAMEDIR if exist "%%~fF" set "GAMEDIR=%%~dpF"
if defined GAMEDIR exit /b 0
set "_PREV=!CAND!"
for %%I in ("!CAND!\..") do set "CAND=%%~fI"
if not exist "!CAND!\" exit /b 0
if /i "!CAND!"=="!_PREV!" exit /b 0
set /a _fnLv+=1
if !_fnLv! GEQ 6 exit /b 0
goto :fn_ascend

:setcsc
if not defined CSC if exist "%~1" set "CSC=%~1"
exit /b 0

:finddll
set "FOUND="
set "ISUNION="
rem -- The RUNTIME loads the UNHOLLOWED proxy (Il2CppAssemblyUnhollower 0.4.18).
rem -- The cpp2il_out RAW dump has the same type names but different member
rem -- shapes (static field vs property), which caused MissingMethodException
rem -- (v7.1.3 TimerMgr.Frame) and MissingFieldException (v7.1.4
rem -- WorldMgr.playerUnit) when we compiled against it. Also some
rem -- MelonLoader\Managed copies fail csc with CS0008 (unreadable metadata,
rem -- seen on UnityEngine.CoreModule.dll in v7.2.1). Therefore EVERY
rem -- candidate is validated (readable .NET metadata) before it is used.
rem -- Unity* dlls prefer the UnityDependencies reference pack (the official
rem -- compile reference); game code prefers MelonLoader\Managed (the
rem -- Unhollowed proxy the runtime actually loads).
echo %~1| findstr /i /b /c:"UnityEngine" >nul && set "ISUNION=1"
if defined ISUNION call :tryone "!ML!\Dependencies\Il2CppAssemblyGenerator\UnityDependencies\%~1" "%~1"
if defined ISUNION call :tryone "!ML!\Dependencies\UnityDependencies\%~1" "%~1"
call :tryone "!ML!\Managed\%~1" "%~1"
call :tryone "!ML!\%~1" "%~1"
call :tryone "!ML!\Dependencies\%~1" "%~1"
call :tryone "!GAMEDIR!\guigubahuang_Data\Managed\%~1" "%~1"
call :tryone "!GAMEDIR!\Managed\%~1" "%~1"
call :tryone "!GAMEDIR!\%~1" "%~1"
rem -- recursive: hits that are NOT a raw dump / UnityDependencies copy
if not defined FOUND for /f "delims=" %%F in ('dir /b /s /a-d "!GAMEDIR!\%~1" 2^>nul') do if not defined FOUND (
    echo %%F | findstr /i /c:"cpp2il_out" /c:"UnityDependencies" >nul
    if errorlevel 1 call :tryone "%%F" "%~1"
)
rem -- absolute last resort: the raw cpp2il dump (member shapes may drift!)
if not defined FOUND call :tryone "!ILOUT!\%~1" "%~1"
rem -- log every Assembly-CSharp candidate + which file was picked
rem -- (the [ref] vs [cand] comparison diagnoses wrong-reference bugs)
if /i "%~1"=="Assembly-CSharp.dll" for /r "!GAMEDIR!" %%F in (%~1) do >>"%LOG%" echo [cand] %%F
if defined FOUND >>"%LOG%" echo [ref] %~1 = !FOUND!
if not defined FOUND >>"%LOG%" echo [ref] %~1 = NOT FOUND
exit /b 0

:tryone
rem -- %1 = candidate path, %2 = dll name; sets FOUND only when the file
rem -- exists AND has readable .NET metadata (rejects CS0008-class files)
if defined FOUND exit /b 0
if not exist "%~1" exit /b 0
powershell -NoProfile -Command "try { [void][System.Reflection.AssemblyName]::GetAssemblyName('%~1'); exit 0 } catch { exit 1 }" >nul 2>&1
if errorlevel 1 goto :tryone_bad
set "FOUND=%~1"
>>"%LOG%" echo [ref] %~2 OK=%~1
exit /b 0
:tryone_bad
>>"%LOG%" echo [ref] %~2 reject=%~1 unreadable-metadata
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
