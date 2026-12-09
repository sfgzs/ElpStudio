@echo off
chcp 65001 >nul
title EplStudio Auto Publish
echo Starting EplStudio publish tool...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Publish.ps1"
if errorlevel 1 (
  echo.
  echo The tool exited with an error. Please read the messages above.
  pause
)
