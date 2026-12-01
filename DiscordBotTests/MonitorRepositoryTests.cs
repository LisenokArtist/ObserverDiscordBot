using DiscordBot.Modules.Monitor;
using SQLite;

namespace DiscordBotTests
{
    public class MonitorRepositoryTests
    {
        [Test]
        public void GetChannelsByIds_EmptyList_DoesNotQuery()
        {
            using var sqlite = new SQLiteConnection(":memory:");
            var repository = new MonitorRepository(sqlite);

            var channels = repository.GetChannelsByIds([]);

            Assert.That(channels, Is.Empty);
        }

        [Test]
        public void GetChannelsByGuildId_FindsStoredSnowflake()
        {
            using var sqlite = new SQLiteConnection(":memory:");
            var repository = new MonitorRepository(sqlite);
            const ulong guildId = 840343611753455428;
            const ulong channelId = 192880796535394380;

            repository.Add([new MonitorChannelsToManipulate(guildId, channelId, "общий")]);

            var channels = repository.GetChannelsByGuildId(guildId).ToList();

            Assert.That(channels, Has.Count.EqualTo(1));
            Assert.That(channels[0].ChannelId, Is.EqualTo(channelId.ToString()));
            Assert.That(channels[0].ChannelName, Is.EqualTo("общий"));
        }

        [Test]
        public void RemoveAllByChannelIds_BindsValues()
        {
            using var sqlite = new SQLiteConnection(":memory:");
            var repository = new MonitorRepository(sqlite);
            repository.Add(
            [
                new MonitorChannelsToManipulate(1, 10, "a"),
                new MonitorChannelsToManipulate(1, 20, "b")
            ]);

            var removedByText = repository.RemoveAllByChannelIds(["10' OR '1'='1"]);
            var removed = repository.RemoveAllByChannelIds(["10"]);

            Assert.That(removedByText, Is.EqualTo(0));
            Assert.That(removed, Is.EqualTo(1));
            Assert.That(repository.GetChannelById(20), Is.Not.Null);
            Assert.That(repository.GetChannelById(10), Is.Null);
        }

        [Test]
        public void SetReportChannel_AddsUpdatesAndClears()
        {
            using var sqlite = new SQLiteConnection(":memory:");
            var repository = new MonitorRepository(sqlite);

            repository.SetReportChannel(7, 100, "логи", out var added, out var updated, out var removed);
            repository.SetReportChannel(7, 200, "другие", out var addedAgain, out var updatedAgain, out var removedAgain);
            var stored = repository.GetLoggedToChannel(7);
            repository.SetReportChannel(7, null, null, out var addedClear, out var updatedClear, out var removedClear);

            Assert.That(added, Is.EqualTo(1));
            Assert.That(updated, Is.EqualTo(0));
            Assert.That(removed, Is.EqualTo(0));
            Assert.That(addedAgain, Is.EqualTo(0));
            Assert.That(updatedAgain, Is.EqualTo(1));
            Assert.That(removedAgain, Is.EqualTo(0));
            Assert.That(stored!.ChannelId, Is.EqualTo("200"));
            Assert.That(stored.ChannelName, Is.EqualTo("другие"));
            Assert.That(addedClear, Is.EqualTo(0));
            Assert.That(updatedClear, Is.EqualTo(0));
            Assert.That(removedClear, Is.EqualTo(1));
            Assert.That(repository.GetLoggedToChannel(7), Is.Null);
        }
    }
}
