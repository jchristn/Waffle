@echo off
rem Bring the stack to the version of this checkout: new images, new containers, same data. Run "git pull" first.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" update
exit /b %errorlevel%
