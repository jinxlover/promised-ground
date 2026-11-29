@echo off
rem Winter Line look test at the low quality setting (for a busy graphics card): double-click to play.
rem Same as "Play.cmd low"; works from any folder, including paths with spaces.
call "%~dp0Play.cmd" low
exit /b %errorlevel%
