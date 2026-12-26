@echo off
rem Start the stack from its images. Those that are not on this computer are pulled from Docker Hub. Creates docker\.env with new keys on first use.
rem Usage: start.bat [--postgres]   --postgres keeps the data in PostgreSQL instead of SQLite.
if "%~1"=="" goto start
if "%~1"=="--postgres" if "%~2"=="" goto postgres
echo Usage: start.bat [--postgres]
exit /b 2
:start
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" start
exit /b %errorlevel%
:postgres
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0common\stack.ps1" start -Postgres
exit /b %errorlevel%
