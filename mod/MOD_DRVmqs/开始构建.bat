@echo off
rem =====================================================
rem  YunLan mod - safe launcher (never flashes/closes)
rem  Runs build.bat in THIS window; whatever happens,
rem  the window waits for you at the end.
rem =====================================================
chcp 65001 >nul 2>&1
setlocal EnableExtensions
set "YUNLAN_NO_WRAPPER=1"
cd /d "%~dp0"
echo [launcher] workspace: %~dp0
echo [launcher] starting build.bat ...
echo.
call "%~dp0build.bat"
set "RC=%ERRORLEVEL%"
echo.
echo ============================================
echo  build.bat finished  (exit code %RC%)
echo ============================================
pause
