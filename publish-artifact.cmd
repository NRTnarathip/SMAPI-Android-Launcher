@echo off
setlocal EnableExtensions

rem ============================================================
rem  Copy the built APK to
rem    Release: Artifacts\Release\SMAPI-Launcher-<version>-<commit>[-dirty].apk
rem    Dev:     Artifacts\Dev\SMAPI-Launcher-<version>-<buildCode>-Debug.apk
rem  Release names carry the short commit hash (and "-dirty" when the working
rem  tree had uncommitted changes at publish time); Dev keeps the versionCode
rem  suffix plus "-Debug" so the variant is visible from the file name alone.
rem
rem  Usage: publish-artifact.cmd <dev|release>
rem  Run after the matching "tools.cmd build". <buildCode> is the APK
rem  versionCode (Unix build timestamp for the launcher APK, not the
rem  SMAPI zip's git commit label), read back from the built APK with aapt.
rem  Every build gets a new build code, so the Dev output folder keeps one file
rem  per build; nothing is deleted.
rem ============================================================

set "ROOT=%~dp0"

set "TARGET=%~1"
set "LABEL="
if /i "%TARGET%"=="dev" (
    set "CONFIG=Dev"
    set "LABEL=-Debug"
) else if /i "%TARGET%"=="release" (
    set "CONFIG=Release"
    set "LABEL=-Release"
) else (
    echo [artifact] unknown target "%TARGET%" ^(expected: dev ^| release^)
    exit /b 1
)

set "APK=%ROOT%Launcher\bin\%CONFIG%\net9.0-android\abc.smapi.gameloader-Signed.apk"
if not exist "%APK%" (
    echo [artifact] APK not found: "%APK%"
    exit /b 1
)

set "SDK=%ANDROID_HOME%"
if not defined SDK set "SDK=%ANDROID_SDK_ROOT%"
if not defined SDK set "SDK=%LOCALAPPDATA%\Android\Sdk"

set "AAPT="
for /f "delims=" %%D in ('dir /b /ad /o-n "%SDK%\build-tools" 2^>nul') do (
    if not defined AAPT if exist "%SDK%\build-tools\%%D\aapt.exe" set "AAPT=%SDK%\build-tools\%%D\aapt.exe"
)
if not defined AAPT (
    echo [artifact] aapt.exe not found under "%SDK%\build-tools", APK left under its default name
    exit /b 0
)

set "BADGING=%TEMP%\smapi_launcher_badging.txt"
"%AAPT%" dump badging "%APK%" 2>nul | findstr /b "package:" > "%BADGING%"
set "APP_VERSION="
set "BUILD_CODE="
for /f "tokens=4,6 delims='" %%A in ('type "%BADGING%"') do (
    set "BUILD_CODE=%%A"
    set "APP_VERSION=%%B"
)
del "%BADGING%" >nul 2>&1

if not defined BUILD_CODE (
    echo [artifact] could not read versionCode from the APK, name left as-is
    exit /b 0
)

set "OUT_DIR=%ROOT%Artifacts\%CONFIG%"
set "COMMIT="
set "DIRTY_SUFFIX="
if /i not "%CONFIG%"=="Release" goto :name_dev
call :resolve_git
set "ARTIFACT=%OUT_DIR%\SMAPI-Launcher-%APP_VERSION%-%COMMIT%%DIRTY_SUFFIX%.apk"
goto :publish

:name_dev
set "ARTIFACT=%OUT_DIR%\SMAPI-Launcher-%APP_VERSION%-%BUILD_CODE%%LABEL%.apk"

:publish
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"
copy /y "%APK%" "%ARTIFACT%" >nul
if errorlevel 1 (
    echo [artifact] copy failed: "%ARTIFACT%"
    exit /b 1
)
echo [artifact] artifact: "%ARTIFACT%"
exit /b 0

:resolve_git
set "COMMIT="
set "DIRTY_SUFFIX="
set "GIT_SHA="
pushd "%ROOT%" >nul 2>&1
for /f "delims=" %%C in ('git rev-parse HEAD 2^>nul') do set "GIT_SHA=%%C"
for /f "delims=" %%S in ('git status --porcelain -unormal 2^>nul') do set "DIRTY_SUFFIX=-dirty"
popd
if defined GIT_SHA set "COMMIT=%GIT_SHA:~0,7%"
if not defined COMMIT set "COMMIT=nogit"
exit /b 0
