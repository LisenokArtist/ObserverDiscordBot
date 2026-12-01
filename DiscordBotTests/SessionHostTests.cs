using DiscordBot.Sessions;

namespace DiscordBotTests
{
    public class SessionHostTests
    {
        [Test]
        public async Task PublishAsync_DeliversNoticeWhenOneSessionFails()
        {
            var broken = new RecordingSession("broken", failOnPublish: true);
            var telegram = new RecordingSession("telegram");
            var host = new SessionHost([broken, telegram]);
            var notice = new AppNotice
            {
                Level = AppNoticeLevel.Warning,
                Summary = "База недоступна"
            };

            await host.PublishAsync(notice);

            Assert.That(telegram.Notices, Has.Count.EqualTo(1));
            Assert.That(telegram.Notices[0], Is.SameAs(notice));
            Assert.That(broken.Notices, Is.Empty);
        }

        [Test]
        public async Task StartAsync_StopsAlreadyStartedSessionsWhenNextStartFails()
        {
            var started = new RecordingSession("discord");
            var failing = new RecordingSession("telegram", failOnStart: true);
            var host = new SessionHost([started, failing]);

            Assert.ThrowsAsync<InvalidOperationException>(async () => await host.StartAsync());

            Assert.That(started.StartCount, Is.EqualTo(1));
            Assert.That(started.StopCount, Is.EqualTo(1));
            Assert.That(failing.StartCount, Is.EqualTo(1));
            Assert.That(failing.StopCount, Is.EqualTo(0));
        }

        private sealed class RecordingSession : IPlatformSession
        {
            private readonly bool _failOnStart;
            private readonly bool _failOnPublish;

            public RecordingSession(string platformName, bool failOnStart = false, bool failOnPublish = false)
            {
                PlatformName = platformName;
                _failOnStart = failOnStart;
                _failOnPublish = failOnPublish;
            }

            public string PlatformName { get; }

            public int StartCount { get; private set; }

            public int StopCount { get; private set; }

            public List<AppNotice> Notices { get; } = new();

            public Task StartAsync(CancellationToken cancellationToken = default)
            {
                StartCount++;
                if (_failOnStart)
                    throw new InvalidOperationException("start failed");

                return Task.CompletedTask;
            }

            public Task StopAsync(CancellationToken cancellationToken = default)
            {
                StopCount++;
                return Task.CompletedTask;
            }

            public Task PublishAsync(AppNotice notice, CancellationToken cancellationToken = default)
            {
                if (_failOnPublish)
                    throw new InvalidOperationException("publish failed");

                Notices.Add(notice);
                return Task.CompletedTask;
            }
        }
    }
}
