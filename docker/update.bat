@echo off
rem Pull the published images and replace the containers. The data stays.
rem Run "git pull" first. Usage: update.bat
if not "%~1"=="" (
  echo Usage: update.bat
  exit /b 2
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" update
exit /b %errorlevel%
