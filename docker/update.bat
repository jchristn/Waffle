@echo off
rem Bring the stack to the version of this checkout: new images, new containers, same data.
rem Run "git pull" first. Usage: update.bat
if not "%~1"=="" (
  echo Usage: update.bat
  exit /b 2
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" update
exit /b %errorlevel%
