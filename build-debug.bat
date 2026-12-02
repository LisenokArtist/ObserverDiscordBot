@echo off
chcp 65001 >nul
cd /d "%~dp0"
set BUILD_CONFIGURATION=Debug
echo Сборка Debug: секция DiscordConfigurationsDebug
docker compose up --build -d
if errorlevel 1 (
  echo Сборка не удалась.
  pause
)
