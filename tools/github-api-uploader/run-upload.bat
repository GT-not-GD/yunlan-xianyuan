@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0upload.ps1" %*
set "UPLOAD_EXIT=%ERRORLEVEL%"
echo.
pause
exit /b %UPLOAD_EXIT%
