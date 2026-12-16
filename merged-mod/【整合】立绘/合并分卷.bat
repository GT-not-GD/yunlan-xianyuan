@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"
set "count=0"
for %%F in ("*.zip.part*") do if not "%%~nxF"=="*.zip.part*" set /a count+=1
if not "!count!"=="34" (echo Expected 34 parts, found !count!. & pause & exit /b 1)
set "cmd=copy /b"
set "first=1"
for /l %%N in (1,1,34) do (
    set "hit="
    for %%F in ("*.zip.part%%N") do if not "%%~nxF"=="*.zip.part%%N" (
        if defined hit (echo Duplicate files match part %%N: %%~nxF & pause & exit /b 1)
        set "hit=1"
        if defined first (set "cmd=!cmd! "%%F"" & set "first=") else (set "cmd=!cmd!+"%%F"")
    )
    if not defined hit (echo Missing part %%N. & pause & exit /b 1)
)
for %%F in ("*.zip.part1") do if not "%%~nxF"=="*.zip.part1" set "out=%%~nF"
if not defined out (echo Could not determine output name from part1. & pause & exit /b 1)
if exist "!out!" (echo !out! already exists. Move it elsewhere before running. & pause & exit /b 1)
!cmd! "!out!" >nul
if errorlevel 1 (echo Combine failed. & pause & exit /b 1)
for %%F in ("!out!") do set "size=%%~zF"
if not "!size!"=="845494071" (echo Size mismatch: !size! bytes, expected 845494071. Do not extract the ZIP. & pause & exit /b 1)
echo Done. Size verified. SHA-256 is not recorded yet. Extract !out! to ModExportData.
pause
