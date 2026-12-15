@echo off
setlocal
set "LNT_DOTNET=%LOCALAPPDATA%\LntAgentMvp\dotnet\dotnet.exe"
if not exist "%LNT_DOTNET%" (
    dotnet --list-sdks 2>nul | findstr /b /c:"10." >nul
    if errorlevel 1 (
        echo .NET 10 SDK is required. See README.md.
        pause
        exit /b 1
    )
    set "LNT_DOTNET=dotnet"
)

"%LNT_DOTNET%" run --project "%~dp0backend\LntAgent.Api.csproj"
set "LNT_EXIT=%ERRORLEVEL%"
if not "%LNT_EXIT%"=="0" pause
exit /b %LNT_EXIT%
