@echo off
where.exe pwsh.exe >nul 2>nul || (echo PowerShell 7 required & exit /b 1)
if not exist "%~dp0RoomMR.ps1" exit /b 1
pwsh.exe -NoProfile -File "%~dp0RoomMR.ps1" -Action Development
exit /b %errorlevel%
