namespace DiscordBot.Modules.Activity
{
    public sealed record ObservedGame(string Key, string Name, int? PartySize);

    public sealed record ActivityUser(string UserId, string UserName, ObservedGame? Game);

    public sealed record ActivityGuild(string GuildId, IReadOnlyList<ActivityUser> Users);
}
