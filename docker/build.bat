@echo off
rem Build the two Waffle images. Without --push they are built for this computer and stay on it.
rem With --push they are built for amd64 and arm64 and sent to the registry you are signed in to, with the tag latest too.
rem Usage: build.bat [--push] ^<tag^>     for example build.bat v0.2.0
setlocal
set MODE=local
if "%~1"=="--push" (
  set MODE=push
  shift
)
if "%~1"=="" (
  echo Usage: build.bat [--push] ^<tag^>
  exit /b 2
)
set TAG=%~1
pushd "%~dp0.."
if "%MODE%"=="push" goto push
docker build -t jchristn77/waffle-server:%TAG% -f src/Waffle.Server/Dockerfile . || goto failed
docker build -t jchristn77/waffle-dashboard:%TAG% dashboard || goto failed
popd
exit /b 0
:push
set PLATFORMS=linux/amd64,linux/arm64
docker buildx build --platform %PLATFORMS% -t jchristn77/waffle-server:%TAG% -t jchristn77/waffle-server:latest --push -f src/Waffle.Server/Dockerfile . || goto failed
docker buildx build --platform %PLATFORMS% -t jchristn77/waffle-dashboard:%TAG% -t jchristn77/waffle-dashboard:latest --push dashboard || goto failed
popd
exit /b 0
:failed
popd
exit /b 1
