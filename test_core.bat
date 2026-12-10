@echo off
cd /d "%~dp0"
dotnet run --project Tests\CoreChecks.csproj -c Release
pause
