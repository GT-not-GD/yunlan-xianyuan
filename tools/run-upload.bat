@echo off
rem Double-click helper: prompts are inside the PowerShell script.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0upload-parts.ps1"
pause
