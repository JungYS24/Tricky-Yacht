@echo off
setlocal EnableExtensions EnableDelayedExpansion
rem ===========================================================================
rem  Tricky Yacht - SteamPipe upload (App 5522460 / Depot 5522461)
rem
rem  usage:  Steam\upload.bat           check the build, then upload with steamcmd
rem          Steam\upload.bat --check   check the build and write the vdf only (no upload)
rem
rem  - No password or Steam Guard code is stored here. steamcmd asks for them.
rem  - STEAM_USER  : Steam account name (asked if not set)
rem  - STEAMCMD    : path to steamcmd.exe (default: Steam\steamcmd\steamcmd.exe, then PATH)
rem  - SetLive is empty: after upload, set the build live on the "beta" branch
rem    in Steamworks by hand.
rem ===========================================================================

set "APPID=5522460"
set "DEPOTID=5522461"
set "ROOT=%~dp0"
set "BUILD=%ROOT%..\Builds\Steam\Windows"
set "OUT=%ROOT%output"
set "MODE=%~1"

echo [upload] build folder: %BUILD%
if not exist "%BUILD%\TrickyYacht.exe" (
    echo [upload] ERROR: TrickyYacht.exe not found. Run ReleaseBuild.BuildSteamWindows first.
    exit /b 1
)
if not exist "%BUILD%\build_info.txt" (
    echo [upload] ERROR: build_info.txt not found. Build with ReleaseBuild.BuildSteamWindows.
    exit /b 1
)
findstr /c:"ENABLE_DEV_KEY" "%BUILD%\build_info.txt" >nul && (
    echo [upload] ERROR: this build has ENABLE_DEV_KEY. Not a release build.
    exit /b 1
)
findstr /c:"STEAM_BUILD" "%BUILD%\build_info.txt" >nul || (
    echo [upload] ERROR: STEAM_BUILD define missing in build_info.txt.
    exit /b 1
)
if exist "%BUILD%\steam_appid.txt" (
    echo [upload] ERROR: steam_appid.txt is in the build folder. Delete it and retry.
    exit /b 1
)

set "VERSION=?"
set "COMMIT=?"
for /f "tokens=1,* delims=: " %%a in ('type "%BUILD%\build_info.txt"') do (
    if "%%a"=="version" set "VERSION=%%b"
    if "%%a"=="commit" set "COMMIT=%%b"
)
echo [upload] version %VERSION% / commit %COMMIT%
echo !COMMIT! | findstr /c:"+" >nul && echo [upload] WARNING: build was made with local changes.

rem The generated vdf files sit in Steam\output, which is at the same depth as
rem Steam\scripts, so the relative ContentRoot/BuildOutput paths stay valid.
if not exist "%OUT%" mkdir "%OUT%"
copy /y "%ROOT%scripts\depot_build_%DEPOTID%.vdf" "%OUT%\depot_build_%DEPOTID%.vdf" >nul
powershell -NoProfile -Command "(Get-Content -Raw '%ROOT%scripts\app_build_%APPID%.vdf') -replace 'Tricky Yacht v1\.0\.0 <git-hash>', 'Tricky Yacht v%VERSION% %COMMIT%' | Set-Content -NoNewline -Encoding ascii '%OUT%\app_build_%APPID%.vdf'"
if errorlevel 1 (
    echo [upload] ERROR: could not write %OUT%\app_build_%APPID%.vdf
    exit /b 1
)
echo [upload] wrote %OUT%\app_build_%APPID%.vdf
findstr /c:"\"Desc\"" "%OUT%\app_build_%APPID%.vdf"

if /i "%MODE%"=="--check" (
    echo [upload] check only. Nothing was uploaded.
    exit /b 0
)

if not defined STEAMCMD (
    if exist "%ROOT%steamcmd\steamcmd.exe" (set "STEAMCMD=%ROOT%steamcmd\steamcmd.exe") else (set "STEAMCMD=steamcmd")
)
if /i "%STEAMCMD%"=="steamcmd" (
    where steamcmd >nul 2>nul || (
        echo [upload] ERROR: steamcmd not found. Install it into %ROOT%steamcmd\ - see Steam\README.md.
        exit /b 1
    )
)
if not defined STEAM_USER set /p "STEAM_USER=Steam account name: "
if not defined STEAM_USER (
    echo [upload] ERROR: no Steam account name.
    exit /b 1
)

echo [upload] steamcmd will ask for the password and Steam Guard code.
"%STEAMCMD%" +login %STEAM_USER% +run_app_build "%OUT%\app_build_%APPID%.vdf" +quit
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
    echo [upload] ERROR: steamcmd exit code %RC%. See %OUT% logs.
    exit /b %RC%
)
echo [upload] done. In Steamworks: Builds - set this build live on the "beta" branch first.
exit /b 0
