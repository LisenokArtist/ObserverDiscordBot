using Discord.WebSocket;
using DiscordBot.Core.DiscordNetExtensions;
using DiscordBot.Modules.Activity;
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
        private readonly PinterestOptions _pinterest;

        public ModuleHost(
            DiscordSocketClient client,
            SQLiteConnection sqlite,
            InteractionServiceExtended commands,
            PinterestOptions pinterest)
        {
            _client = client;
            _sqlite = sqlite;
            _commands = commands;
            _pinterest = pinterest;
        }

        public void Start()
        {
            EnsureMonitor();
            EnsurePinterest();
            EnsureActivity();
        }

        private void EnsureMonitor()
        {
            if (HasRepository<MonitorRepository>())
                return;

            var repository = new MonitorRepository(_sqlite);
            var module = new MonitorModule(_client, repository);
            _commands.AddDiscordModule(module, repository);
        }

        private void EnsurePinterest()
        {
            if (HasRepository<PinterestRepository>())
                return;

            var repository = new PinterestRepository(_sqlite);
            var module = new PinterestModule(_client, repository, _pinterest);
            _commands.AddDiscordModule(module, repository);
        }

        private void EnsureActivity()
        {
            if (HasRepository<GameActivityRepository>())
                return;

            var repository = new GameActivityRepository(_sqlite);
            var module = new GameActivityModule(_client, repository);
            _commands.AddDiscordModule(module, repository);
        }

        private bool HasRepository<TRepository>()
        {
            return _commands.DiscordModules.Any(pair => pair.Value is TRepository);
        }
    }
}
