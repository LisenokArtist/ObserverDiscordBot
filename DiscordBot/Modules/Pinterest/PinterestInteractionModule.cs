using Discord;
using Discord.Interactions;
using DiscordBot.Core;

namespace DiscordBot.Modules.Pinterest
{
    public class PinterestInteractionModule : InteractionModuleBase<SocketInteractionContext>
    {
        private readonly PinterestRepository _repository;

        public PinterestInteractionModule(CommandHandlingService handler)
        {
            _repository = handler._commands.GetRepository<PinterestRepository>();
        }

        #region Команды
        [CommandContextType(InteractionContextType.Guild, InteractionContextType.BotDm, InteractionContextType.PrivateChannel)]
        [SlashCommand(name: "pin", description: "Преобразовывает ссылку Pinterest на читаемую дискордом контент типа изображение или видео")]
        public async Task Pin(string url)
        {
            await DeferAsync();

            string result;
            try
            {
                result = await PinterestParser.FormatReplyAsync(url) ?? PinterestParser.FailureText;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                result = PinterestParser.FailureText;
            }

            await FollowupAsync(result);
        }

        [DefaultMemberPermissions(GuildPermission.Administrator)]
        [RequireBotPermission(GuildPermission.SendMessagesInThreads | GuildPermission.SendMessages)]
        [CommandContextType([InteractionContextType.Guild])]
        [SlashCommand(name: "pin-autoparse", description: "Автоматически преобразует ссылки Pinterest в сообщениях")]
        public async Task PinAutoparse(bool allow)
        {
            var ephemeral = true;
            await DeferAsync(ephemeral: ephemeral);

            var settings = _repository.GetSettings(Context.Guild.Id);
            if (settings != null)
            {
                settings.GuildName = Context.Guild.Name;
                settings.AllowAutoModifyMessages = allow;
                _repository.Update(settings);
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
                _repository.Add(settings);
                await FollowupAsync(text: "Новые настройки модуля сохранены", ephemeral: ephemeral);
            }
        }
        #endregion
    }
}
