@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-AtpPreview.ps1"
if errorlevel 1 (
  echo.
  echo Nao foi possivel instalar o preview ATP.
  pause
  exit /b 1
)
echo.
pause
