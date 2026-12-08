using HtmlAgilityPack;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DiscordBot.Modules.Pinterest
{
    /// <summary>
    /// Общий разбор ссылки Pinterest. Команда и автоматический ответ на сообщение вызывают его одинаково.
    /// </summary>
    public static class PinterestParser
    {
        public const string FailureText = "Не удалось разобрать ссылку Pinterest.";

        /// <summary>
        /// Ссылки на пин: pin.it и /pin/{id}, со схемой и без неё.
        /// </summary>
        public static IEnumerable<string> ExtractDirectMessagePinLinks(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return Enumerable.Empty<string>();

            const string pattern = @"(?<![\w-])(?:https?://)?(?:[\w-]+\.)*pinterest\.[^\s/]+/pin/\d+/?|(?<![\w-])(?:https?://)?pin\.it/[\w-]+";
            return Regex.Matches(text, pattern, RegexOptions.IgnoreCase)
                .Select(match => match.Value.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? match.Value
                    : "https://" + match.Value)
                .Distinct();
        }

        /// <summary>
        /// Текст ответа по ссылкам в сообщении. Пусто, если ссылок на пин нет.
        /// </summary>
        public static async Task<string?> FormatReplyAsync(string text)
        {
            var links = ExtractDirectMessagePinLinks(text).ToList();
            if (links.Count == 0)
                return null;

            var media = new List<string>();
            foreach (var link in links)
            {
                try
                {
                    var parsed = await GetContentFromPin(link);
                    if (!string.IsNullOrEmpty(parsed))
                        media.Add(parsed);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            }

            return media.Count > 0
                ? string.Join(Environment.NewLine, media)
                : FailureText;
        }

        #region Статичные
        private static readonly HttpClient Http = CreateHttpClient(followRedirects: true);
        private static readonly HttpClient PageHttp = CreateHttpClient(followRedirects: false);
        private static readonly Regex PinIdRegex = new(@"/pin/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static HttpClient CreateHttpClient(bool followRedirects)
        {
            var client = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = followRedirects,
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
                throw new InvalidOperationException(FailureText);

            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url.TrimStart('/');

            var loaded = await LoadPinPageAsync(url);
            var finalUrl = loaded.PageUrl;
            if (string.IsNullOrEmpty(loaded.Html))
            {
                var fromOEmbed = await TryOEmbed(finalUrl);
                if (!string.IsNullOrEmpty(fromOEmbed))
                    return fromOEmbed;
                throw new InvalidOperationException(FailureText);
            }

            var html = loaded.Html;
            var pinId = loaded.PinId ?? ExtractPinId(finalUrl) ?? ExtractPinId(url);
            if (pinId != null && TryReadPin(html, pinId, out var pin))
            {
                var video = await ResolvePlayableVideo(ReadVideoUrl(pin) ?? ReadStoryPinVideoUrl(pin));
                if (!string.IsNullOrEmpty(video))
                    return video;

                var image = ReadImageUrl(pin);
                if (!string.IsNullOrEmpty(image))
                    return image;
            }

            if (pinId != null && TryReadResourcePin(html, pinId, out var resourcePin))
            {
                var resourceVideo = await ResolvePlayableVideo(ReadResourceVideoUrl(resourcePin));
                if (!string.IsNullOrEmpty(resourceVideo))
                    return resourceVideo;
            }

            var fromHtml = ReadHtmlImage(html);
            if (!string.IsNullOrEmpty(fromHtml))
                return fromHtml;

            var thumbnail = await TryOEmbed(finalUrl);
            if (!string.IsNullOrEmpty(thumbnail))
                return thumbnail;

            throw new InvalidOperationException(FailureText);
        }

        /// <summary>
        /// У части коротких ссылок /sent/ уходит на главную с логотипом. Номер пина уже есть в цепочке, поэтому открываем обычную страницу пина.
        /// </summary>
        private static async Task<(string Html, string PageUrl, string? PinId)> LoadPinPageAsync(string url)
        {
            var current = url;
            string? pinId = ExtractPinId(url);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var hop = 0; hop < 8; hop++)
            {
                if (!seen.Add(current))
                    break;

                using var response = await PageHttp.GetAsync(current);
                if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is Uri location)
                {
                    var next = ResolveRedirect(current, location);
                    pinId ??= ExtractPinId(next);
                    if (pinId != null && IsServiceErrorPage(next))
                        next = "https://www.pinterest.com/pin/" + pinId + "/";
                    current = next;
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                    return (string.Empty, current, pinId);

                var html = await response.Content.ReadAsStringAsync();
                pinId ??= ExtractPinId(current);
                return (html, current, pinId);
            }

            throw new InvalidOperationException(FailureText);
        }

        private static string ResolveRedirect(string current, Uri location)
        {
            var next = location.IsAbsoluteUri ? location : new Uri(new Uri(current), location);
            return next.AbsoluteUri;
        }

        private static bool IsServiceErrorPage(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;
            if (uri.Query.Contains("show_error", StringComparison.OrdinalIgnoreCase))
                return true;
            var path = uri.AbsolutePath;
            return path.Length == 0 || path == "/";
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

        /// <summary>
        /// Страница closeup кладёт пин в словарь pins, а не в v3GetPinQueryv2.
        /// Список роликов там называется video_list.
        /// </summary>
        private static bool TryReadResourcePin(string html, string pinId, out JsonElement pin)
        {
            pin = default;
            var marker = "\"pins\":{\"" + pinId + "\":";
            var from = 0;
            while (true)
            {
                var index = html.IndexOf(marker, from, StringComparison.Ordinal);
                if (index < 0)
                    return false;

                var start = index + marker.Length;
                if (start < html.Length && html[start] == '{')
                {
                    var json = ReadJsonObject(html, start);
                    if (json != null)
                    {
                        try
                        {
                            using var document = JsonDocument.Parse(json);
                            pin = document.RootElement.Clone();
                            return true;
                        }
                        catch (JsonException)
                        {
                        }
                    }
                }

                from = index + marker.Length;
            }
        }

        private static string? ReadResourceVideoUrl(JsonElement pin)
        {
            if (!pin.TryGetProperty("videos", out var videos) || videos.ValueKind != JsonValueKind.Object)
                return null;
            if (!videos.TryGetProperty("video_list", out var list))
                return null;

            string? playlist = null;
            return SelectVideoUrl(list, ref playlist) ?? playlist;
        }

        private static async Task<string?> ResolvePlayableVideo(string? video)
        {
            if (string.IsNullOrEmpty(video))
                return null;
            if (IsPlayableMp4(video))
                return video;
            if (!video.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                return null;

            try
            {
                return await ModifyAndValidateVideoLink(Http, video);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return null;
            }
        }

        private static string? ReadVideoUrl(JsonElement pin)
        {
            if (!pin.TryGetProperty("videos", out var videos) || videos.ValueKind != JsonValueKind.Object)
                return null;
            if (!videos.TryGetProperty("videoList", out var list))
                return null;

            string? playlist = null;
            return SelectVideoUrl(list, ref playlist) ?? playlist;
        }

        /// <summary>
        /// У idea pin ролик лежит в storyPinData, а поле videos пустое. Там часто только HLS.
        /// </summary>
        private static string? ReadStoryPinVideoUrl(JsonElement pin)
        {
            if (!pin.TryGetProperty("storyPinData", out var story) || story.ValueKind != JsonValueKind.Object)
                return null;
            if (!story.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array)
                return null;

            string? playlist = null;
            foreach (var page in pages.EnumerateArray())
            {
                if (!page.TryGetProperty("blocks", out var blocks) || blocks.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var block in blocks.EnumerateArray())
                {
                    if (!block.TryGetProperty("videoDataV2", out var videoData) || videoData.ValueKind != JsonValueKind.Object)
                        continue;

                    foreach (var listName in new[] { "videoList720P", "videoList", "v_hlsv4_video_list", "videoListMobile" })
                    {
                        if (!videoData.TryGetProperty(listName, out var list))
                            continue;

                        var direct = SelectVideoUrl(list, ref playlist);
                        if (!string.IsNullOrEmpty(direct))
                            return direct;
                    }
                }
            }

            return playlist;
        }

        private static string? SelectVideoUrl(JsonElement list, ref string? playlist)
        {
            if (list.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var name in new[] { "v720P", "vHLSV4", "vHLSV3MOBILE" })
            {
                if (!TryGetDetailUrl(list, name, out var url))
                    continue;
                if (IsPlayableMp4(url))
                    return url;
                RememberPlaylist(url, ref playlist);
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
                RememberPlaylist(url, ref playlist);
            }

            return null;
        }

        private static void RememberPlaylist(string url, ref string? playlist)
        {
            if (playlist == null && url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                playlist = url;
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
            // У части плейлистов перед расширением стоит версия (_v2). Файл mp4 называется без неё.
            // Верхняя дорожка бывает ниже 720, тогда _720w.mp4 не существует.
            var withoutVersion = Regex.Replace(url, @"_v\d+(?=\.m3u8)", "", RegexOptions.IgnoreCase);
            var sources = withoutVersion.Equals(url, StringComparison.OrdinalIgnoreCase)
                ? new[] { url }
                : new[] { withoutVersion, url };
            var candidates = new List<string>();
            var fromPlaylist = await BuildMp4FromPlaylist(client, url, withoutVersion);
            if (!string.IsNullOrEmpty(fromPlaylist))
                candidates.Add(fromPlaylist);

            foreach (var source in sources)
            {
                candidates.Add(RewriteVideoUrl(source, "iht", "720p", ".mp4"));
                foreach (var suffix in new[] { "_720w.mp4", "_540w.mp4", "_360w.mp4", "_240w.mp4" })
                    candidates.Add(RewriteVideoUrl(source, "iht", "expMp4", suffix));
                candidates.Add(RewriteVideoUrl(source, "mc", "720p", ".mp4"));
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in candidates)
            {
                if (!seen.Add(candidate))
                    continue;
                if (await ValidateLink(client, candidate))
                    return candidate;
            }

            throw new NotImplementedException();
        }

        private static async Task<string?> BuildMp4FromPlaylist(HttpClient client, string playlistUrl, string withoutVersion)
        {
            using var response = await client.GetAsync(playlistUrl);
            if (!response.IsSuccessStatusCode)
                return null;

            var body = await response.Content.ReadAsStringAsync();
            var bestWidth = 0;
            foreach (Match match in Regex.Matches(body, @"_(\d+)w\.m3u8", RegexOptions.IgnoreCase))
            {
                if (int.TryParse(match.Groups[1].Value, out var width) && width > bestWidth)
                    bestWidth = width;
            }

            if (bestWidth == 0)
                return null;

            return RewriteVideoUrl(withoutVersion, "iht", "expMp4", $"_{bestWidth}w.mp4");
        }

        private static string RewriteVideoUrl(string url, string cdn, string folder, string extension)
        {
            return url.Replace("iht", cdn).Replace("hls", folder).Replace(".m3u8", extension);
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