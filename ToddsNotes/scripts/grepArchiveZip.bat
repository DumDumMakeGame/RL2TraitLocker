@echo off
setlocal EnableExtensions
if "%~1"=="" (
  echo Usage: %~nx0 VERSION
  echo Example: %~nx0 1.0.156
  exit /b 1
)

set "ARCHIVE=C:\Users\[USER]\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad\files\docs\v100-traitlocker\archive\zips"
set "ZIP=RL2_TraitLocker_v%~1.zip"

if not exist "%ARCHIVE%\" (
  echo Archive folder missing: %ARCHIVE%
  exit /b 2
)

dir /b "%ARCHIVE%\*.zip" | grep -F -x "%ZIP%"
if errorlevel 1 (
  echo missing %ZIP%
  exit /b 1
)

for %%F in ("%ARCHIVE%\%ZIP%") do echo present %%~fF size=%%~zF
exit /b 0
