@echo off
rem Delete everything this stack stored and start again with factory settings. Lists what it deletes and asks first.
if "%~1"=="" goto reset
echo Usage: reset.bat
exit /b 2
:reset
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\common\stack.ps1" reset
exit /b %errorlevel%
