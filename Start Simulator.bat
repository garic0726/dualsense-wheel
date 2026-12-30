@echo off
set "EXE=%~dp0src\bin\Release\net11.0-windows\DualSenseWheel.exe"
if not exist "%EXE%" dotnet build "%~dp0src" -c Release
if not exist "%EXE%" (
  echo Build failed. The .NET 11 SDK is needed: https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
start "" "%EXE%" --sim
