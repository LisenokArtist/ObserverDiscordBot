using Discord;
using Discord.WebSocket;
using DiscordBot.Core.DiscordNetExtensions;
using DiscordBot.Modules;
using DiscordBot.Modules.Activity;
using DiscordBot.Modules.Monitor;
using DiscordBot.Modules.Pinterest;
using SQLite;

namespace DiscordBotTests
{
    public class ModuleHostTests
    {
        [Test]
        public void Start_CreatesMonitorAndPinterestOnce()
        {
            using var sqlite = new SQLiteConnection(":memory:");
            var client = new DiscordSocketClient(new DiscordSocketConfig
            {
                GatewayIntents = GatewayIntents.Guilds
            });
            var commands = new InteractionServiceExtended(client);
            var host = new ModuleHost(client, sqlite, commands, new PinterestOptions(false));

            host.Start();
            host.Start();

            Assert.That(commands.GetRepository<MonitorRepository>(), Is.Not.Null);
            Assert.That(commands.GetRepository<PinterestRepository>(), Is.Not.Null);
            Assert.That(commands.GetRepository<GameActivityRepository>(), Is.Not.Null);
            Assert.That(commands.DiscordModules, Has.Count.EqualTo(3));
        }
    }
}
