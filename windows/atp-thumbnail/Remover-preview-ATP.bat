@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Uninstall-AtpPreview.ps1"
if errorlevel 1 (
  echo.
  echo Nao foi possivel remover o preview ATP.
  pause
  exit /b 1
)
echo.
pause
