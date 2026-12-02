# BUILD_CONFIGURATION=Debug читает DiscordConfigurationsDebug.
# BUILD_CONFIGURATION=Release читает DiscordConfigurations.
# По умолчанию Debug, чтобы docker compose up --build не брал релизный токен.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
ARG BUILD_CONFIGURATION=Debug
RUN case "$BUILD_CONFIGURATION" in Debug|Release) ;; *) echo "BUILD_CONFIGURATION должен быть Debug или Release" >&2; exit 1 ;; esac \
 && dotnet publish DiscordBot/DiscordBot.csproj -c "$BUILD_CONFIGURATION" -r linux-x64 --self-contained false -o /app

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app
COPY --from=build /app .
WORKDIR /data
ENTRYPOINT ["dotnet", "/app/DiscordBot.dll"]
