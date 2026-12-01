using Microsoft.Extensions.Configuration;

namespace DiscordBot.Modules.Pinterest
{
    /// <summary>
    /// Флаги Pinterest из Configs/pinterest.json. Команда /pin от этого файла не зависит.
    /// </summary>
    public sealed class PinterestOptions
    {
        public bool AutoParseIncomingMessages { get; }

        public PinterestOptions(bool autoParseIncomingMessages)
        {
            AutoParseIncomingMessages = autoParseIncomingMessages;
        }

        public static PinterestOptions Load(string configsDirectory)
        {
            var path = Path.Combine(configsDirectory, "pinterest.json");
            if (!File.Exists(path))
                return new PinterestOptions(false);

            var configuration = new ConfigurationBuilder()
                .AddJsonFile(path, optional: false, reloadOnChange: false)
                .Build();

            var enabled = bool.TryParse(configuration["AutoParseIncomingMessages"], out var value) && value;
            return new PinterestOptions(enabled);
        }
    }
}
