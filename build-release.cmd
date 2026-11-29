@echo off
setlocal EnableExtensions

rem ============================================================
rem  Build the Release APK, then keep a copy named
rem    Artifacts\Release\SMAPI-Launcher-<version>-<buildCode>.apk
rem  (naming/copy logic lives in publish-artifact.cmd)
rem
rem  Extra args are forwarded to "dotnet build", e.g.
rem    build-release.cmd -v:n
rem ============================================================

set "ROOT=%~dp0"

call "%ROOT%tools.cmd" build release %*
if errorlevel 1 exit /b 1

call "%ROOT%publish-artifact.cmd" release
exit /b %ERRORLEVEL%
