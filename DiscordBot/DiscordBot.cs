using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using DiscordBot.Core;
using DiscordBot.Core.DiscordNetExtensions;
using DiscordBot.Sessions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SQLite;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DiscordBot
{
    public class DiscordBot : IAsyncDisposable
    {
        #region SQL
        public SQLiteConnection Connection { get; private set; }
        private DateTime? _connectedDate;
        public DateTime? ConnectedDate { get { return _connectedDate; } }
        #endregion

        public DiscordSocketClient Client { get; private set; }
        public InteractionService Commands { get; private set; }
        private readonly ServiceProvider _services;
        private readonly SessionHost _sessionHost;
        private readonly CancellationTokenSource _shutdown = new();

        public bool IsDisposed { get; private set; }

        public DiscordBot()
        {
            Connection = new SQLiteConnection(new SQLiteConnectionString(Path.Combine(Environment.CurrentDirectory, "DataBase.db")));
            var discordSession = new DiscordPlatformSession(GetToken());
            _sessionHost = new SessionHost(CreateSessions(discordSession));
            _services = ConfigureServices(discordSession);
            Client = discordSession.Client;
            Commands = _services.GetRequiredService<InteractionServiceExtended>();
        }

        /// <summary>
        /// Список сессий одного процесса. Следующая платформа добавляется сюда же
        /// и начинает получать те же <see cref="AppNotice"/>.
        /// </summary>
        private static IReadOnlyList<IPlatformSession> CreateSessions(DiscordPlatformSession discordSession)
        {
            return [discordSession];
        }

        private ServiceProvider ConfigureServices(DiscordPlatformSession discordSession)
        {
            return new ServiceCollection()
                .AddSingleton(x => new SQLiteConnection(new SQLiteConnectionString(Path.Combine(Environment.CurrentDirectory, "NewDataBase.db"))))
                .AddSingleton(discordSession.Client)
                .AddSingleton(x => new InteractionServiceExtended(
                    x.GetRequiredService<DiscordSocketClient>(),
                    x.GetRequiredService<SQLiteConnection>()))
                .AddSingleton<CommandHandlingService>()
                .BuildServiceProvider();
        }

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            Commands.Log += WriteCommandLog;
            Client.Ready += async () =>
            {
                await Commands.RegisterCommandsGloballyAsync(deleteMissing: true);
            };

            await _sessionHost.StartAsync(cancellationToken);
            await _services.GetRequiredService<CommandHandlingService>().InitializeAsync();
        }

        public Task PublishAsync(AppNotice notice, CancellationToken cancellationToken = default)
        {
            return _sessionHost.PublishAsync(notice, cancellationToken);
        }

        public async Task WaitForShutdownAsync()
        {
            using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => _shutdown.Cancel());
            using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => _shutdown.Cancel());
            try
            {
                await Task.Delay(Timeout.Infinite, _shutdown.Token);
            }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
            {
            }
        }

        private static Task WriteCommandLog(LogMessage message)
        {
            Console.WriteLine(message.ToString());
            return Task.CompletedTask;
        }

        public async ValueTask DisposeAsync()
        {
            if (IsDisposed)
                return;

            IsDisposed = true;
            _shutdown.Cancel();
            await _sessionHost.StopAsync();
            Connection.Dispose();
            await _services.DisposeAsync();
            _shutdown.Dispose();
        }

        private static readonly IConfiguration Configuration = LoadConfiguration();

        private static IConfiguration LoadConfiguration()
        {
            return new ConfigurationBuilder()
                .SetBasePath(FindConfigsDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
                .Build();
        }

        private static string FindConfigsDirectory()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var directory = new DirectoryInfo(start);
                for (var depth = 0; depth < 8 && directory != null; depth++)
                {
                    var candidate = Path.Combine(directory.FullName, "Configs", "appsettings.json");
                    if (File.Exists(candidate))
                        return Path.GetDirectoryName(candidate)!;

                    directory = directory.Parent;
                }
            }

            throw new InvalidOperationException(
                "Не найден Configs/appsettings.json. Скопируйте Configs/appsettings.example.json в Configs/appsettings.json и укажите токен бота.");
        }

        private static string GetToken()
        {
#if DEBUG
            var token = Configuration["DiscordConfigurationsDebug:Token"];
            if (string.IsNullOrWhiteSpace(token))
                token = Configuration["DiscordConfigurations:Token"];
#else
            var token = Configuration["DiscordConfigurations:Token"];
#endif
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException(
                    "Токен бота не задан. Укажите его в Configs/appsettings.json или в user secrets Visual Studio.");

            return token;
        }
    }
}
