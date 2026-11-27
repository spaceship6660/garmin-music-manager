@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
call "%ROOT%tools\bootstrap.cmd" || exit /b 1
if not exist "%ROOT%bin" mkdir "%ROOT%bin"
copy /y "%ROOT%lib\Interop.PortableDeviceApiLib.dll" "%ROOT%bin\" >nul || exit /b 1
copy /y "%ROOT%lib\Interop.PortableDeviceTypesLib.dll" "%ROOT%bin\" >nul || exit /b 1
copy /y "%ROOT%lib\TagLibSharp.dll" "%ROOT%bin\" >nul || exit /b 1
set "REFS=-r:%ROOT%lib\Interop.PortableDeviceApiLib.dll -r:%ROOT%lib\Interop.PortableDeviceTypesLib.dll -r:%ROOT%lib\TagLibSharp.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Web.Extensions.dll -r:System.Xml.dll -r:System.Xml.Linq.dll -r:System.Management.dll -r:System.ServiceProcess.dll"
(for /r "%ROOT%src" %%f in (*.cs) do @echo "%%f") > "%ROOT%bin\sources.rsp"
"%CSC%" -nologo -platform:x86 -target:winexe -win32icon:"%ROOT%assets\garmin-music.ico" -out:"%ROOT%bin\GarminMusicManager.exe" %REFS% @"%ROOT%bin\sources.rsp"
if errorlevel 1 exit /b 1
if /i "%1"=="test" goto test
echo Built %ROOT%bin\GarminMusicManager.exe
exit /b 0
:test
(for /r "%ROOT%src\Core" %%f in (*.cs) do @echo "%%f") > "%ROOT%bin\testsources.rsp"
(for /r "%ROOT%tests" %%f in (*.cs) do @echo "%%f") >> "%ROOT%bin\testsources.rsp"
"%CSC%" -nologo -platform:x86 -target:exe -out:"%ROOT%bin\tests.exe" %REFS% @"%ROOT%bin\testsources.rsp"
if errorlevel 1 exit /b 1
"%ROOT%bin\tests.exe"
exit /b %errorlevel%
