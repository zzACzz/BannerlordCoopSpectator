@echo off
setlocal

rem Warhost launcher of the Nexus Mods package: one menu for hosting a campaign
rem or joining a co-op battle, with or without War Sails. It calls no script
rem helper: the mod prepares the campaign resources itself in a short first
rem start of the game. Put this file into the Bannerlord game root.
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
set "SHADER_CACHE=%ProgramData%\Mount and Blade II Bannerlord\Shaders\CoreShaders\D3D11"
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
set "JOIN_MODULES=Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorNavalCatalog*CoopSpectatorMapResources*CoopSpectator*NavalDLC"
goto join

:joinBase
set "CONTENT_PROFILE=Base"
set "JOIN_MODULES=Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorMapResources*CoopSpectator"

:join
rem The two CoopSpectator... resource modules are built by the mod from the
rem files of the game. The preparation start loads neither of them.
set "JOIN_ARGUMENTS=/multiplayer _MODULES_*%JOIN_MODULES%*_MODULES_"
set "PREPARE_ARGUMENTS=/multiplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectator*_MODULES_"
if "%VERIFY_ONLY%"=="1" (
  echo %JOIN_ARGUMENTS%
  exit /b 0
)
set "BANNERLORD_GAME_ROOT=%GAME_ROOT%"
set "RESULT_DIR=%TEMP%"
if defined TMP set "RESULT_DIR=%TMP%"
set "COOPSPECTATOR_LAUNCH_RESULT=%RESULT_DIR%\CoopWarhost_launch_%RANDOM%_%RANDOM%.txt"
set "COOPSPECTATOR_PREPARE="
set "PREPARED=0"
if not exist "%GAME_ROOT%\Modules\CoopSpectatorMapResources\SubModule.xml" goto prepare
if "%CONTENT_PROFILE%"=="Naval" if not exist "%GAME_ROOT%\Modules\CoopSpectatorNavalCatalog\SubModule.xml" goto prepare

:play
call :clearShaderCache
del "%COOPSPECTATOR_LAUNCH_RESULT%" >nul 2>&1
pushd "%CLIENT_BIN%"
"%GAME_EXE%" %JOIN_ARGUMENTS%
set "EXIT_CODE=%ERRORLEVEL%"
popd
call :readResult
if "%RESULT_STATE%"=="stale" goto resourcesChanged
call :clearShaderCache
if "%EXIT_CODE%"=="0" exit /b 0
echo.
echo Bannerlord exited with code %EXIT_CODE%.
pause
exit /b %EXIT_CODE%

:resourcesChanged
rem The game files changed since the resources were built, for example after
rem a game update. Build them again, once.
if "%PREPARED%"=="0" goto prepare
set "RESULT_DETAIL=The campaign resources are still out of date after their preparation."
goto prepareFailed

:prepare
set "PREPARED=1"
echo.
echo Preparing campaign resources. This happens at the first start and after a game update.
echo The game window opens and closes once, then the game starts. Please wait.
del "%COOPSPECTATOR_LAUNCH_RESULT%" >nul 2>&1
set "COOPSPECTATOR_PREPARE=%CONTENT_PROFILE%"
pushd "%CLIENT_BIN%"
"%GAME_EXE%" %PREPARE_ARGUMENTS%
popd
set "COOPSPECTATOR_PREPARE="
call :readResult
if "%RESULT_STATE%"=="prepared" goto play
goto prepareFailed

:clearShaderCache
rem The same rule as in the GitHub launcher: the cache of compiled shaders is
rem emptied before and after multiplayer with campaign modules.
if not defined ProgramData exit /b 0
if not exist "%SHADER_CACHE%\" exit /b 0
rd /s /q "%SHADER_CACHE%" >nul 2>&1
if exist "%SHADER_CACHE%\" echo [WARN] The shader cache could not be emptied. If graphics look wrong, close every copy of the game and start again.
exit /b 0

:readResult
set "RESULT_STATE="
set "RESULT_DETAIL="
if not exist "%COOPSPECTATOR_LAUNCH_RESULT%" exit /b 0
for /f "usebackq tokens=1,* delims=|" %%A in ("%COOPSPECTATOR_LAUNCH_RESULT%") do if not defined RESULT_STATE (
  set "RESULT_STATE=%%A"
  set "RESULT_DETAIL=%%B"
)
del "%COOPSPECTATOR_LAUNCH_RESULT%" >nul 2>&1
exit /b 0

:prepareFailed
echo.
echo [ERROR] Campaign resources could not be prepared. The game was not started.
if defined RESULT_DETAIL echo Reason: %RESULT_DETAIL%
if not defined RESULT_STATE if not defined RESULT_DETAIL echo The game closed before the mod reported a result. Check that Steam is running and that the mod is installed completely.
echo What to do: close every running copy of Bannerlord, verify the game files in Steam, then start Warhost.cmd again.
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
