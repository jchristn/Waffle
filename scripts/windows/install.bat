@echo off
REM Build waffle from this checkout and install it as a .NET global tool, so "waffle" runs from any
REM folder. Adds %USERPROFILE%\.dotnet\tools to your user PATH when it is missing. Fails if waffle
REM is already installed; use reinstall.bat to replace it.
REM Usage: scripts\windows\install.bat [net8.0^|net10.0]   (default net10.0)
REM The work is done by waffle-tool.ps1.
setlocal
set "WAFFLE_SCRIPT_ARGS=%*"
if "%~1"=="/?" set "WAFFLE_SCRIPT_ARGS=--help"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0waffle-tool.ps1" -Action Install
set "CODE=%ERRORLEVEL%"
endlocal & exit /b %CODE%
