namespace DiscordBot.Modules
{
    /// <summary>
    /// Одно подключение SQLite не умеет параллельные вызовы. Все репозитории держат этот замок.
    /// </summary>
    internal static class SqliteGate
    {
        public static readonly object Sync = new();
    }
}
