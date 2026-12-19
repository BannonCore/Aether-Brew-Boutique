@echo off
setlocal
cd /d "%~dp0"
dotnet --list-sdks | findstr /b /c:"10." >nul
if errorlevel 1 goto nosdk
dotnet build AetherWardrobe.csproj -c Release --no-incremental
if errorlevel 1 goto failed
echo Build succeeded. Aether Brew Boutique v0.9.7.2 DLL locations:
dir /s /b "%~dp0bin\Release\AetherWardrobe.dll"
pause
exit /b 0
:nosdk
echo Install the .NET 10 SDK x64 and reopen this window.
pause
exit /b 1
:failed
echo Build failed. Copy the compiler output for troubleshooting.
pause
exit /b 1
