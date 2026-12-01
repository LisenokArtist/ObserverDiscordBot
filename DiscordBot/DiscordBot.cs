using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using System.Reflection;
using SQLite;
using Discord.Interactions;
using Microsoft.Extensions.DependencyInjection;
using DiscordBot.Core;
using DiscordBot.Core.DiscordNetExtensions;

namespace DiscordBot
{
    public class DiscordBot : IDisposable
    {
        #region SQL
        public SQLiteConnection Connection { get; private set; }
        private DateTime? _connectedDate;
        public DateTime? ConnectedDate { get { return _connectedDate; } }
        #endregion

        public DiscordSocketClient Client { get; private set; }
        public InteractionService Commands { get; private set; }
        private ServiceProvider _services;

        private readonly DiscordSocketConfig _config = new DiscordSocketConfig
        {
            MessageCacheSize = 100,
            AlwaysDownloadUsers = true,
            HandlerTimeout = 10000,
            LogLevel = LogSeverity.Info,
            GatewayIntents = GatewayIntents.All,
        };

        public bool IsDisposed { get; private set; }

        #region Contructor
        public DiscordBot()
        {
            InitializeDataBase();
            InitializeAsync();
        }

        private ServiceProvider ConfigureServices()
        {
            return new ServiceCollection()
                .AddSingleton(x => new SQLiteConnection(new SQLiteConnectionString(Path.Combine(Environment.CurrentDirectory, "NewDataBase.db"))))
                .AddSingleton(x => new DiscordSocketClient(_config))
                .AddSingleton(x => new InteractionServiceExtended(
                    x.GetRequiredService<DiscordSocketClient>(), 
                    x.GetRequiredService<SQLiteConnection>()))
                .AddSingleton<CommandHandlingService>()
                .BuildServiceProvider();
        }

        private void InitializeDataBase()
        {
            Connection = new SQLiteConnection(new SQLiteConnectionString(Path.Combine(Environment.CurrentDirectory, "DataBase.db")));
        }

        private async Task InitializeAsync()
        {
            _services = ConfigureServices();
            Client = _services.GetRequiredService<DiscordSocketClient>();
            Commands = _services.GetRequiredService<InteractionServiceExtended>();

            Client.Log += Client_Log;
            Commands.Log += Client_Log;

            Client.Ready += async () =>
            {
                await Commands.RegisterCommandsGloballyAsync(deleteMissing: true);
            };

            var token = GetToken();
            await Client.LoginAsync(TokenType.Bot, token);
            await Client.StartAsync();
            await _services.GetRequiredService<CommandHandlingService>().InitializeAsync();
        }
        #endregion

        private Task Client_Log(LogMessage arg)
        {
            Console.WriteLine(arg.ToString());
            return Task.CompletedTask;
        }

        public async void Dispose()
        {
            if (IsDisposed) return;

            await Client.StopAsync();
            Client.Dispose();
            
            Connection.Dispose();

            IsDisposed = true;
        }

        private static readonly IConfiguration Configuration = LoadConfiguration();

        private static IConfiguration LoadConfiguration()
        {
            var configsDirectory = FindConfigsDirectory();
            var configurationBuilder = new ConfigurationBuilder()
                .SetBasePath(configsDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);

#if DEBUG
            if (DevelopmentTokenIsSet(configsDirectory))
                configurationBuilder.AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false);
#endif

            var configuration = configurationBuilder
                .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
                .Build();

            return configuration;
        }

        private static bool DevelopmentTokenIsSet(string configsDirectory)
        {
            var path = Path.Combine(configsDirectory, "appsettings.Development.json");
            if (!File.Exists(path))
                return false;

            var token = new ConfigurationBuilder()
                .AddJsonFile(path, optional: false)
                .Build()["DiscordConfigurationsDebug:Token"];

            return !string.IsNullOrWhiteSpace(token);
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
