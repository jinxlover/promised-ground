@echo off
rem Winter Line look test: double-click to play. "Play.cmd low" uses the low quality setting (for a busy GPU).
setlocal
cd /d "%~dp0"
title Winter Line
set "QUALITY=normal"
if /i "%~1"=="low" set "QUALITY=low"
if /i "%~1"=="high" set "QUALITY=high"

echo Winter Line - look test (quality: %QUALITY%)
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo Could not find the .NET SDK ^(the "dotnet" command^), which builds the game.
    echo Install the .NET 10 SDK from https://dotnet.microsoft.com/download and double-click Play.cmd again.
    goto :fail
)

if not exist "assets\volumes\blast_ground.wlvol" goto :novolumes
if not exist "assets\volumes\smoke_white.wlvol" goto :novolumes

echo Building the game (only changed files; the first time takes a minute)...
set DOTNET_CLI_TELEMETRY_OPTOUT=1
set DOTNET_NOLOGO=1
dotnet build "src\WinterLine\WinterLine.csproj" -c Release -v q --nologo > "%TEMP%\WinterLine-build.txt" 2>&1
if errorlevel 1 goto :buildfailed

echo Starting. Loading takes about 15 seconds; the window opens when it is ready.
echo Controls: WASD or arrows or screen edge pan, Q/E rotate, mouse wheel zoom,
echo           1/2/3 wide/medium/close views, Space replay the blast, P pause, [ ] speed,
echo           M sound on/off, - = quieter/louder ^(starts at 50%%^), Esc quit.
echo.
"src\WinterLine\bin\Release\net10.0\WinterLine.exe" --quality %QUALITY%
if errorlevel 1 goto :stopped
exit /b 0

:buildfailed
echo.
echo The build failed. The last lines of the build log:
powershell -NoProfile -Command "Get-Content -Tail 15 -LiteralPath (Join-Path $env:TEMP 'WinterLine-build.txt')"
echo Full log: "%TEMP%\WinterLine-build.txt"
goto :fail

:stopped
echo.
echo Winter Line stopped with an error (the message is above).
goto :fail

:novolumes
echo The explosion files are missing ^(assets\volumes\blast_ground.wlvol and smoke_white.wlvol^).
echo They are large, so they are not kept in git; rebuild them once with Blender ^(about 2 minutes^):
echo.
echo     python tools/blender/build_volumes.py --no-preview
echo.
echo ^(It needs Blender 4.2 at E:\Blender\4.2\blender.exe and Python.^) Then double-click Play.cmd again.
goto :fail

:fail
echo.
pause
exit /b 1
