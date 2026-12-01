using DiscordBot.Sessions;

namespace DiscordBot
{
    public static class Program
    {
        public static DiscordBot? DiscordBot { get; private set; }

        static async Task Main(string[] _)
        {
            DiscordBot? bot = null;
            try
            {
                bot = new DiscordBot();
                DiscordBot = bot;
                await bot.StartAsync();
                await bot.WaitForShutdownAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                if (bot != null)
                {
                    await bot.PublishAsync(new AppNotice
                    {
                        Level = AppNoticeLevel.Error,
                        Summary = "Бот остановился из-за ошибки",
                        Detail = ex.Message
                    });
                }
            }
            finally
            {
                if (bot != null)
                    await bot.DisposeAsync();
            }
        }
    }
}
