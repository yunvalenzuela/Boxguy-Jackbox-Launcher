@echo off
rem builds the launcher code together with tests\Tests.cs and runs the checks (needs the free .NET SDK 10, like build.bat)
cd /d "%~dp0\.."
dotnet build tests\Tests.csproj -c Release -o out\tests || exit /b 1
out\tests\Tests.exe
