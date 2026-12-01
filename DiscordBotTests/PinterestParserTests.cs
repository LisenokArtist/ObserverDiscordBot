using DiscordBot.Modules.Pinterest;

namespace DiscordBotTests
{
    public class PinterestParserTests
    {
        [Test]
        public async Task FormatReplyAsync_WithoutPin_ReturnsNull()
        {
            var result = await PinterestParser.FormatReplyAsync("просто текст https://regex101.com/");

            Assert.That(result, Is.Null);
        }

        [Test]
        public void Load_MissingFile_LeavesAutoParseOff()
        {
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            var options = PinterestOptions.Load(directory);

            Assert.That(options.AutoParseIncomingMessages, Is.False);
        }

        [Test]
        public void Load_ReadsFlagFromPinterestFile()
        {
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "pinterest.json"),
                """
                {
                  // комментарий допустим
                  "AutoParseIncomingMessages": true
                }
                """);

            var options = PinterestOptions.Load(directory);

            Assert.That(options.AutoParseIncomingMessages, Is.True);
        }
    }
}
