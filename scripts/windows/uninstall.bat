@echo off
REM Uninstall the waffle global tool. Succeeds with a message when waffle is not installed.
REM Settings, saved models and results are left in place.
REM Usage: scripts\windows\uninstall.bat
REM The work is done by waffle-tool.ps1.
setlocal
set "WAFFLE_SCRIPT_ARGS=%*"
if "%~1"=="/?" set "WAFFLE_SCRIPT_ARGS=--help"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0waffle-tool.ps1" -Action Uninstall
set "CODE=%ERRORLEVEL%"
endlocal & exit /b %CODE%
