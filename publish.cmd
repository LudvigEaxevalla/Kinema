@echo off
rem Builds release copies: the Windows editor (app\Kinema.exe) with its command line (app\cli\kinema.exe),
rem the Windows installer (dist\Kinema-Setup.exe, needs Inno Setup 6) and the Linux package (dist\kinema-linux-x64.tar.gz).
rem The version number is in Directory.Build.props.
cd /d "%~dp0"
if exist app rmdir /s /q app
if exist app echo Close Kinema first: app\ is in use. & exit /b 1
dotnet publish src\Kinema.Studio -c Release -r win-x64 --self-contained false -p:SatelliteResourceLanguages=en -o app || exit /b 1
dotnet publish src\Kinema.Cli -c Release -r win-x64 --self-contained false -p:SatelliteResourceLanguages=en -o app\cli || exit /b 1
if exist dist\win-x64 rmdir /s /q dist\win-x64
dotnet publish src\Kinema.Studio -c Release -r win-x64 --self-contained true -p:SatelliteResourceLanguages=en -o dist\win-x64 || exit /b 1
set "iscc=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%iscc%" echo Inno Setup 6 is needed for the installer: winget install JRSoftware.InnoSetup & exit /b 1
"%iscc%" /Qp packaging\windows\kinema.iss || exit /b 1
rmdir /s /q dist\win-x64
if exist dist\linux-x64 rmdir /s /q dist\linux-x64
dotnet publish src\Kinema.Studio -c Release -r linux-x64 --self-contained true -p:SatelliteResourceLanguages=en -o dist\linux-x64 || exit /b 1
dotnet run tools\pack-linux.cs -- dist\linux-x64 packaging\linux src\Kinema.Studio\kinema.ico dist\kinema-linux-x64.tar.gz || exit /b 1
rmdir /s /q dist\linux-x64
echo.
echo Done: app\Kinema.exe, app\cli\kinema.exe, dist\Kinema-Setup.exe and dist\kinema-linux-x64.tar.gz
