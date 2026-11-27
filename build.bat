@echo off
rem Builds "Boxguy Launcher for Jackbox.exe" with the free .NET SDK (https://dotnet.microsoft.com/download)
where dotnet >nul 2>nul
if errorlevel 1 (
  echo The .NET SDK is not installed. Get it from https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
dotnet build Boxguy.csproj -c Release -o out
if errorlevel 1 (
  echo Build failed.
  pause
  exit /b 1
)
echo.
echo Done: out\Boxguy Launcher for Jackbox.exe
pause
