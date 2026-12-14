@echo off
REM Uninstall waffle (when installed), rebuild it from this checkout and install it again. Run it
REM after pulling changes. Adds %USERPROFILE%\.dotnet\tools to your user PATH when it is missing.
REM Usage: scripts\windows\reinstall.bat [net8.0^|net10.0]   (default net10.0)
REM The work is done by waffle-tool.ps1.
setlocal
set "WAFFLE_SCRIPT_ARGS=%*"
if "%~1"=="/?" set "WAFFLE_SCRIPT_ARGS=--help"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0waffle-tool.ps1" -Action Reinstall
set "CODE=%ERRORLEVEL%"
endlocal & exit /b %CODE%
