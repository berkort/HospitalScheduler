@echo off
cd /d "%~dp0..\src\HospitalScheduler"
dotnet run --configuration Release
pause
