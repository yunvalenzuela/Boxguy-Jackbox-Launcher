@echo off
rem Builds with the free .NET SDK 10 or newer (https://dotnet.microsoft.com/download):
rem   out\app\Boxguy Launcher for Jackbox.exe   the launcher, for .NET 10
rem   out\Boxguy Launcher for Jackbox.exe       the starter that carries it: the exe to run and release
where dotnet >nul 2>nul
if errorlevel 1 (
  echo The .NET SDK is not installed. Get it from https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
dotnet publish Boxguy.csproj -c Release -o out\app
if errorlevel 1 goto failed
dotnet build tools\starter\Starter.csproj -c Release -o out
if errorlevel 1 goto failed
echo.
echo Done: out\Boxguy Launcher for Jackbox.exe
pause
exit /b 0
:failed
echo Build failed.
pause
exit /b 1
