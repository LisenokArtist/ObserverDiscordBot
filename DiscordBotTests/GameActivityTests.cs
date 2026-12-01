using DiscordBot.Entities.Activity;
using DiscordBot.Modules.Activity;
using SQLite;

namespace DiscordBotTests
{
    public class GameActivityTests
    {
        [Test]
        public void Grace_SameGameReturnsInsideMinute_KeepsOneSession()
        {
            using var fixture = new ActivityFixture();
            var tracker = fixture.Tracker();
            var user = Player("1", "Аня", "Minecraft");

            tracker.OnPresence("guild", user);
            fixture.Advance(TimeSpan.FromSeconds(20));
            tracker.OnPresence("guild", user with { Game = null });
            fixture.Advance(TimeSpan.FromSeconds(20));
            tracker.OnPresence("guild", user);

            var sessions = fixture.Repository.GetByGuild("guild");
            Assert.That(sessions, Has.Count.EqualTo(1));
            Assert.That(sessions[0].IsOpen, Is.True);
            Assert.That(sessions[0].StartConfirmed, Is.True);
            Assert.That(sessions[0].DroppedAt, Is.Null);
        }

        [Test]
        public void Grace_AbsenceForMinute_ClosesConfirmedSession()
        {
            using var fixture = new ActivityFixture();
            var tracker = fixture.Tracker();
            var started = fixture.Now;
            var user = Player("1", "Аня", "Minecraft");

            tracker.OnPresence("guild", user);
            fixture.Advance(TimeSpan.FromMinutes(10));
            tracker.OnPresence("guild", user with { Game = null });
            var dropped = fixture.Now;
            fixture.Advance(TimeSpan.FromMinutes(1));
            tracker.Tick([Guild("guild", user with { Game = null })]);

            var session = fixture.Repository.GetByGuild("guild").Single();
            Assert.That(session.IsOpen, Is.False);
            Assert.That(session.EndConfirmed, Is.True);
            Assert.That(session.EndedAt, Is.EqualTo(dropped));
            Assert.That(session.DurationSeconds, Is.EqualTo((long)(dropped - started).TotalSeconds));
        }

        [Test]
        public void Switch_ClosesPreviousAndOpensNext()
        {
            using var fixture = new ActivityFixture();
            var tracker = fixture.Tracker();

            tracker.OnPresence("guild", Player("1", "Аня", "Minecraft"));
            fixture.Advance(TimeSpan.FromMinutes(5));
            tracker.OnPresence("guild", Player("1", "Аня", "Hades"));

            var sessions = fixture.Repository.GetByGuild("guild").OrderBy(session => session.StartedAt).ToList();
            Assert.That(sessions, Has.Count.EqualTo(2));
            Assert.That(sessions[0].GameName, Is.EqualTo("Minecraft"));
            Assert.That(sessions[0].IsOpen, Is.False);
            Assert.That(sessions[0].EndConfirmed, Is.True);
            Assert.That(sessions[1].GameName, Is.EqualTo("Hades"));
            Assert.That(sessions[1].IsOpen, Is.True);
            Assert.That(sessions[1].StartConfirmed, Is.True);
        }

        [Test]
        public void Reconcile_SameGame_SplitsUnconfirmedEdges()
        {
            using var fixture = new ActivityFixture();
            var tracker = fixture.Tracker();
            var user = Player("1", "Аня", "Minecraft");
            tracker.OnPresence("guild", user);
            fixture.Advance(TimeSpan.FromHours(2));
            tracker.OnPresence("guild", user);
            var lastSeen = fixture.Now;
            fixture.Advance(TimeSpan.FromHours(3));
            tracker.Reconcile([Guild("guild", user)]);

            var sessions = fixture.Repository.GetByGuild("guild").OrderBy(session => session.StartedAt).ToList();
            Assert.That(sessions, Has.Count.EqualTo(2));
            Assert.That(sessions[0].EndConfirmed, Is.False);
            Assert.That(sessions[0].EndedAt, Is.EqualTo(lastSeen));
            Assert.That(sessions[0].DurationSeconds, Is.EqualTo(2 * 60 * 60));
            Assert.That(sessions[1].StartConfirmed, Is.False);
            Assert.That(sessions[1].IsOpen, Is.True);
            Assert.That(GameActivityStats.Longest(sessions, fixture.Now), Is.Null);
        }

        [Test]
        public void LaunchGap_ReturnInsideTwoMinutes_IsOneLaunchAndTwoSessions()
        {
            using var fixture = new ActivityFixture();
            var tracker = fixture.Tracker();
            var user = Player("1", "Аня", "Minecraft");
            var day = fixture.Now.Date;

            tracker.OnPresence("guild", user);
            fixture.Advance(TimeSpan.FromMinutes(10));
            tracker.OnPresence("guild", user with { Game = null });
            var dropped = fixture.Now;
            fixture.Advance(TimeSpan.FromMinutes(1));
            tracker.Tick([Guild("guild", user with { Game = null })]);
            fixture.Now = dropped.AddSeconds(90);
            tracker.OnPresence("guild", user);

            var sessions = fixture.Repository.GetByGuild("guild");
            var popular = GameActivityStats.Popular(sessions, day, fixture.Now, 2);
            Assert.That(sessions, Has.Count.EqualTo(2));
            Assert.That(popular!.Players, Is.EqualTo(1));
            Assert.That(popular.Launches, Is.EqualTo(1));
            Assert.That(GameActivityStats.Longest(sessions, fixture.Now)!.DurationSeconds, Is.EqualTo(10 * 60));
        }

        [Test]
        public void LaunchGap_ReturnAfterTwoMinutes_CountsSecondLaunch()
        {
            var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var sessions = new[]
            {
                Closed("1", "Minecraft", start, start.AddMinutes(10), startConfirmed: true, endConfirmed: true),
                Closed("1", "Minecraft", start.AddMinutes(13), start.AddMinutes(20), startConfirmed: true, endConfirmed: true)
            };

            var popular = GameActivityStats.Popular(sessions, start.Date, start.AddHours(2), 2);

            Assert.That(popular!.Launches, Is.EqualTo(2));
            Assert.That(popular.Players, Is.EqualTo(1));
        }

        [Test]
        public void NewGames_ShowsOnlyTheFirstAppearanceInsideSevenDays()
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var sessions = new[]
            {
                Closed("1", "Старая", now.AddDays(-10), now.AddDays(-10).AddHours(1), true, true),
                Closed("1", "Старая", now.AddDays(-1), now.AddDays(-1).AddHours(1), true, true),
                Closed("2", "Новая", now.AddDays(-2), now.AddDays(-2).AddHours(1), true, true)
            };

            var games = GameActivityStats.NewGames(sessions, now, 8);

            Assert.That(games.Select(game => game.Name), Is.EqualTo(new[] { "Новая" }));
        }

        private static ActivityGuild Guild(string guildId, params ActivityUser[] users)
        {
            return new ActivityGuild(guildId, users);
        }

        private static ActivityUser Player(string userId, string name, string? game)
        {
            ObservedGame? observed = game == null
                ? null
                : new ObservedGame("name:" + game.ToLowerInvariant(), game, null);
            return new ActivityUser(userId, name, observed);
        }

        private static GameSessionModel Closed(
            string userId,
            string game,
            DateTime start,
            DateTime end,
            bool startConfirmed,
            bool endConfirmed)
        {
            return new GameSessionModel
            {
                GuildId = "guild",
                UserId = userId,
                UserName = userId,
                GameKey = "name:" + game.ToLowerInvariant(),
                GameName = game,
                StartedAt = start,
                EndedAt = end,
                LastSeenAt = end,
                StartConfirmed = startConfirmed,
                EndConfirmed = endConfirmed,
                IsOpen = false,
                DurationSeconds = (long)(end - start).TotalSeconds
            };
        }

        private sealed class ActivityFixture : IDisposable
        {
            private readonly SQLiteConnection _connection;

            public ActivityFixture()
            {
                Now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
                _connection = new SQLiteConnection(":memory:");
                Repository = new GameActivityRepository(_connection);
            }

            public GameActivityRepository Repository { get; }

            public DateTime Now { get; set; }

            public GameActivityTracker Tracker()
            {
                return new GameActivityTracker(Repository, () => Now);
            }

            public void Advance(TimeSpan span)
            {
                Now += span;
            }

            public void Dispose()
            {
                _connection.Dispose();
            }
        }
    }
}
