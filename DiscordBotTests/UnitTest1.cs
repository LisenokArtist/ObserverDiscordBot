using DiscordBot.Modules.Monitor;
using DiscordBot.Modules.Pinterest;
using HtmlAgilityPack;
using Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;
using Newtonsoft.Json;
using System;
using System.Net.NetworkInformation;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;
using static System.Net.WebRequestMethods;

namespace DiscordBotTests
{
    public class Tests
    {
        [SetUp]
        public void Setup()
        {
        }

        [Test]
        public void Test1()
        {
            Assert.Pass();
        }

        [TestCase(arguments: ["https://pin.it/2EEOkdF5H"])]
        [TestCase(arguments: ["https://pin.it/1VTyeCjTF"])]
        [TestCase(arguments: ["https://pin.it/2wxN2vdKB"])]
        [TestCase(arguments: ["asdd"])]
        [TestCase(arguments: ["https://ru.pinterest.com/pin/840343611753455428/"])]
        [TestCase(arguments: ["https://ru.pinterest.com/pin/192880796535394380/"])] //битый пин, должен быть результат https://v1.pinimg.com/videos/mc/720p/e6/45/27/e6452782f0e3c253a6803ca2212e5bca.mp4
        [TestCase(arguments: ["https://ru.pinterest.com/pin/1105352302297962911/"])]
        public async Task GetContentFromPinTest(string url)
        {
            var result = await PinterestParser.GetContentFromPin(url);
            Console.WriteLine(result);
        }

        [TestCase(arguments: ["https://www.pinterest.ru/bastiennightheaven/dnd-decent-maps/"])]
        [TestCase(arguments: ["https://ru.pinterest.com/pin/790733647123200945/"])]
        [TestCase(arguments: ["https://ru.pinterest.com/pin/582301426866300054/"])]
        [TestCase(arguments: ["Ого, это ссылка на пин https://pin.it/6FbMfBaEh, которую надо распарсить"])]
        [TestCase(arguments: ["Ого, это ссылка на пин pin.it/6FbMfBaEh, которую надо распарсить"])]
        [TestCase(arguments: ["Я скинул несколько пинов на парсинг. https://regex101.com/ https://ru.pinterest.com/pin/939141328529559079/ https://ru.pinterest.com/pin/967077719983180101/"])]
        public async Task ModifyMessageWithPinUrl(string msg)
        {
            var content = msg;
            string pattern = @"https?:\/\/(www\.)?[-a-zA-Z0-9@:%._\+~#=]{2,256}\.[a-z]{2,4}\b([-a-zA-Z0-9@:%_\+.~#?&//=]*)";
            var matches = Regex.Matches(content, pattern);
            foreach (Match m in matches.Cast<Match>())
            {
                var getReplacement = await PinterestParser.GetContentFromPin(m.Value);
                content = Regex.Replace(content, m.Value, getReplacement);
            }

            Console.WriteLine($"Original: {msg}{Environment.NewLine}New: {content}");
        }

        [TestCase(arguments: ["Я скинул несколько пинов на парсинг. https://regex101.com/ https://ru.pinterest.com/pin/939141328529559079/ https://ru.pinterest.com/pin/967077719983180101/"])]
        public void ExtractPinterestLinksTest(string text)
        {
            var result = PinterestModule.ExtractPinterestLinks(text);
            Console.WriteLine(string.Join(Environment.NewLine, result));
        }
        
        [Test]
        public void ExtractDirectMessagePinLinks_FindsPinsWithoutCommands()
        {
            var text = "Ого, это ссылка на пин pin.it/6FbMfBaEh, и ещё https://ru.pinterest.com/pin/939141328529559079/ плюс https://regex101.com/";
            var result = PinterestParser.ExtractDirectMessagePinLinks(text).ToArray();

            Assert.That(result, Is.EqualTo(new[]
            {
                "https://pin.it/6FbMfBaEh",
                "https://ru.pinterest.com/pin/939141328529559079/"
            }));
        }

        [Test]
        public async Task GetContentFromPin_StoryPinWithDirectMp4_ReturnsMp4()
        {
            var result = await PinterestParser.GetContentFromPin("https://ru.pinterest.com/pin/840343611753455428/");
            Assert.That(result, Is.EqualTo("https://v1.pinimg.com/videos/iht/720p/7e/1f/d5/7e1fd58fb1f3e00864e7a49e3621bb5d.mp4"));
        }

        [Test]
        public async Task GetContentFromPin_StoryPinVideo_ReturnsMp4InsteadOfPreview()
        {
            var result = await PinterestParser.GetContentFromPin("https://pin.it/6sx3rTrks");
            Assert.That(result, Is.EqualTo("https://v1.pinimg.com/videos/iht/expMp4/aa/ec/52/aaec5285fb57c01b41ccc80bbe86bda4_720w.mp4"));
        }

        [Test]
        public async Task GetContentFromPin_VersionedHlsStoryPin_ReturnsMp4InsteadOfPreview()
        {
            var result = await PinterestParser.GetContentFromPin("https://pin.it/5She4zARG");
            Assert.That(result, Is.EqualTo("https://v1.pinimg.com/videos/iht/expMp4/63/cf/e5/63cfe5d9faceeb25a256548d3469f06d_720w.mp4"));
        }

        [Test]
        public async Task GetContentFromPin_ShortLinkSentToHomepage_ReturnsPinImage()
        {
            var result = await PinterestParser.GetContentFromPin("https://pin.it/4jiUqtowc");
            Assert.That(result, Is.EqualTo("https://i.pinimg.com/originals/53/02/fb/5302fb75e70c1a41f728acce302ba537.jpg"));
        }

        [Test]
        public async Task GetContentFromPin_LowerResolutionStoryPin_ReturnsHighestMp4()
        {
            var result = await PinterestParser.GetContentFromPin("https://pin.it/3i0FBHKbH");
            Assert.That(result, Is.EqualTo("https://v1.pinimg.com/videos/iht/expMp4/3d/bc/42/3dbc423584f647ecbeb553c7d6bc161a_540w.mp4"));
        }

        [Test]
        public async Task GetContentFromPin_Video_ReturnsMp4()
        {
            var result = await PinterestParser.GetContentFromPin("https://ru.pinterest.com/pin/192880796535394380/");
            Assert.That(result, Is.EqualTo("https://v1.pinimg.com/videos/mc/720p/e6/45/27/e6452782f0e3c253a6803ca2212e5bca.mp4"));
        }

        [TestCase(arguments: ["https://v1.pinimg.com/videos/iht/720p/e6/45/27/e6452782f0e3c253a6803ca2212e5bca.mp4"])] 
        [TestCase(arguments: ["https://v1.pinimg.com/videos/mc/720p/e6/45/27/e6452782f0e3c253a6803ca2212e5bca.mp4"])]
        public async Task ValidateLinkTest(string url)
        {
            using (var client = new HttpClient())
            {
                var result = await PinterestParser.ValidateLink(client, url);
                Console.WriteLine(result);
            }
        }
    }
}