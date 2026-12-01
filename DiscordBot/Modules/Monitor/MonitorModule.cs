using Discord;
using Discord.WebSocket;

namespace DiscordBot.Modules.Monitor
{
    /// <summary>
    /// Модуль для автономной работы по отслеживанию изменений и удаление сообщений на сервере
    /// </summary>
    public class MonitorModule : DiscordModuleBase
    {
        internal MonitorRepository Repository { get { return (MonitorRepository)_controller; } }

        public MonitorModule(DiscordSocketClient client, MonitorRepository repository) : base(client, repository)
        {
            _client.MessageDeleted += MessageDeleted;
            _client.MessagesBulkDeleted += MessagesBulkDeleted;
            _client.MessageUpdated += MessageUpdated;
            _client.UserJoined += UserJoined;
            _client.UserLeft += UserLeft;
        }

        private Task MessageDeleted(Cacheable<IMessage, ulong> cachedMessage, Cacheable<IMessageChannel, ulong> channel)
        {
            return Guard(async () =>
            {
                if (!channel.HasValue || channel.Value is not SocketGuildChannel guildChannel)
                    return;

                if (cachedMessage.HasValue && cachedMessage.Value.Author.IsBot)
                    return;

                if (!IsMonitored(guildChannel))
                    return;

                var report = FindReportChannel(guildChannel.Guild);
                if (report == null)
                    return;

                var cached = cachedMessage.HasValue ? cachedMessage.Value : null;
                var embed = BuildDeletedEmbed(
                    cached?.Author?.Mention,
                    guildChannel.Name,
                    cached?.Content,
                    cachedMessage.Id,
                    cached != null);
                await SendAsync(report, embed);
            });
        }

        private Task MessagesBulkDeleted(IReadOnlyCollection<Cacheable<IMessage, ulong>> messages, Cacheable<IMessageChannel, ulong> channel)
        {
            return Guard(async () =>
            {
                if (!channel.HasValue || channel.Value is not SocketGuildChannel guildChannel)
                    return;

                if (!IsMonitored(guildChannel))
                    return;

                var report = FindReportChannel(guildChannel.Guild);
                if (report == null)
                    return;

                var lines = DescribeBulkDeleted(messages);
                if (lines.Count == 0)
                    return;

                await SendAsync(report, BuildBulkDeletedEmbeds(guildChannel.Name, lines).ToArray());
            });
        }

        private Task MessageUpdated(Cacheable<IMessage, ulong> cachedMessage, SocketMessage message, ISocketMessageChannel channel)
        {
            return Guard(async () =>
            {
                if (message.Author.IsBot)
                    return;

                if (channel is not SocketGuildChannel guildChannel)
                    return;

                if (cachedMessage.HasValue
                    && string.Equals(cachedMessage.Value.Content, message.Content, StringComparison.Ordinal))
                    return;

                if (!IsMonitored(guildChannel))
                    return;

                var report = FindReportChannel(guildChannel.Guild);
                if (report == null)
                    return;

                var before = cachedMessage.HasValue ? cachedMessage.Value : null;
                var embed = BuildUpdatedEmbed(
                    (before?.Author ?? message.Author)?.Mention,
                    guildChannel.Name,
                    before?.Content,
                    message.Content,
                    message.Id,
                    before != null);
                await SendAsync(report, embed);
            });
        }

        private Task UserJoined(SocketGuildUser user)
        {
            return Guard(async () =>
            {
                var report = FindReportChannel(user.Guild);
                if (report == null)
                    return;

                await SendAsync(report, BuildMemberEmbed("Участник присоединился", user.Mention, user.Id));
            });
        }

        private Task UserLeft(SocketGuild guild, SocketUser user)
        {
            return Guard(async () =>
            {
                var report = FindReportChannel(guild);
                if (report == null)
                    return;

                await SendAsync(report, BuildMemberEmbed("Участник вышел", user.Mention, user.Id));
            });
        }

        private bool IsMonitored(SocketGuildChannel channel)
        {
            ulong? parentId = channel is SocketThreadChannel thread ? thread.ParentChannel?.Id : null;
            var monitored = Repository.GetChannelsByGuildId(channel.Guild.Id).Select(row => row.ChannelId);
            return IsMonitoredChannel(channel.Id, parentId, monitored);
        }

        private SocketTextChannel? FindReportChannel(SocketGuild guild)
        {
            var report = Repository.GetLoggedToChannel(guild.Id);
            if (report == null || !ulong.TryParse(report.ChannelId, out var channelId))
                return null;

            return guild.GetTextChannel(channelId);
        }

        private static async Task SendAsync(SocketTextChannel report, params EmbedBuilder[] embeds)
        {
            var built = embeds.Select(embed => embed.Build()).ToArray();
            const int pageSize = 10;
            for (var offset = 0; offset < built.Length; offset += pageSize)
                await report.SendMessageAsync(embeds: built.Skip(offset).Take(pageSize).ToArray());
        }

        private static async Task Guard(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }

        /// <summary>
        /// Канал или его родительский канал есть в списке мониторинга.
        /// </summary>
        public static bool IsMonitoredChannel(ulong channelId, ulong? parentChannelId, IEnumerable<string> monitoredChannelIds)
        {
            var monitored = new HashSet<string>(monitoredChannelIds);
            if (monitored.Contains(channelId.ToString()))
                return true;

            return parentChannelId.HasValue && monitored.Contains(parentChannelId.Value.ToString());
        }

        public static string FitField(string? text)
        {
            return Fit(text, EmbedFieldBuilder.MaxFieldValueLength, "Пустое сообщение");
        }

        public static string FitDescription(string? text)
        {
            return Fit(text, EmbedBuilder.MaxDescriptionLength, "Пустое сообщение");
        }

        public static EmbedBuilder BuildUpdatedEmbed(
            string? authorMention,
            string? channelName,
            string? beforeContent,
            string? afterContent,
            ulong messageId,
            bool beforeIsCached)
        {
            return new EmbedBuilder()
                .WithTitle("Сообщение изменено")
                .AddField("Пользователь", FitField(authorMention, "Неизвестный пользователь"), true)
                .AddField("Канал", FitField(channelName, "Неизвестный канал"), true)
                .AddField("До", beforeIsCached
                    ? FitField(beforeContent)
                    : "Не удалось загрузить сообщение из кеша")
                .AddField("После", FitField(afterContent))
                .WithFooter(messageId.ToString());
        }

        public static EmbedBuilder BuildDeletedEmbed(
            string? authorMention,
            string? channelName,
            string? content,
            ulong messageId,
            bool contentIsCached)
        {
            var embed = new EmbedBuilder()
                .WithTitle("Сообщение удалено")
                .AddField("Канал", FitField(channelName, "Неизвестный канал"), true)
                .WithFooter(messageId.ToString());

            if (!contentIsCached)
            {
                return embed.WithDescription("Не удалось восстановить содержимое сообщения из кеша");
            }

            return embed
                .AddField("Пользователь", FitField(authorMention, "Неизвестный пользователь"), true)
                .WithDescription(FitDescription(content));
        }

        public static EmbedBuilder BuildMemberEmbed(string title, string? mention, ulong userId)
        {
            return new EmbedBuilder()
                .WithTitle(title)
                .AddField("Пользователь", FitField(mention, "Неизвестный пользователь"), true)
                .WithFooter(userId.ToString());
        }

        public static IReadOnlyList<EmbedBuilder> BuildBulkDeletedEmbeds(string? channelName, IReadOnlyList<string> lines)
        {
            var embeds = new List<EmbedBuilder>();
            var current = new List<string>();
            var length = 0;

            void Flush()
            {
                if (current.Count == 0)
                    return;

                embeds.Add(new EmbedBuilder()
                    .WithTitle("Сообщения удалены")
                    .AddField("Канал", FitField(channelName, "Неизвестный канал"), true)
                    .WithDescription(string.Join("\n", current)));
                current.Clear();
                length = 0;
            }

            foreach (var line in lines)
            {
                var fitted = FitDescription(line);
                var addition = fitted.Length + (current.Count == 0 ? 0 : 1);
                if (current.Count > 0 && length + addition > EmbedBuilder.MaxDescriptionLength)
                    Flush();

                current.Add(fitted);
                length += fitted.Length + (current.Count == 1 ? 0 : 1);
            }

            Flush();
            return embeds;
        }

        private static List<string> DescribeBulkDeleted(IReadOnlyCollection<Cacheable<IMessage, ulong>> messages)
        {
            var lines = new List<string>();
            foreach (var message in messages)
            {
                if (message.HasValue && message.Value.Author is { IsBot: true })
                    continue;

                if (!message.HasValue)
                {
                    lines.Add(FitDescription($"Сообщение {message.Id}: содержимое не в кеше"));
                    continue;
                }

                var author = string.IsNullOrWhiteSpace(message.Value.Author?.Username)
                    ? message.Id.ToString()
                    : message.Value.Author.Username;
                var content = FitField(message.Value.Content).Replace("\r", " ").Replace("\n", " ");
                lines.Add(FitDescription($"{author}: {content} ({message.Id})"));
            }

            return lines;
        }

        private static string FitField(string? text, string empty)
        {
            return Fit(text, EmbedFieldBuilder.MaxFieldValueLength, empty);
        }

        private static string Fit(string? text, int limit, string empty)
        {
            if (string.IsNullOrWhiteSpace(text))
                return empty;

            if (text.Length <= limit)
                return text;

            return text.Substring(0, limit - 1) + "…";
        }
    }
}
