@echo off
setlocal

rem Warhost launcher: one menu for hosting a campaign or joining a co-op battle,
rem with or without War Sails. Put this file into the Bannerlord game root.
rem Usage: Warhost.cmd [1^|2^|3^|4] [--verify-only]

set "GAME_ROOT=%~dp0"
if "%GAME_ROOT:~-1%"=="\" set "GAME_ROOT=%GAME_ROOT:~0,-1%"
if exist "%GAME_ROOT%\bin\Win64_Shipping_Client\Bannerlord.exe" goto rootFound
if defined BANNERLORD_GAME_ROOT set "GAME_ROOT=%BANNERLORD_GAME_ROOT%"
if exist "%GAME_ROOT%\bin\Win64_Shipping_Client\Bannerlord.exe" goto rootFound
set "GAME_ROOT=%ProgramFiles(x86)%\Steam\steamapps\common\Mount & Blade II Bannerlord"
:rootFound

set "CLIENT_BIN=%GAME_ROOT%\bin\Win64_Shipping_Client"
set "GAME_EXE=%CLIENT_BIN%\Bannerlord.exe"
set "COOP_ROOT=%GAME_ROOT%\Modules\CoopSpectator"
set "PROFILE_HELPER=%COOP_ROOT%\CoopPrepareContentProfile.ps1"
set "SHADER_CACHE_SWITCH=%COOP_ROOT%\CoopShaderCacheModeSwitch.ps1"
set "INTERACTIVE=0"
set "VERIFY_ONLY=0"
set "NAVAL_INSTALLED=0"
if exist "%GAME_ROOT%\Modules\NavalDLC\SubModule.xml" set "NAVAL_INSTALLED=1"

if not exist "%GAME_EXE%" goto missingGame
if not exist "%GAME_ROOT%\Modules\Multiplayer\SubModule.xml" goto missingMultiplayer
if not exist "%COOP_ROOT%\SubModule.xml" goto missingMod
if not exist "%COOP_ROOT%\bin\Win64_Shipping_Client\CoopSpectator.dll" goto missingMod
if not exist "%COOP_ROOT%\bin\Win64_Shipping_Client\0Harmony.dll" goto missingMod

set "SELECTION=%~1"
if /i "%~2"=="--verify-only" set "VERIFY_ONLY=1"
if not "%~2"=="" if "%VERIFY_ONLY%"=="0" goto usage
if not "%SELECTION%"=="" goto dispatch

set "INTERACTIVE=1"
set "NAVAL_NOTE="
if "%NAVAL_INSTALLED%"=="0" set "NAVAL_NOTE=  (War Sails is not installed)"
echo.
echo   Coop Warhost - Bannerlord co-op campaign battles
echo.
echo   1. Host a campaign - base game
echo   2. Host a campaign - War Sails%NAVAL_NOTE%
echo   3. Join a co-op battle - base game
echo   4. Join a co-op battle - War Sails%NAVAL_NOTE%
echo.
echo   Everyone in one session must pick the same content: base game or War Sails.
echo.
choice /c 1234 /n /m "Choose 1-4: "
if errorlevel 255 exit /b 1
set "SELECTION=%ERRORLEVEL%"

:dispatch
if "%SELECTION%"=="1" goto hostBase
if "%SELECTION%"=="2" goto hostNaval
if "%SELECTION%"=="3" goto joinBase
if "%SELECTION%"=="4" goto joinNaval
goto usage

:hostNaval
if "%NAVAL_INSTALLED%"=="0" goto missingNaval
set "HOST_MODULES=Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*NavalDLC"
goto host

:hostBase
set "HOST_MODULES=Native*SandBoxCore*CustomBattle*Sandbox*StoryMode"

:host
rem The official Multiplayer module and the mod must be the last two modules.
set "HOST_ARGUMENTS=/singleplayer _MODULES_*%HOST_MODULES%*Multiplayer*CoopSpectator*_MODULES_"
if "%VERIFY_ONLY%"=="1" (
  echo %HOST_ARGUMENTS%
  exit /b 0
)
set "BANNERLORD_GAME_ROOT=%GAME_ROOT%"
start "" /d "%CLIENT_BIN%" "%GAME_EXE%" %HOST_ARGUMENTS%
exit /b %ERRORLEVEL%

:joinNaval
if "%NAVAL_INSTALLED%"=="0" goto missingNaval
set "CONTENT_PROFILE=Naval"
goto join

:joinBase
set "CONTENT_PROFILE=Base"

:join
if not exist "%PROFILE_HELPER%" goto missingMod
if "%VERIFY_ONLY%"=="1" (
  echo /multiplayer with the module list of CoopPrepareContentProfile.ps1 -ContentProfile %CONTENT_PROFILE%
  exit /b 0
)
set "PROFILE_ARGS=%TEMP%\CoopSpectator_modules_%RANDOM%_%RANDOM%.txt"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%PROFILE_HELPER%" -GameRoot "%GAME_ROOT%" -OutputPath "%PROFILE_ARGS%" -ContentProfile "%CONTENT_PROFILE%"
if errorlevel 1 goto prepareFailed
set /p "MODULES_ARG="<"%PROFILE_ARGS%"
del "%PROFILE_ARGS%" >nul 2>&1
if not defined MODULES_ARG goto prepareFailed
set "BANNERLORD_GAME_ROOT=%GAME_ROOT%"
pushd "%CLIENT_BIN%"
if exist "%SHADER_CACHE_SWITCH%" (
  powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%SHADER_CACHE_SWITCH%" -Phase RunMultiplayer -GameExecutable "%GAME_EXE%" -GameArguments "/multiplayer %MODULES_ARG%" -GameWorkingDirectory "%CLIENT_BIN%"
) else (
  "%GAME_EXE%" /multiplayer %MODULES_ARG%
)
set "EXIT_CODE=%ERRORLEVEL%"
popd
if "%EXIT_CODE%"=="0" exit /b 0
echo.
echo Bannerlord exited with code %EXIT_CODE%.
pause
exit /b %EXIT_CODE%

:prepareFailed
echo [ERROR] Campaign resource preparation failed. The game was not started.
pause
exit /b 1

:usage
echo Usage: %~nx0 [1^|2^|3^|4] [--verify-only]
echo   1 = host, base game    2 = host, War Sails
echo   3 = join, base game    4 = join, War Sails
exit /b 2

:missingNaval
echo [ERROR] War Sails is not installed in "%GAME_ROOT%".
if "%INTERACTIVE%"=="1" pause
exit /b 1

:missingGame
echo [ERROR] Bannerlord.exe was not found.
echo Put this file into the Mount ^& Blade II Bannerlord game root, or set BANNERLORD_GAME_ROOT.
echo Checked: "%GAME_EXE%"
pause
exit /b 1

:missingMultiplayer
echo [ERROR] The official Multiplayer module is missing in "%GAME_ROOT%\Modules".
echo Verify the game files in Steam.
pause
exit /b 1

:missingMod
echo [ERROR] The Coop Warhost client module is missing or incomplete.
echo Expected: "%COOP_ROOT%"
echo Extract the complete client archive into the game root.
pause
exit /b 1
