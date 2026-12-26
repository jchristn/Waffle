@echo off
rem Build the image jchristn77/waffle-dashboard for amd64 and arm64 and PUBLISH it to Docker Hub as the tag and latest,
rem then pull both tags to this computer. With --local, build it for this computer only and publish nothing.
rem Usage: build-dashboard.bat [--local] ^<tag^>     for example build-dashboard.bat v0.2.0
rem BUILDER names the buildx builder (default cloud-jchristn77-jchristn77), PLATFORMS the platforms.
setlocal
set LOCAL_ONLY=0
if "%~1"=="--local" (
  set LOCAL_ONLY=1
  shift
)
if "%~1"=="" goto usage
if not "%~2"=="" goto usage
set TAG=%~1
echo %TAG%| findstr /r /x "[A-Za-z0-9_][A-Za-z0-9_.-]*" >nul || goto usage
set IMAGE=jchristn77/waffle-dashboard
if "%BUILDER%"=="" set BUILDER=cloud-jchristn77-jchristn77
if "%PLATFORMS%"=="" set PLATFORMS=linux/amd64,linux/arm64
pushd "%~dp0"
if "%LOCAL_ONLY%"=="1" goto local
set VERSION=%TAG%
if "%TAG:~0,1%"=="v" set VERSION=%TAG:~1%
set REVISION=unknown
for /f %%r in ('git rev-parse HEAD 2^>nul') do set REVISION=%%r
docker buildx build --builder %BUILDER% --platform %PLATFORMS% ^
  --label "org.opencontainers.image.version=%VERSION%" --label "org.opencontainers.image.revision=%REVISION%" ^
  --annotation "index:org.opencontainers.image.title=Waffle dashboard" --annotation "index:org.opencontainers.image.version=%VERSION%" ^
  --annotation "index:org.opencontainers.image.description=Web interface of Waffle, which tests how language models and agents behave, and scores them." ^
  --annotation "index:org.opencontainers.image.source=https://github.com/jchristn/Waffle" --annotation "index:org.opencontainers.image.licenses=MIT" ^
  -t %IMAGE%:%TAG% -t %IMAGE%:latest --push dashboard || goto failed
docker pull %IMAGE%:%TAG% || goto failed
docker pull %IMAGE%:latest || goto failed
popd
echo Built and published %IMAGE%:%TAG% and %IMAGE%:latest.
exit /b 0
:local
docker build -t %IMAGE%:%TAG% dashboard || goto failed
popd
echo Built %IMAGE%:%TAG% for this computer.
exit /b 0
:failed
popd
exit /b 1
:usage
echo Usage: build-dashboard.bat [--local] ^<tag^>
exit /b 2
