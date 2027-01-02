@echo off
REM  Starts the scowl-nest program of this checkout, and builds it the first time. AGENTS.md says how to use it.
setlocal
set "PROGRAM=%~dp0Tool\ScOWL.Nest.Console\bin\Release\net10.0\scowl-nest.dll"
if not exist "%PROGRAM%" dotnet build "%~dp0Tool\ScOWL.Nest.Console" -c Release -v quiet --nologo 1>&2 || exit /b 1
dotnet "%PROGRAM%" %*
exit /b %ERRORLEVEL%
