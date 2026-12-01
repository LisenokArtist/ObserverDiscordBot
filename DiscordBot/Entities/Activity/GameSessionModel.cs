using DiscordBot.Entities.Base;

namespace DiscordBot.Entities.Activity
{
    [SQLite.Table("GameSessions")]
    public class GameSessionModel : DataEntityBase
    {
        public string GuildId { get; set; } = string.Empty;

        public string UserId { get; set; } = string.Empty;

        public string UserName { get; set; } = string.Empty;

        public string GameKey { get; set; } = string.Empty;

        public string GameName { get; set; } = string.Empty;

        public DateTime StartedAt { get; set; }

        public DateTime? EndedAt { get; set; }

        public DateTime LastSeenAt { get; set; }

        public DateTime? DroppedAt { get; set; }

        public long DurationSeconds { get; set; }

        public bool StartConfirmed { get; set; }

        public bool EndConfirmed { get; set; }

        public bool IsOpen { get; set; }

        public int? PartySize { get; set; }
    }
}
