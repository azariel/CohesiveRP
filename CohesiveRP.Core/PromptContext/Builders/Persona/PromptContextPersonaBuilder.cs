using System.Text;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Utils;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;
using CohesiveRP.Storage.DataAccessLayer.Chats;

namespace CohesiveRP.Core.PromptContext.Builders.Directive
{
    public class PromptContextPersonaBuilder : IPromptContextElementBuilder
    {
        private IStorageService storageService;
        private PromptContextFormatElement promptContextFormatElement;
        private ChatDbModel chatDbModel;
        private PersonaDbModel personaLinkedToChat;

        public PromptContextPersonaBuilder(IStorageService storageService, PromptContextFormatElement promptContextFormatElement, ChatDbModel chatDbModel, PersonaDbModel personaLinkedToChat)
        {
            this.storageService = storageService;
            this.promptContextFormatElement = promptContextFormatElement;
            this.chatDbModel = chatDbModel;
            this.personaLinkedToChat = personaLinkedToChat;
        }

        public async Task<(string, IShareableContextLink)> BuildAsync()
        {
            if(chatDbModel?.PersonaId == null)
            {
                return (null, new ShareableContextLink{ LinkedBuilder = this });
            }

            var persona = await storageService.GetPersonaByIdAsync(chatDbModel.PersonaId);
            return ($"{promptContextFormatElement?.Options?.Format?
                .Replace("{{player_persona}}", persona?.Description)
                .InjectMacros(personaLinkedToChat?.Name)}", new ShareableContextLink { LinkedBuilder = this });
        }
    }
}
