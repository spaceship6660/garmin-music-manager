@echo off
setlocal
rem TagLib# 2.2.0 is vendored in lib\ (LGPL-2.1-only, see THIRD-PARTY-NOTICES.txt).
rem No Garmin Express install is required to build: the WPD interop declarations
rem live in src\Core\Wpd\Interop as source.
set "DEST=%~dp0..\lib"
if not exist "%DEST%" mkdir "%DEST%"
if exist "%DEST%\TagLibSharp.dll" exit /b 0
echo Missing "%DEST%\TagLibSharp.dll".
echo Restore it from NuGet (package id TagLibSharp, version 2.2.0):
echo   https://api.nuget.org/v3-flatcontainer/taglibsharp/2.2.0/taglibsharp.2.2.0.nupkg
echo Use lib\net45\TagLibSharp.dll (the net45 build), save as lib\TagLibSharp.dll.
exit /b 1
