@echo off
setlocal enabledelayedexpansion
chcp 65001 >nul
title YunLan MOD Build
echo ============================================
echo    YunLan MOD pipeline test  (MOD_yunlan)
echo ============================================

rem ---------- 1. 定位游戏目录 ----------
set "GAMEDIR="
if exist "%~dp0game_path.txt" set /p GAMEDIR=<"%~dp0game_path.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\guigubahuang.exe" set "GAMEDIR="
set "PF86=%ProgramFiles(x86)%"
set "PFX=%ProgramFiles%"
if not defined GAMEDIR for %%D in ("%PF86%\Steam\steamapps\common\鬼谷八荒" "%PFX%\Steam\steamapps\common\鬼谷八荒" "%PF86%\Steam\steamapps\common\Tale of Immortal" "%PF86%\Steam\steamapps\common\guigubahuang" "C:\Steam\steamapps\common\鬼谷八荒" "D:\Steam\steamapps\common\鬼谷八荒" "C:\guigubahuang" "D:\guigubahuang") do call :trydir "%%~D"
if not defined GAMEDIR (
    echo [提示] 没有自动找到游戏，请手动粘贴游戏目录：
    echo        （就是 guigubahuang.exe 所在的那个文件夹）
    set /p GAMEDIR=^>
)
if not defined GAMEDIR goto :fail_dir
if not exist "!GAMEDIR!\guigubahuang.exe" goto :fail_dir
echo [OK] 游戏目录: !GAMEDIR!
> "%~dp0game_path.txt" echo !GAMEDIR!

rem ---------- 2. 定位 C# 编译器 ----------
set "CSC="
for /d %%V in ("%PF86%\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("%PFX%\Microsoft Visual Studio\2022\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("%PF86%\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
for /d %%V in ("%PFX%\Microsoft Visual Studio\2019\*") do call :setcsc "%%~V\MSBuild\Current\Bin\Roslyn\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined CSC (
    echo [错误] 没找到 C# 编译器。
    echo        请安装 VS 2022 Build Tools，或改用游戏内「模组编辑器-编写代码」建工程。
    pause
    exit /b 1
)
echo [OK] 编译器: !CSC!

rem ---------- 3. 生成引用列表 ----------
set "ML=!GAMEDIR!\MelonLoader"
set "ILOUT=!ML!\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\cpp2il_out"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "!ILOUT!\Assembly-CSharp.dll" (
    echo [错误] 找不到 cpp2il_out\Assembly-CSharp.dll
    echo        先完整运行一次游戏，让 MelonLoader 生成托管程序集，再重跑本脚本。
    pause
    exit /b 1
)
set "RSP=%~dp0build.rsp"
set "MISSING="
>  "!RSP!" echo /nologo
>> "!RSP!" echo /target:library
>> "!RSP!" echo /optimize+
>> "!RSP!" echo /out:"%~dp0MOD_yunlan.dll"
>> "!RSP!" echo /r:"!FW!\mscorlib.dll"
>> "!RSP!" echo /r:"!FW!\System.dll"
>> "!RSP!" echo /r:"!FW!\System.Core.dll"
>> "!RSP!" echo /r:"!FW!\Microsoft.CSharp.dll"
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
    echo [错误] 缺少必需引用:%MISSING%
    echo        确认游戏目录完整、MelonLoader 已成功运行过一次。
    pause
    exit /b 1
)
>> "!RSP!" echo "%~dp0ModMain.cs"
>> "!RSP!" echo "%~dp0AssemblyInfo.cs"

rem ---------- 4. 编译 ----------
echo [..] 编译中...
"!CSC!" @"!RSP!"
if errorlevel 1 (
    echo [错误] 编译失败，见上方报错。
    pause
    exit /b 1
)
if not exist "%~dp0MOD_yunlan.dll" (
    echo [错误] 没有生成 MOD_yunlan.dll
    pause
    exit /b 1
)

rem ---------- 5. 部署到 Mods ----------
set "MODSDIR=!GAMEDIR!\Mods"
if not exist "!MODSDIR!" mkdir "!MODSDIR!"
copy /y "%~dp0MOD_yunlan.dll" "!MODSDIR!\" >nul
if errorlevel 1 (
    echo [错误] 拷贝到 Mods 失败。
    pause
    exit /b 1
)
echo ============================================
echo [完成] MOD_yunlan.dll 已部署: !MODSDIR!
echo 验证三件事：
echo   1. 游戏内「模组编辑器」能看到 云岚仙缘-管线测试
echo   2. 进游戏右下角弹提示「云岚仙缘 · 管线测试已加载」
echo   3. 控制台日志有 [云岚仙缘] 前缀输出
echo      （控制台：游戏快捷方式加 --melonloader.showconsole）
echo ============================================
pause
exit /b 0

rem ========== 子程序 ==========
:trydir
if not defined GAMEDIR if exist "%~1\guigubahuang.exe" set "GAMEDIR=%~1"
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
if defined FOUND (>>"!RSP!" echo /r:"!FOUND!") else set "MISSING=!MISSING! %~1"
exit /b 0

:addopt
call :finddll "%~1"
if defined FOUND (>>"!RSP!" echo /r:"!FOUND!")
exit /b 0

:fail_dir
echo [错误] 目录里没有 guigubahuang.exe
pause
exit /b 1
