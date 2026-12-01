using Discord;
using Discord.WebSocket;
using DiscordBot.Entities.Activity;

namespace DiscordBot.Modules.Activity
{
    public class GameActivityModule : DiscordModuleBase
    {
        private readonly GameActivityRepository _repository;
        private readonly GameActivityTracker _tracker;
        private readonly Timer _timer;

        public GameActivityModule(DiscordSocketClient client, GameActivityRepository repository) : base(client, repository)
        {
            _repository = repository;
            _tracker = new GameActivityTracker(repository);
            _client.PresenceUpdated += OnPresence;
            _client.Ready += OnReady;
            _timer = new Timer(_ => Safe(Tick), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        }

        internal GameActivityRepository Repository => _repository;

        internal void SetEnabled(ulong guildId, string guildName, bool enabled)
        {
            var current = _repository.GetSettings(guildId);
            var gap = current?.LaunchGapMinutes ?? GameActivityLimits.DefaultLaunchGapMinutes;
            _repository.SaveSettings(guildId, guildName, enabled, gap);
            if (!enabled)
                _tracker.StopGuild(guildId.ToString());
        }

        internal void SetLaunchGap(ulong guildId, string guildName, int minutes)
        {
            var current = _repository.GetSettings(guildId);
            var enabled = current?.Enabled ?? false;
            _repository.SaveSettings(guildId, guildName, enabled, minutes);
        }

        private Task OnReady()
        {
            Safe(Reconcile);
            return Task.CompletedTask;
        }

        private Task OnPresence(SocketUser user, SocketPresence before, SocketPresence after)
        {
            Safe(() =>
            {
                if (user.IsBot)
                    return;

                var activityUser = new ActivityUser(user.Id.ToString(), user.Username, ReadGame(after.Activities));
                foreach (var guild in user.MutualGuilds)
                {
                    var settings = _repository.GetSettings(guild.Id);
                    if (settings is not { Enabled: true })
                        continue;

                    _tracker.OnPresence(guild.Id.ToString(), activityUser);
                }
            });
            return Task.CompletedTask;
        }

        private void Tick()
        {
            _tracker.Tick(EnabledGuilds());
        }

        private void Reconcile()
        {
            _tracker.Reconcile(EnabledGuilds());
        }

        private List<ActivityGuild> EnabledGuilds()
        {
            var guilds = new List<ActivityGuild>();
            foreach (var guild in _client.Guilds)
            {
                var settings = _repository.GetSettings(guild.Id);
                if (settings is not { Enabled: true })
                    continue;

                guilds.Add(Snapshot(guild));
            }

            return guilds;
        }

        private static ActivityGuild Snapshot(SocketGuild guild)
        {
            var users = new List<ActivityUser>();
            foreach (var user in guild.Users)
            {
                if (user.IsBot)
                    continue;

                users.Add(new ActivityUser(user.Id.ToString(), user.Username, ReadGame(user.Activities)));
            }

            return new ActivityGuild(guild.Id.ToString(), users);
        }

        public static ObservedGame? ReadGame(IEnumerable<IActivity>? activities)
        {
            var playing = activities?.FirstOrDefault(activity =>
                activity.Type == ActivityType.Playing && !string.IsNullOrWhiteSpace(activity.Name));
            if (playing == null)
                return null;

            var name = playing.Name.Trim();
            var key = "name:" + name.ToLowerInvariant();
            int? party = null;
            if (playing is RichGame rich)
            {
                if (rich.ApplicationId != 0)
                    key = "app:" + rich.ApplicationId;
                party = ReadPartySize(rich);
            }

            return new ObservedGame(key, name, party);
        }

        private static int? ReadPartySize(RichGame rich)
        {
            if (rich.Party?.Capacity is not long size || size <= 0 || size > int.MaxValue)
                return null;

            return (int)size;
        }

        private static void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }
    }
}
