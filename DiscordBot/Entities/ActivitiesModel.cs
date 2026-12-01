using DiscordBot.Entities.Base;

namespace DiscordBot.Entities
{
    [SQLite.Table("UserActivityTable")]
    public class UserActivityModel : DataEntityBase
    {
        public int ActivityId { get; set; }

        public string UserId { get; set; } = string.Empty;

        public long ActivitySeconds { get; set; }

        public DateTime? LastActivityTime { get; set;}
    }
}
