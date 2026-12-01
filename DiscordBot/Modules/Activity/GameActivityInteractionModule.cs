using Discord;
using Discord.Interactions;
using DiscordBot.Core;
using DiscordBot.Entities.Activity;

namespace DiscordBot.Modules.Activity
{
    public class GameActivityInteractionModule : InteractionModuleBase<SocketInteractionContext>
    {
        private readonly CommandHandlingService _handler;

        public GameActivityInteractionModule(CommandHandlingService handler)
        {
            _handler = handler;
        }

        [DefaultMemberPermissions(GuildPermission.Administrator)]
        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity", "Включает или выключает сбор игровой активности на сервере")]
        public async Task Activity(bool enabled)
        {
            var module = FindModule();
            module.SetEnabled(Context.Guild.Id, Context.Guild.Name, enabled);
            var gap = module.Repository.GetSettings(Context.Guild.Id)?.LaunchGapMinutes
                ?? GameActivityLimits.DefaultLaunchGapMinutes;
            var text = enabled
                ? $"Сбор игровой активности включён. Новый запуск той же игры — после {gap} мин."
                : "Сбор игровой активности выключен.";
            await RespondAsync(text, ephemeral: true);
        }

        [DefaultMemberPermissions(GuildPermission.Administrator)]
        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity-gap", "Минуты до нового запуска той же игры тем же игроком")]
        public async Task ActivityGap([MinValue(GameActivityLimits.MinLaunchGapMinutes), MaxValue(GameActivityLimits.MaxLaunchGapMinutes)] int minutes)
        {
            var module = FindModule();
            module.SetLaunchGap(Context.Guild.Id, Context.Guild.Name, minutes);
            await RespondAsync($"Новый запуск той же игры считается после {GameActivityLimits.ClampGap(minutes)} мин.", ephemeral: true);
        }

        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity-popular", "Самая популярная игра за текущие сутки UTC")]
        public async Task Popular()
        {
            var repository = FindModule().Repository;
            var now = DateTime.UtcNow;
            var day = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
            var gap = repository.GetSettings(Context.Guild.Id)?.LaunchGapMinutes ?? GameActivityLimits.DefaultLaunchGapMinutes;
            var game = GameActivityStats.Popular(repository.GetByGuild(Context.Guild.Id.ToString()), day, now, gap);
            await RespondAsync(GameActivityText.Popular(game, gap));
        }

        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity-longest", "Самая длинная непрерывная игровая сессия")]
        public async Task Longest()
        {
            var now = DateTime.UtcNow;
            var session = GameActivityStats.Longest(FindModule().Repository.GetByGuild(Context.Guild.Id.ToString()), now);
            await RespondAsync(GameActivityText.Longest(session, now));
        }

        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity-recent", "Недавние игровые сессии сервера")]
        public async Task Recent()
        {
            var now = DateTime.UtcNow;
            var sessions = FindModule().Repository.GetByGuild(Context.Guild.Id.ToString())
                .OrderByDescending(session => session.StartedAt)
                .Take(8)
                .ToList();
            await RespondAsync(GameActivityText.Recent(sessions, now));
        }

        [CommandContextType(InteractionContextType.Guild)]
        [SlashCommand("activity-new", "Игры, впервые замеченные на сервере за 7 дней")]
        public async Task NewGames()
        {
            var games = GameActivityStats.NewGames(FindModule().Repository.GetByGuild(Context.Guild.Id.ToString()), DateTime.UtcNow, 8);
            await RespondAsync(GameActivityText.NewGames(games));
        }

        private GameActivityModule FindModule()
        {
            return _handler._commands.DiscordModules
                .Select(pair => pair.Key)
                .OfType<GameActivityModule>()
                .Single();
        }
    }
}
