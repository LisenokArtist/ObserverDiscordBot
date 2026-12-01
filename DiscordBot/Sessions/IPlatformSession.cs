namespace DiscordBot.Sessions
{
    /// <summary>
    /// Подключение к одной платформе.
    /// Discord обслуживает шлюз бота. Другая реализация, например Telegram,
    /// может только принимать <see cref="AppNotice"/> и не открывать свой шлюз команд.
    /// </summary>
    public interface IPlatformSession
    {
        string PlatformName { get; }

        Task StartAsync(CancellationToken cancellationToken = default);

        Task StopAsync(CancellationToken cancellationToken = default);

        Task PublishAsync(AppNotice notice, CancellationToken cancellationToken = default);
    }
}
