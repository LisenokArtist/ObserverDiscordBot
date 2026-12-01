using DiscordBot.Entities.Activity;

namespace DiscordBot.Modules.Activity
{
    public sealed class GameActivityTracker
    {
        private readonly GameActivityRepository _repository;
        private readonly Func<DateTime> _utcNow;

        public GameActivityTracker(GameActivityRepository repository, Func<DateTime>? utcNow = null)
        {
            _repository = repository;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public void OnPresence(string guildId, ActivityUser user)
        {
            lock (SqliteGate.Sync)
            {
                var now = _utcNow();
                var session = _repository.GetOpenSession(guildId, user.UserId);
                if (user.Game == null)
                {
                    if (session == null || session.DroppedAt != null)
                        return;

                    session.DroppedAt = now;
                    _repository.UpdateSession(session);
                    return;
                }

                if (session == null)
                {
                    Open(guildId, user, user.Game, startConfirmed: true, now);
                    return;
                }

                if (session.GameKey == user.Game.Key)
                {
                    session.DroppedAt = null;
                    Touch(session, user, now);
                    return;
                }

                var end = session.DroppedAt ?? now;
                Close(session, end, endConfirmed: true);
                Open(guildId, user, user.Game, startConfirmed: true, now);
            }
        }

        public void Tick(IReadOnlyList<ActivityGuild> guilds)
        {
            lock (SqliteGate.Sync)
            {
                var now = _utcNow();
                foreach (var guild in guilds)
                    TickGuild(guild, now);
            }
        }

        public void Reconcile(IReadOnlyList<ActivityGuild> guilds)
        {
            lock (SqliteGate.Sync)
            {
                var now = _utcNow();
                foreach (var guild in guilds)
                    ReconcileGuild(guild, now);
            }
        }

        public void StopGuild(string guildId)
        {
            lock (SqliteGate.Sync)
            {
                foreach (var session in _repository.GetOpenSessions(guildId))
                    Close(session, session.LastSeenAt, endConfirmed: false);
            }
        }

        private void TickGuild(ActivityGuild guild, DateTime now)
        {
            var users = guild.Users.ToDictionary(user => user.UserId);
            foreach (var session in _repository.GetOpenSessions(guild.GuildId))
            {
                if (!users.TryGetValue(session.UserId, out var user))
                {
                    if (session.DroppedAt != null && now - session.DroppedAt.Value >= GameActivityLimits.PresenceGrace)
                        Close(session, session.DroppedAt.Value, endConfirmed: true);
                    continue;
                }

                if (user.Game != null && user.Game.Key == session.GameKey)
                {
                    session.DroppedAt = null;
                    Touch(session, user, now);
                    continue;
                }

                if (session.DroppedAt == null)
                {
                    session.DroppedAt = now;
                    _repository.UpdateSession(session);
                    continue;
                }

                if (now - session.DroppedAt.Value >= GameActivityLimits.PresenceGrace)
                    Close(session, session.DroppedAt.Value, endConfirmed: true);
            }

            foreach (var user in guild.Users)
            {
                if (user.Game == null)
                    continue;
                if (_repository.GetOpenSession(guild.GuildId, user.UserId) != null)
                    continue;

                Open(guild.GuildId, user, user.Game, startConfirmed: false, now);
            }
        }

        private void ReconcileGuild(ActivityGuild guild, DateTime now)
        {
            var playing = guild.Users
                .Where(user => user.Game != null)
                .ToDictionary(user => user.UserId);

            foreach (var session in _repository.GetOpenSessions(guild.GuildId))
            {
                playing.TryGetValue(session.UserId, out var user);
                var sameGame = user?.Game != null && user.Game.Key == session.GameKey;
                if (session.DroppedAt != null && !sameGame)
                    Close(session, session.DroppedAt.Value, endConfirmed: true);
                else
                    Close(session, session.LastSeenAt, endConfirmed: false);

                if (user?.Game == null)
                    continue;

                Open(guild.GuildId, user, user.Game, startConfirmed: false, now);
                playing.Remove(session.UserId);
            }

            foreach (var user in playing.Values)
                Open(guild.GuildId, user, user.Game!, startConfirmed: false, now);
        }

        private void Open(string guildId, ActivityUser user, ObservedGame game, bool startConfirmed, DateTime now)
        {
            _repository.InsertSession(new GameSessionModel
            {
                GuildId = guildId,
                UserId = user.UserId,
                UserName = user.UserName,
                GameKey = game.Key,
                GameName = game.Name,
                StartedAt = now,
                LastSeenAt = now,
                StartConfirmed = startConfirmed,
                EndConfirmed = false,
                IsOpen = true,
                DurationSeconds = 0,
                PartySize = game.PartySize
            });
        }

        private void Touch(GameSessionModel session, ActivityUser user, DateTime now)
        {
            session.UserName = user.UserName;
            session.GameName = user.Game?.Name ?? session.GameName;
            session.LastSeenAt = now;
            session.DurationSeconds = Seconds(session.StartedAt, now);
            if (user.Game?.PartySize is int party)
                session.PartySize = Math.Max(session.PartySize ?? 0, party);
            _repository.UpdateSession(session);
        }

        private void Close(GameSessionModel session, DateTime end, bool endConfirmed)
        {
            session.IsOpen = false;
            session.DroppedAt = null;
            session.EndConfirmed = endConfirmed;
            session.EndedAt = end;
            session.LastSeenAt = end;
            session.DurationSeconds = Seconds(session.StartedAt, end);
            _repository.UpdateSession(session);
        }

        private static long Seconds(DateTime start, DateTime end)
        {
            var span = end - start;
            if (span < TimeSpan.Zero)
                return 0;
            return (long)span.TotalSeconds;
        }
    }
}
