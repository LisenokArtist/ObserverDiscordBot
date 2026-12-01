using Discord.Interactions;
using Discord.WebSocket;
using DiscordBot.Modules;

namespace DiscordBot.Core.DiscordNetExtensions
{
    public class InteractionServiceExtended : InteractionService
    {
        public IReadOnlyCollection<KeyValuePair<DiscordModuleBase, BaseController>> DiscordModules => _discordModules;
        internal readonly List<KeyValuePair<DiscordModuleBase, BaseController>> _discordModules = new();

        public InteractionServiceExtended(
            DiscordSocketClient client,
            InteractionServiceConfig? config = null) : base(client.Rest, config)
        {
        }

        internal void AddDiscordModule(DiscordModuleBase module, BaseController repository)
        {
            _discordModules.Add(new KeyValuePair<DiscordModuleBase, BaseController>(module, repository));
        }

        public TRepository GetRepository<TRepository>() where TRepository : BaseController
        {
            var repository = _discordModules
                .Select(pair => pair.Value)
                .OfType<TRepository>()
                .SingleOrDefault();

            if (repository == null)
                throw new InvalidOperationException(
                    $"Репозиторий {typeof(TRepository).Name} не запущен. Он создаётся при старте бота.");

            return repository;
        }
    }
}
