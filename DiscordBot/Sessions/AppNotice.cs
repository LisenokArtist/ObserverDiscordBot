namespace DiscordBot.Sessions
{
    /// <summary>
    /// Сообщение о работе приложения: отчёт, предупреждение или ошибка.
    /// Сессия платформы сама выбирает, куда его доставить.
    /// </summary>
    public sealed class AppNotice
    {
        public AppNoticeLevel Level { get; init; }

        public string Summary { get; init; } = string.Empty;

        public string? Detail { get; init; }
    }
}
