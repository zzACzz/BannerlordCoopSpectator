@echo off
setlocal

set "gameRoot=%BANNERLORD_GAME_ROOT%"
if not defined gameRoot set "gameRoot=%ProgramFiles(x86)%\Steam\steamapps\common\Mount & Blade II Bannerlord"
set "clientBin=%gameRoot%\bin\Win64_Shipping_Client"
set "modules=Native*SandBoxCore*CustomBattle*Sandbox*StoryMode"
set "launchOption=%~2"

if /i "%~1"=="base" goto launch
if /i "%~1"=="naval" goto naval
if not "%~1"=="" goto usage

choice /c BN /n /m "[B] Base campaign  [N] War Sails campaign: "
if errorlevel 255 exit /b 1
if errorlevel 2 goto naval
if errorlevel 1 goto launch
exit /b 1

:naval
if not exist "%gameRoot%\Modules\NavalDLC\SubModule.xml" goto missingFiles
set "modules=%modules%*NavalDLC"
if /i "%launchOption%"=="--raid" (
    set "COOPSPECTATOR_HOST_NAVAL_RAID=1"
    set "launchOption=%~3"
    set "raidRequested=1"
)

:launch
if not exist "%clientBin%\Bannerlord.exe" goto missingFiles
if not exist "%gameRoot%\Modules\Multiplayer\SubModule.xml" goto missingFiles
if not exist "%gameRoot%\Modules\CoopSpectator\SubModule.xml" goto missingFiles
set "arguments=/singleplayer _MODULES_*%modules%*Multiplayer*CoopSpectator*_MODULES_"
if /i "%launchOption%"=="--verify-only" (
    if "%raidRequested%"=="1" echo COOPSPECTATOR_HOST_NAVAL_RAID=1
    echo %arguments%
    exit /b 0
)
if not "%launchOption%"=="" goto usage
start "" /d "%clientBin%" "%clientBin%\Bannerlord.exe" %arguments%
exit /b %errorlevel%

:usage
echo Usage: %~nx0 [base^|naval [--raid]] [--verify-only]
exit /b 2

:missingFiles
echo Required game or module files are missing under "%gameRoot%".
echo Set BANNERLORD_GAME_ROOT if Bannerlord is installed in another Steam library.
if "%~1"=="" pause
exit /b 1
