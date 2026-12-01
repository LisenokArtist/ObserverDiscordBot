using Discord;
using Discord.Interactions;
using DiscordBot.Core;
using DiscordBot.Core.DiscordNetExtensions;
using DiscordBot.Interfaces;
using HtmlAgilityPack;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using static System.Net.Mime.MediaTypeNames;

namespace DiscordBot.Modules.Pinterest
{
    public class PinterestInteractionModule : InteractionModuleBase<SocketInteractionContext>
    {
        private readonly PinterestDBController _controller;

        public PinterestInteractionModule(CommandHandlingService handler)
        {
            var service = handler
                ._services
                .GetRequiredService<InteractionServiceExtended>();

            _controller = (PinterestDBController)service
                .DiscordModules
                .SingleOrDefault(x => { return x.Value is PinterestDBController; }).Value;

            if (_controller == null)
            {
                var pair = CreateModules(service);
                service.AddDiscordModule(pair);
                _controller = (PinterestDBController)pair.Value;
            }
        }

        #region Команды
        [SlashCommand(name: "pin", description: "Преобразовывает ссылку Pinterest на читаемую дискордом контент типа изображение или видео")]
        public async Task Pin(string url)
        {
            var ephemeral = true;
            await DeferAsync(ephemeral: ephemeral);

            var result = string.Empty;
            try
            {
                result = await GetContentFromPin(url);
                ephemeral = false;
            }
            catch (Exception ex)
            {
                result = ex.Message;
            }
            if (ephemeral)
            {
                await FollowupAsync(text: result, ephemeral: ephemeral);
            }
            else
            {
                await DeleteOriginalResponseAsync();
                await Context.Channel.SendMessageAsync(text: result, ephemeral);
            }
        }

        [DefaultMemberPermissions(GuildPermission.Administrator)]
        [RequireBotPermission(GuildPermission.SendMessagesInThreads | GuildPermission.SendMessages)]
        [CommandContextType([InteractionContextType.Guild])]
        [SlashCommand(name: "pin-autoparse", description: "Автоматически преобразует ссылки Pinterest в сообщениях")]
        public async Task PinAutoparse(bool allow)
        {
            var ephemeral = true;
            await DeferAsync(ephemeral: ephemeral);
            
            var settings = _controller.GetSettings(Context.Guild.Id);
            if (settings != null)
            {
                settings.GuildName = Context.Guild.Name;
                settings.AllowAutoModifyMessages = allow;
                _controller.Update(settings);
                await FollowupAsync(text: "Настройки модуля обновлены", ephemeral: ephemeral);
            }
            else
            {
                settings = new Entities.Pinterest.PinterestSettingsModel
                {
                    GuildName = Context.Guild.Name,
                    GuildId = Context.Guild.Id.ToString(),
                    AllowAutoModifyMessages = allow
                };
                _controller.Add(settings);
                await FollowupAsync(text: "Новые настройки модуля сохранены", ephemeral: ephemeral);
            }
        }
        #endregion

        #region Статичные
        private static KeyValuePair<IDiscordModule, IController> CreateModules(InteractionServiceExtended serviceExtended)
        {
            var controller = new PinterestDBController(serviceExtended.SQLite);
            var module = new PinterestModule(serviceExtended.Client, controller);
            return new KeyValuePair<IDiscordModule, IController>(module, controller);
        }

        private static readonly HttpClient Http = CreateHttpClient();
        private static readonly Regex PinIdRegex = new(@"/pin/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.All
            })
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/json");
            return client;
        }

        /// <summary>
        /// Извлекает из ссылки на пинтерест и возвращает прямую ссылку на контент, который нормально воспринимается дискордом
        /// </summary>
        /// <param name="url">Ссылка на пинтерест</param>
        /// <returns>Прямая ссылка на контент</returns>
        public static async Task<string> GetContentFromPin(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException("Не удалось получить медиа по ссылке Pinterest.");

            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url.TrimStart('/');

            using var response = await Http.GetAsync(url);
            var finalUrl = response.RequestMessage?.RequestUri?.AbsoluteUri ?? url;
            if (!response.IsSuccessStatusCode)
            {
                var fromOEmbed = await TryOEmbed(finalUrl);
                if (!string.IsNullOrEmpty(fromOEmbed))
                    return fromOEmbed;
                throw new InvalidOperationException("Не удалось получить медиа по ссылке Pinterest.");
            }

            var html = await response.Content.ReadAsStringAsync();
            var pinId = ExtractPinId(finalUrl) ?? ExtractPinId(url);
            if (pinId != null && TryReadPin(html, pinId, out var pin))
            {
                var video = ReadVideoUrl(pin);
                if (!string.IsNullOrEmpty(video))
                {
                    if (IsPlayableMp4(video))
                        return video;

                    if (video.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            return await ModifyAndValidateVideoLink(Http, video);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex);
                        }
                    }
                }

                var image = ReadImageUrl(pin);
                if (!string.IsNullOrEmpty(image))
                    return image;
            }

            var fromHtml = ReadHtmlImage(html);
            if (!string.IsNullOrEmpty(fromHtml))
                return fromHtml;

            var thumbnail = await TryOEmbed(finalUrl);
            if (!string.IsNullOrEmpty(thumbnail))
                return thumbnail;

            throw new InvalidOperationException("Не удалось получить медиа по ссылке Pinterest.");
        }

        private static string? ExtractPinId(string url)
        {
            var match = PinIdRegex.Match(url);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static bool TryReadPin(string html, string pinId, out JsonElement pin)
        {
            pin = default;
            const string marker = "\"v3GetPinQueryv2\"";
            var from = 0;
            while (true)
            {
                var index = html.IndexOf(marker, from, StringComparison.Ordinal);
                if (index < 0)
                    return false;

                var dataKey = html.LastIndexOf("\"data\"", index, StringComparison.Ordinal);
                if (dataKey < 0 || index - dataKey > 80)
                {
                    from = index + marker.Length;
                    continue;
                }

                var start = html.LastIndexOf('{', dataKey);
                var json = start < 0 ? null : ReadJsonObject(html, start);
                if (json != null && json.Contains(pinId, StringComparison.Ordinal))
                {
                    try
                    {
                        using var document = JsonDocument.Parse(json);
                        if (document.RootElement.TryGetProperty("data", out var data)
                            && data.TryGetProperty("v3GetPinQueryv2", out var query)
                            && query.TryGetProperty("data", out var pinElement)
                            && pinElement.TryGetProperty("entityId", out var id)
                            && id.GetString() == pinId)
                        {
                            pin = pinElement.Clone();
                            return true;
                        }
                    }
                    catch (JsonException)
                    {
                    }
                }

                from = index + marker.Length;
            }
        }

        private static string? ReadJsonObject(string text, int start)
        {
            if (start < 0 || start >= text.Length || text[start] != '{')
                return null;

            var depth = 0;
            var inString = false;
            var escape = false;
            for (var i = start; i < text.Length; i++)
            {
                var current = text[i];
                if (inString)
                {
                    if (escape)
                        escape = false;
                    else if (current == '\\')
                        escape = true;
                    else if (current == '"')
                        inString = false;
                    continue;
                }

                if (current == '"')
                {
                    inString = true;
                    continue;
                }

                if (current == '{')
                    depth++;
                else if (current == '}')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(start, i - start + 1);
                }
            }

            return null;
        }

        private static string? ReadVideoUrl(JsonElement pin)
        {
            if (!pin.TryGetProperty("videos", out var videos) || videos.ValueKind != JsonValueKind.Object)
                return null;
            if (!videos.TryGetProperty("videoList", out var list) || list.ValueKind != JsonValueKind.Object)
                return null;

            string? playlist = null;
            foreach (var name in new[] { "v720P", "vHLSV4", "vHLSV3MOBILE" })
            {
                if (!TryGetDetailUrl(list, name, out var url))
                    continue;
                if (IsPlayableMp4(url))
                    return url;
                if (playlist == null && url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                    playlist = url;
            }

            foreach (var property in list.EnumerateObject())
            {
                if (!property.Value.TryGetProperty("url", out var urlProperty))
                    continue;
                var url = urlProperty.GetString();
                if (string.IsNullOrEmpty(url))
                    continue;
                if (IsPlayableMp4(url))
                    return url;
                if (playlist == null && url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                    playlist = url;
            }

            return playlist;
        }

        private static bool TryGetDetailUrl(JsonElement list, string name, out string url)
        {
            url = string.Empty;
            if (!list.TryGetProperty(name, out var detail) || detail.ValueKind != JsonValueKind.Object)
                return false;
            if (!detail.TryGetProperty("url", out var urlProperty))
                return false;
            var value = urlProperty.GetString();
            if (string.IsNullOrEmpty(value))
                return false;
            url = value;
            return true;
        }

        private static bool IsPlayableMp4(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;
            var path = uri.AbsolutePath;
            if (!path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.Contains("hevc", StringComparison.OrdinalIgnoreCase) || path.Contains("h265", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        private static string? ReadImageUrl(JsonElement pin)
        {
            foreach (var name in new[] { "images_orig", "images_736x", "images_564x" })
            {
                if (pin.TryGetProperty(name, out var image)
                    && image.ValueKind == JsonValueKind.Object
                    && image.TryGetProperty("url", out var urlProperty))
                {
                    var url = urlProperty.GetString();
                    if (!string.IsNullOrEmpty(url))
                        return url;
                }
            }

            if (pin.TryGetProperty("imageLargeUrl", out var large) && large.ValueKind == JsonValueKind.String)
                return large.GetString();

            return null;
        }

        private static string? ReadHtmlImage(string html)
        {
            var document = new HtmlDocument();
            document.LoadHtml(html);
            var preload = document.DocumentNode
                .SelectSingleNode("//link[@id='pin-image-preload']")
                ?.GetAttributeValue("href", null);
            var openGraph = document.DocumentNode
                .SelectSingleNode("//meta[@property='og:image']")
                ?.GetAttributeValue("content", null);
            return string.IsNullOrEmpty(preload) ? openGraph : preload;
        }

        private static async Task<string> TryOEmbed(string pinUrl)
        {
            var requestUrl = "https://www.pinterest.com/oembed.json?url=" + Uri.EscapeDataString(pinUrl);
            using var response = await Http.GetAsync(requestUrl);
            if (!response.IsSuccessStatusCode)
                return string.Empty;

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var document = await JsonDocument.ParseAsync(stream);
            if (!document.RootElement.TryGetProperty("thumbnail_url", out var thumbnail))
                return string.Empty;

            var url = thumbnail.GetString();
            if (string.IsNullOrEmpty(url))
                return string.Empty;

            return Regex.Replace(url, @"i\.pinimg\.com/\d+x\d*/", "i.pinimg.com/736x/", RegexOptions.IgnoreCase);
        }

        private static async Task<string> ModifyAndValidateVideoLink(HttpClient client, string url)
        {
            var tuples = new List<(string, string, string)>()
            {
                ("iht", "720p", ".mp4"),
                ("iht", "expMp4", "_720w.mp4"),
                ("mc", "720p", ".mp4"),
            };
            foreach (var t in tuples)
            {
                var newUrl = url.Replace("iht", t.Item1).Replace("hls", t.Item2).Replace(".m3u8", t.Item3);
                var isSuccess = await ValidateLink(client, newUrl);
                if (isSuccess)
                {
                    return newUrl;
                }
            }
            throw new NotImplementedException();
        }

        public static async Task<bool> ValidateLink(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }
            return false;
        }
        #endregion
    }
}