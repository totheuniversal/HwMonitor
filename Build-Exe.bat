@echo off
rem Builds one self-contained HwMonitor.exe into the "publish" folder
cd /d "%~dp0"
dotnet publish HwMonitor\HwMonitor.csproj -p:PublishProfile=SingleExe -o publish
if errorlevel 1 (echo Build failed & pause & exit /b 1)
echo.
echo Done: %~dp0publish\HwMonitor.exe
explorer "%~dp0publish"
pause
