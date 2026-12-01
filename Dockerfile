# Сборка только Debug: в Release код читает DiscordConfigurations и релизный токен.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish DiscordBot/DiscordBot.csproj -c Debug -r linux-x64 --self-contained false -o /app

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app
COPY --from=build /app .
WORKDIR /data
ENTRYPOINT ["dotnet", "/app/DiscordBot.dll"]
