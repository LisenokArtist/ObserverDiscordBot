using DiscordBot.Entities.Activity;
using SQLite;

namespace DiscordBot.Modules.Activity
{
    public class GameActivityRepository : BaseController<GameSessionModel, GameActivitySettingsModel>
    {
        public GameActivityRepository(SQLiteConnection connection) : base(connection)
        {
            lock (SqliteGate.Sync)
            {
                _connection.Execute(
                    "create index if not exists IX_GameSessions_Guild_User on GameSessions (GuildId, UserId, IsOpen)");
            }
        }

        public GameActivitySettingsModel? GetSettings(ulong guildId)
        {
            var guild = guildId.ToString();
            lock (SqliteGate.Sync)
            {
                return _connection.Table<GameActivitySettingsModel>()
                    .Where(row => row.GuildId == guild)
                    .FirstOrDefault();
            }
        }

        public GameActivitySettingsModel SaveSettings(ulong guildId, string guildName, bool enabled, int launchGapMinutes)
        {
            lock (SqliteGate.Sync)
            {
                var guild = guildId.ToString();
                var settings = _connection.Table<GameActivitySettingsModel>()
                    .Where(row => row.GuildId == guild)
                    .FirstOrDefault();
                var now = DateTime.UtcNow;
                if (settings == null)
                {
                    settings = new GameActivitySettingsModel
                    {
                        GuildId = guild,
                        GuildName = guildName,
                        Enabled = enabled,
                        LaunchGapMinutes = GameActivityLimits.ClampGap(launchGapMinutes),
                        CreatedDate = now,
                        UpdatedDate = now
                    };
                    _connection.Insert(settings);
                    return settings;
                }

                settings.GuildName = guildName;
                settings.Enabled = enabled;
                settings.LaunchGapMinutes = GameActivityLimits.ClampGap(launchGapMinutes);
                settings.UpdatedDate = now;
                _connection.Update(settings);
                return settings;
            }
        }

        public GameSessionModel? GetOpenSession(string guildId, string userId)
        {
            lock (SqliteGate.Sync)
            {
                var session = _connection.Table<GameSessionModel>()
                    .Where(row => row.GuildId == guildId && row.UserId == userId && row.IsOpen)
                    .FirstOrDefault();
                return Normalize(session);
            }
        }

        public List<GameSessionModel> GetOpenSessions(string guildId)
        {
            lock (SqliteGate.Sync)
            {
                return _connection.Table<GameSessionModel>()
                    .Where(row => row.GuildId == guildId && row.IsOpen)
                    .ToList()
                    .Select(Normalize)
                    .ToList()!;
            }
        }

        public List<GameSessionModel> GetByGuild(string guildId)
        {
            lock (SqliteGate.Sync)
            {
                return _connection.Table<GameSessionModel>()
                    .Where(row => row.GuildId == guildId)
                    .ToList()
                    .Select(Normalize)
                    .ToList()!;
            }
        }

        public void InsertSession(GameSessionModel session)
        {
            lock (SqliteGate.Sync)
            {
                session.CreatedDate = DateTime.UtcNow;
                session.UpdatedDate = session.CreatedDate;
                _connection.Insert(session);
            }
        }

        public void UpdateSession(GameSessionModel session)
        {
            lock (SqliteGate.Sync)
            {
                session.UpdatedDate = DateTime.UtcNow;
                _connection.Update(session);
            }
        }

        private static GameSessionModel? Normalize(GameSessionModel? session)
        {
            if (session == null)
                return null;

            session.StartedAt = AsUtc(session.StartedAt);
            session.LastSeenAt = AsUtc(session.LastSeenAt);
            session.EndedAt = session.EndedAt is DateTime ended ? AsUtc(ended) : null;
            session.DroppedAt = session.DroppedAt is DateTime dropped ? AsUtc(dropped) : null;
            return session;
        }

        private static DateTime AsUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
    }
}
