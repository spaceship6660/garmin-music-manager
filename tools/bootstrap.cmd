@echo off
setlocal
set "DEST=%~dp0..\lib"
if not exist "%DEST%" mkdir "%DEST%"
if exist "%DEST%\Interop.PortableDeviceApiLib.dll" if exist "%DEST%\Interop.PortableDeviceTypesLib.dll" if exist "%DEST%\TagLibSharp.dll" exit /b 0
set "SRC=%GARMIN_EXPRESS_DIR%"
if not defined SRC if exist "D:\apps\Garmin\Express" set "SRC=D:\apps\Garmin\Express"
if not defined SRC if exist "%ProgramFiles(x86)%\Garmin\Express" set "SRC=%ProgramFiles(x86)%\Garmin\Express"
if not defined SRC (
  echo Set GARMIN_EXPRESS_DIR to the Garmin Express install folder.
  exit /b 1
)
copy /y "%SRC%\Interop.PortableDeviceApiLib.dll" "%DEST%\" >nul || exit /b 1
copy /y "%SRC%\Interop.PortableDeviceTypesLib.dll" "%DEST%\" >nul || exit /b 1
copy /y "%SRC%\TagLibSharp.dll" "%DEST%\" >nul || exit /b 1
exit /b 0
