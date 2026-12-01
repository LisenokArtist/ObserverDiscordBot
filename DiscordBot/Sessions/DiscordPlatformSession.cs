using Discord;
using Discord.WebSocket;

namespace DiscordBot.Sessions
{
    /// <summary>
    /// Сессия Discord: шлюз бота и доставка сообщений о работе приложения в журнал процесса.
    /// Канал на сервере для этих сообщений появится вместе с настройкой, без смены контракта сессии.
    /// </summary>
    public sealed class DiscordPlatformSession : IPlatformSession
    {
        private readonly string _token;
        private int _started;

        public DiscordPlatformSession(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException(
                    "Токен бота не задан. Укажите его в Configs/appsettings.json или в user secrets Visual Studio.");

            _token = token;
            Client = new DiscordSocketClient(new DiscordSocketConfig
            {
                MessageCacheSize = 100,
                AlwaysDownloadUsers = true,
                HandlerTimeout = 10000,
                LogLevel = LogSeverity.Info,
                GatewayIntents = GatewayIntents.All,
            });
        }

        public string PlatformName => "Discord";

        public DiscordSocketClient Client { get; }

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Client.Log += WriteLog;
            await Client.LoginAsync(TokenType.Bot, _token);
            await Client.StartAsync();
            Volatile.Write(ref _started, 1);
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _started, 0) == 0)
                return;

            cancellationToken.ThrowIfCancellationRequested();
            Client.Log -= WriteLog;
            await Client.StopAsync();
        }

        public Task PublishAsync(AppNotice notice, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = $"[{PlatformName}] {notice.Level}: {notice.Summary}";
            if (!string.IsNullOrWhiteSpace(notice.Detail))
                line += $"{Environment.NewLine}{notice.Detail}";

            Console.WriteLine(line);
            return Task.CompletedTask;
        }

        private static Task WriteLog(LogMessage message)
        {
            Console.WriteLine(message.ToString());
            return Task.CompletedTask;
        }
    }
}
