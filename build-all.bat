@echo off
rem Build the images of the server and the dashboard and PUBLISH them to Docker Hub. With --local, publish nothing.
rem Usage: build-all.bat [--local] ^<tag^>     for example build-all.bat v0.2.0
call "%~dp0build-server.bat" %* || exit /b 1
call "%~dp0build-dashboard.bat" %* || exit /b 1
exit /b 0
