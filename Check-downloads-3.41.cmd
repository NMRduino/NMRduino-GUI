@echo off
setlocal
cd /d "%~dp0" || exit /b 1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "tools\release\Release.ps1" -Mode Verify
if errorlevel 1 (
 echo Step failed. Review the message above.
 pause
 exit /b 1
)
pause
