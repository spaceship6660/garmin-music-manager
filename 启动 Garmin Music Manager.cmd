@echo off
cd /d "%~dp0bin"
if not exist "GarminMusicManager.exe" (
  echo GarminMusicManager.exe not found. Run build.cmd first.
  pause
  exit /b 1
)
start "" "GarminMusicManager.exe"
