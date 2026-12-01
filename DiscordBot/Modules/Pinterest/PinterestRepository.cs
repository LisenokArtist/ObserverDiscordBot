using DiscordBot.Entities.Pinterest;
using SQLite;

namespace DiscordBot.Modules.Pinterest
{
    public class PinterestRepository(SQLiteConnection connection) : BaseController<PinterestSettingsModel>(connection)
    {
        public PinterestSettingsModel? GetSettings(ulong guildId)
        {
            var guild = guildId.ToString();
            return _connection
                .Table<PinterestSettingsModel>()
                .SingleOrDefault(x => x.GuildId == guild);
        }
    }
}
