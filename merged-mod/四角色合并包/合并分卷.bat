@echo off
setlocal
cd /d "%~dp0"
for /l %%N in (1,1,9) do if not exist "four-characters.zip.part0%%N" (echo Missing part0%%N & pause & exit /b 1)
for /l %%N in (10,1,13) do if not exist "four-characters.zip.part%%N" (echo Missing part%%N & pause & exit /b 1)
if exist "four-characters.zip" (echo four-characters.zip already exists. Move it elsewhere before running. & pause & exit /b 1)
copy /b "four-characters.zip.part01"+"four-characters.zip.part02"+"four-characters.zip.part03"+"four-characters.zip.part04"+"four-characters.zip.part05"+"four-characters.zip.part06"+"four-characters.zip.part07"+"four-characters.zip.part08"+"four-characters.zip.part09"+"four-characters.zip.part10"+"four-characters.zip.part11"+"four-characters.zip.part12"+"four-characters.zip.part13" "four-characters.zip" >nul
if errorlevel 1 (echo Combine failed. & pause & exit /b 1)
powershell -NoProfile -Command "if ((Get-FileHash -Algorithm SHA256 -LiteralPath 'four-characters.zip').Hash -ne 'C92EA0D788336C69B54944F35807BF8DAB87D088332B27DCB44D4D470BE482B8') { exit 1 }"
if errorlevel 1 (echo SHA256 mismatch! Do not extract the ZIP. & pause & exit /b 1)
echo Done. SHA256 verified. Extract four-characters.zip to ModExportData.
pause
