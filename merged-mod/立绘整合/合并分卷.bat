@echo off
setlocal
cd /d "%~dp0"
for /l %%N in (1,1,9) do if not exist "six-mods.zip.part0%%N" (echo Missing part0%%N & pause & exit /b 1)
for /l %%N in (10,1,32) do if not exist "six-mods.zip.part%%N" (echo Missing part%%N & pause & exit /b 1)
if exist "six-mods.zip" (echo six-mods.zip already exists. Move it elsewhere before running. & pause & exit /b 1)
copy /b "six-mods.zip.part01"+"six-mods.zip.part02"+"six-mods.zip.part03"+"six-mods.zip.part04"+"six-mods.zip.part05"+"six-mods.zip.part06"+"six-mods.zip.part07"+"six-mods.zip.part08"+"six-mods.zip.part09"+"six-mods.zip.part10"+"six-mods.zip.part11"+"six-mods.zip.part12"+"six-mods.zip.part13"+"six-mods.zip.part14"+"six-mods.zip.part15"+"six-mods.zip.part16"+"six-mods.zip.part17"+"six-mods.zip.part18"+"six-mods.zip.part19"+"six-mods.zip.part20"+"six-mods.zip.part21"+"six-mods.zip.part22"+"six-mods.zip.part23"+"six-mods.zip.part24"+"six-mods.zip.part25"+"six-mods.zip.part26"+"six-mods.zip.part27"+"six-mods.zip.part28"+"six-mods.zip.part29"+"six-mods.zip.part30"+"six-mods.zip.part31"+"six-mods.zip.part32" "six-mods.zip" >nul
if errorlevel 1 (echo Combine failed. & pause & exit /b 1)
powershell -NoProfile -Command "if ((Get-FileHash -Algorithm SHA256 -LiteralPath 'six-mods.zip').Hash -ne '1EA76E37404AA440E8BA848D7990658C635000726FB9A6C85D68AEBB9B5A9A19') { exit 1 }"
if errorlevel 1 (echo SHA256 mismatch! Do not extract the ZIP. & pause & exit /b 1)
echo Done. SHA256 verified. Extract six-mods.zip to ModExportData.
pause
