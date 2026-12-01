using Discord;
using DiscordBot.Modules.Monitor;

namespace DiscordBotTests
{
    public class MonitorModuleTests
    {
        [Test]
        public void IsMonitoredChannel_MatchesChannelOrItsParent()
        {
            var monitored = new[] { "10", "20" };

            Assert.That(MonitorModule.IsMonitoredChannel(10, null, monitored), Is.True);
            Assert.That(MonitorModule.IsMonitoredChannel(99, 20, monitored), Is.True);
            Assert.That(MonitorModule.IsMonitoredChannel(99, 30, monitored), Is.False);
            Assert.That(MonitorModule.IsMonitoredChannel(99, null, []), Is.False);
        }

        [Test]
        public void BuildUpdatedEmbed_MissingCacheAndEmptyText_Builds()
        {
            var embed = MonitorModule.BuildUpdatedEmbed(
                null,
                "общий",
                null,
                "   ",
                42,
                beforeIsCached: false).Build();

            Assert.That(embed.Title, Is.EqualTo("Сообщение изменено"));
            Assert.That(Field(embed, "До"), Is.EqualTo("Не удалось загрузить сообщение из кеша"));
            Assert.That(Field(embed, "После"), Is.EqualTo("Пустое сообщение"));
            Assert.That(Field(embed, "Пользователь"), Is.EqualTo("Неизвестный пользователь"));
        }

        [Test]
        public void BuildUpdatedEmbed_LongText_FitsFieldLimit()
        {
            var embed = MonitorModule.BuildUpdatedEmbed(
                "<@1>",
                "общий",
                new string('а', EmbedFieldBuilder.MaxFieldValueLength + 50),
                new string('б', EmbedFieldBuilder.MaxFieldValueLength + 50),
                7,
                beforeIsCached: true).Build();

            Assert.That(Field(embed, "До").Length, Is.EqualTo(EmbedFieldBuilder.MaxFieldValueLength));
            Assert.That(Field(embed, "После").Length, Is.EqualTo(EmbedFieldBuilder.MaxFieldValueLength));
            Assert.That(Field(embed, "После").EndsWith("…"), Is.True);
        }

        [Test]
        public void BuildDeletedEmbed_MissingCache_DoesNotUseEmptyDescription()
        {
            var embed = MonitorModule.BuildDeletedEmbed(null, "общий", null, 5, contentIsCached: false).Build();

            Assert.That(embed.Description, Is.EqualTo("Не удалось восстановить содержимое сообщения из кеша"));
            Assert.That(embed.Fields.Any(field => field.Name == "Пользователь"), Is.False);
        }

        [Test]
        public void BuildDeletedEmbed_EmptyContent_UsesPlaceholder()
        {
            var embed = MonitorModule.BuildDeletedEmbed("<@1>", "общий", "", 5, contentIsCached: true).Build();

            Assert.That(embed.Description, Is.EqualTo("Пустое сообщение"));
        }

        [Test]
        public void BuildBulkDeletedEmbeds_SplitsLongList()
        {
            var line = new string('я', 500);
            var lines = Enumerable.Repeat(line, 20).ToArray();

            var embeds = MonitorModule.BuildBulkDeletedEmbeds("общий", lines)
                .Select(builder => builder.Build())
                .ToArray();

            Assert.That(embeds.Length, Is.GreaterThan(1));
            Assert.That(embeds.All(embed => embed.Description!.Length <= EmbedBuilder.MaxDescriptionLength), Is.True);
            Assert.That(string.Concat(embeds.Select(embed => embed.Description)), Does.Contain(line));
        }

        [Test]
        public void BuildMemberEmbed_BuildsJoinAndLeave()
        {
            var joined = MonitorModule.BuildMemberEmbed("Участник присоединился", "<@9>", 9).Build();
            var left = MonitorModule.BuildMemberEmbed("Участник вышел", " ", 9).Build();

            Assert.That(joined.Title, Is.EqualTo("Участник присоединился"));
            Assert.That(Field(joined, "Пользователь"), Is.EqualTo("<@9>"));
            Assert.That(Field(left, "Пользователь"), Is.EqualTo("Неизвестный пользователь"));
        }

        private static string Field(Embed embed, string name)
        {
            return embed.Fields.Single(field => field.Name == name).Value;
        }
    }
}
