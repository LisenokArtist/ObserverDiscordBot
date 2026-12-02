@echo off
chcp 65001 >nul
cd /d "%~dp0"
set BUILD_CONFIGURATION=Release
echo Сборка Release: секция DiscordConfigurations
docker compose up --build -d
if errorlevel 1 (
  echo Сборка не удалась.
  pause
)
