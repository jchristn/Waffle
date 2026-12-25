@echo off
rem Delete everything this stack stored and start again with factory settings. Lists what it deletes and asks first.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" reset
exit /b %errorlevel%
