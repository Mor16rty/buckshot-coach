@echo off
setlocal
set "GAME=F:\SteamLibrary\steamapps\common\Buckshot Roulette\Buckshot Roulette_windows"
if not exist "%GAME%\Buckshot Roulette.exe" (
  echo Cannot find Buckshot Roulette. Please edit GAME in this file.
  pause
  exit /b 1
)
tasklist /FI "IMAGENAME eq Buckshot Roulette.exe" /NH | findstr /I /C:"Buckshot Roulette.exe" >nul
if not errorlevel 1 (
  echo Close the existing Buckshot Roulette window before using auto sync.
  pause
  exit /b 1
)
set "BASE=%~dp0"
set "BASE=%BASE:\=/%"
pushd "%GAME%"
start "" "Buckshot Roulette.exe" --script "%BASE%bridge.gd"
popd