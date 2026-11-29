@echo off
rem Build Dev, then publish the APK to Artifacts\Dev (same naming as Release).
call "%~dp0tools.cmd" build dev %*
if errorlevel 1 exit /b %ERRORLEVEL%

call "%~dp0publish-artifact.cmd" dev
exit /b %ERRORLEVEL%
