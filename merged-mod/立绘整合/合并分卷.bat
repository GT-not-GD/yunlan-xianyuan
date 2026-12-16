@echo off
setlocal
cd /d "%~dp0"
for /l %%N in (1,1,9) do if not exist "portrait-collection.zip.part0%%N" (echo Missing part0%%N & pause & exit /b 1)
for /l %%N in (10,1,34) do if not exist "portrait-collection.zip.part%%N" (echo Missing part%%N & pause & exit /b 1)
if exist "portrait-collection.zip" (echo portrait-collection.zip already exists. Move it elsewhere before running. & pause & exit /b 1)
copy /b "portrait-collection.zip.part01"+"portrait-collection.zip.part02"+"portrait-collection.zip.part03"+"portrait-collection.zip.part04"+"portrait-collection.zip.part05"+"portrait-collection.zip.part06"+"portrait-collection.zip.part07"+"portrait-collection.zip.part08"+"portrait-collection.zip.part09"+"portrait-collection.zip.part10"+"portrait-collection.zip.part11"+"portrait-collection.zip.part12"+"portrait-collection.zip.part13"+"portrait-collection.zip.part14"+"portrait-collection.zip.part15"+"portrait-collection.zip.part16"+"portrait-collection.zip.part17"+"portrait-collection.zip.part18"+"portrait-collection.zip.part19"+"portrait-collection.zip.part20"+"portrait-collection.zip.part21"+"portrait-collection.zip.part22"+"portrait-collection.zip.part23"+"portrait-collection.zip.part24"+"portrait-collection.zip.part25"+"portrait-collection.zip.part26"+"portrait-collection.zip.part27"+"portrait-collection.zip.part28"+"portrait-collection.zip.part29"+"portrait-collection.zip.part30"+"portrait-collection.zip.part31"+"portrait-collection.zip.part32"+"portrait-collection.zip.part33"+"portrait-collection.zip.part34" "portrait-collection.zip" >nul
if errorlevel 1 (echo Combine failed. & pause & exit /b 1)
powershell -NoProfile -Command "if ((Get-FileHash -Algorithm SHA256 -LiteralPath 'portrait-collection.zip').Hash -ne 'AAA1BC41CC781559CEFE88FB5FB1E3C03897DC0EDE8289B7473CF02AC483F6E8') { exit 1 }"
if errorlevel 1 (echo SHA256 mismatch! Do not extract the ZIP. & pause & exit /b 1)
echo Done. SHA256 verified. Extract portrait-collection.zip to ModExportData.
pause
