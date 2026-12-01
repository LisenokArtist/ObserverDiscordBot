using DiscordBot.Entities.Base;

namespace DiscordBot.Entities.Activity
{
    [SQLite.Table("GameActivitySettings")]
    public class GameActivitySettingsModel : GuildBase
    {
        public bool Enabled { get; set; }

        public int LaunchGapMinutes { get; set; } = GameActivityLimits.DefaultLaunchGapMinutes;
    }

    public static class GameActivityLimits
    {
        public const int DefaultLaunchGapMinutes = 2;
        public const int MinLaunchGapMinutes = 1;
        public const int MaxLaunchGapMinutes = 5;
        public static readonly TimeSpan PresenceGrace = TimeSpan.FromMinutes(1);
        public static readonly TimeSpan NewGameWindow = TimeSpan.FromDays(7);

        public static int ClampGap(int minutes)
        {
            if (minutes < MinLaunchGapMinutes)
                return MinLaunchGapMinutes;
            if (minutes > MaxLaunchGapMinutes)
                return MaxLaunchGapMinutes;
            return minutes;
        }
    }
}
