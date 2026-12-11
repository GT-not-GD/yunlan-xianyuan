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
echo    Mod build  (MOD_DRVmqs / ModProject_DRVmqs)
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

rem ---------- 2. locate editor project ModProject_DRVmqs ----------
set "PROJ="
for %%P in ("!GAMEDIR!\ModProject_DRVmqs" "!GAMEDIR!\..\Mod_GT\ModProject_DRVmqs" "!GAMEDIR!\..\ModProject_DRVmqs" "!GAMEDIR!\..\..\ModProject_DRVmqs") do call :tryproj "%%~fP"
if not defined PROJ for /d %%A in ("!GAMEDIR!\..\Mod_*") do call :tryproj "%%~fA\ModProject_DRVmqs"
if not defined PROJ for %%P in ("!GAMEDIR!\..") do for /d %%A in ("%%~fP\Mod_*") do call :tryproj "%%~fA\ModProject_DRVmqs"
rem last resort: find any ModProject.cache under the game's parent folder
if not defined PROJ for /f "delims=" %%F in ('dir /b /s /a-d "!GAMEDIR!\..\ModProject.cache" 2^>nul') do call :setproj "%%~F"
if not defined PROJ (
    echo [INFO] editor project not found - creating next to game dir.
    set "PROJ=!GAMEDIR!\..\ModProject_DRVmqs"
)
set "CODEDIR=!PROJ!\ModProject\ModCode\ModMain"
if not exist "!CODEDIR!" mkdir "!CODEDIR!"
>>"%LOG%" echo [step2] PROJ=[!PROJ!]
echo [OK] project: !CODEDIR!

rem ---------- 3. locate C# compiler ----------
set "CSC="
for /d %%V in ("!PF86!\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PFX!\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PF86!\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("!PFX!\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
>>"%LOG%" echo [step3] CSC=[!CSC!]
if not defined CSC (
    echo [ERROR] no C# compiler found.
    echo         Install VS 2022 Build Tools, then rerun this script.
    >>"%LOG%" echo [FAIL] no compiler
    pause
    exit /b 1
)
>>"%LOG%" echo [step3b] compiler ok
echo [OK] compiler: !CSC!

rem ---------- 4. stage project files (first time only; edit the project-side copies) ----------
>>"%LOG%" echo [step4a] staging project files
if not exist "!CODEDIR!\ModMain.cs" copy /y "%~dp0ModMain.cs" "!CODEDIR!\" >nul
if not exist "!CODEDIR!\AssemblyInfo.cs" copy /y "%~dp0AssemblyInfo.cs" "!CODEDIR!\" >nul
if not exist "!CODEDIR!\ModMain.csproj" copy /y "%~dp0ModMain.csproj" "!CODEDIR!\" >nul
if not exist "!CODEDIR!\ModMain.sln" copy /y "%~dp0ModMain.sln" "!CODEDIR!\" >nul
>>"%LOG%" echo [step4b] staged

rem ---------- 5. reference check + dll\ population for VS ----------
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
>>"%LOG%" echo [step4c] ILOUT ok=[!ILOUT!]
if exist "%~dp0build.rsp" del /q "%~dp0build.rsp"
set "DLLDIR=!CODEDIR!\dll"
if not exist "!DLLDIR!" mkdir "!DLLDIR!"
if not exist "!CODEDIR!\bin\Release" mkdir "!CODEDIR!\bin\Release"
>>"%LOG%" echo [step4d] dirs ready DLLDIR=[!DLLDIR!]
set "ARGS=/nologo /target:library /optimize+"
set "ARGS=!ARGS! /out:"!CODEDIR!\bin\Release\MOD_DRVmqs.dll""
set "ARGS=!ARGS! /r:"!FW!\mscorlib.dll""
set "ARGS=!ARGS! /r:"!FW!\System.dll""
set "ARGS=!ARGS! /r:"!FW!\System.Core.dll""
set "ARGS=!ARGS! /r:"!FW!\Microsoft.CSharp.dll""
set "MISSING="
>>"%LOG%" echo [step4e] resolving references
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
>>"%LOG%" echo [step5] MISSING=[!MISSING!]
if defined MISSING (
    echo [ERROR] missing required references:%MISSING%
    echo         Make sure the game folder is complete and MelonLoader ran at least once.
    >>"%LOG%" echo [FAIL] missing refs
    pause
    exit /b 1
)
set "ARGS=!ARGS! "!CODEDIR!\ModMain.cs""
set "ARGS=!ARGS! "!CODEDIR!\AssemblyInfo.cs""
>>"%LOG%" echo [step5b] args ready

rem ---------- 6. compile ----------
echo [..] compiling...
>>"%LOG%" echo [step6] compiling...
"!CSC!" !ARGS! >>"%LOG%" 2>&1
if errorlevel 1 (
    echo [ERROR] compile failed - see build_log.txt for details.
    >>"%LOG%" echo [FAIL] compile errorlevel
    pause
    exit /b 1
)
if not exist "!CODEDIR!\bin\Release\MOD_DRVmqs.dll" (
    echo [ERROR] MOD_DRVmqs.dll was not produced.
    >>"%LOG%" echo [FAIL] dll not produced
    pause
    exit /b 1
)

rem ---------- 7. deploy into ModExportData if the game already created it ----------
set "EXP=!GAMEDIR!\ModExportData\Mod_DRVmqs"
if exist "!EXP!" (
    if not exist "!EXP!\ModCode\dll" mkdir "!EXP!\ModCode\dll"
    copy /y "!CODEDIR!\bin\Release\MOD_DRVmqs.dll" "!EXP!\ModCode\dll\" >nul
    if errorlevel 1 (
        echo [ERROR] copy to ModExportData failed.
        >>"%LOG%" echo [FAIL] copy to ModExportData
        pause
        exit /b 1
    )
    echo [OK] copied to ModExportData\Mod_DRVmqs\ModCode\dll\
    >>"%LOG%" echo [step7] deployed
) else (
    echo [NOTE] ModExportData\Mod_DRVmqs does not exist yet.
    echo        The game mod editor creates it on its first export/debug run.
)
echo ============================================
echo [DONE] built: !CODEDIR!\bin\Release\MOD_DRVmqs.dll
echo Next:
echo   1. In game mod editor: export/debug this project once
echo      (creates ModExportData\Mod_DRVmqs)
echo   2. Run build.bat again - it deploys MOD_DRVmqs.dll into that folder
echo   3. Start the game: mod list should show MOD_DRVmqs;
echo      check bottom-right tip / console [YunLan] log
echo   4. If an error appears, copy its exact text back to the assistant
echo ============================================
>>"%LOG%" echo [DONE] built ok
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

:tryproj
if not defined PROJ if exist "%~1\ModProject\ModProject.cache" set "PROJ=%~1"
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
