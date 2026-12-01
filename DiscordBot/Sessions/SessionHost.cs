namespace DiscordBot.Sessions
{
    /// <summary>
    /// Запускает сессии платформ и рассылает им сообщения о работе приложения.
    /// Новая платформа добавляется в список сессий, отдельный процесс для неё не нужен.
    /// </summary>
    public sealed class SessionHost
    {
        private readonly IReadOnlyList<IPlatformSession> _sessions;
        private readonly List<IPlatformSession> _started = new();

        public SessionHost(IReadOnlyList<IPlatformSession> sessions)
        {
            _sessions = sessions;
        }

        public IReadOnlyList<IPlatformSession> Sessions => _sessions;

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            foreach (var session in _sessions)
            {
                try
                {
                    await session.StartAsync(cancellationToken);
                    _started.Add(session);
                }
                catch
                {
                    await StopAsync(cancellationToken);
                    throw;
                }
            }
        }

        public async Task PublishAsync(AppNotice notice, CancellationToken cancellationToken = default)
        {
            foreach (var session in _sessions)
            {
                try
                {
                    await session.PublishAsync(notice, cancellationToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Не удалось отправить сообщение в {session.PlatformName}: {ex.Message}");
                }
            }
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            for (var index = _started.Count - 1; index >= 0; index--)
            {
                try
                {
                    await _started[index].StopAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Не удалось остановить сессию {_started[index].PlatformName}: {ex.Message}");
                }
            }

            _started.Clear();
        }
    }
}
