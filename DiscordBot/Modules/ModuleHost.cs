using Discord.WebSocket;
using DiscordBot.Core.DiscordNetExtensions;
using DiscordBot.Modules.Monitor;
using DiscordBot.Modules.Pinterest;
using SQLite;

namespace DiscordBot.Modules
{
    /// <summary>
    /// Создаёт автономные модули один раз при старте процесса.
    /// Slash-команды модули не создают и только читают уже готовый репозиторий.
    /// </summary>
    public sealed class ModuleHost
    {
        private readonly DiscordSocketClient _client;
        private readonly SQLiteConnection _sqlite;
        private readonly InteractionServiceExtended _commands;

        public ModuleHost(
            DiscordSocketClient client,
            SQLiteConnection sqlite,
            InteractionServiceExtended commands)
        {
            _client = client;
            _sqlite = sqlite;
            _commands = commands;
        }

        public void Start()
        {
            EnsureMonitor();
            EnsurePinterest();
        }

        private void EnsureMonitor()
        {
            if (HasController<MonitorDBController>())
                return;

            var controller = new MonitorDBController(_sqlite);
            var module = new MonitorModule(_client, controller);
            _commands.AddDiscordModule(module, controller);
        }

        private void EnsurePinterest()
        {
            if (HasController<PinterestDBController>())
                return;

            var controller = new PinterestDBController(_sqlite);
            var module = new PinterestModule(_client, controller);
            _commands.AddDiscordModule(module, controller);
        }

        private bool HasController<TController>()
        {
            return _commands.DiscordModules.Any(pair => pair.Value is TController);
        }
    }
}
