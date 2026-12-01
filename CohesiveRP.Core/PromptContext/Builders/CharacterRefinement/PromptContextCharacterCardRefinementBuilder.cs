using System.Text;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI.BusinessObjects.Request;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.QueryModels.Chat;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;

namespace CohesiveRP.Core.PromptContext.Builders.CharacterRefinement
{
    /// <summary>
    /// Prompt builder of the character card refinements. These tasks belong to no chat, so the preset is the default one of the global ChatCompletionPresetsMap
    /// and no chat, persona or character reaches the elements (macros such as {{char}} must stay untouched).
    /// </summary>
    public class PromptContextCharacterCardRefinementBuilder : IPromptContextBuilder
    {
        private readonly ChatCompletionPresetType presetType;
        private readonly IPromptContextElementBuilderFactory promptContextElementBuilderFactory;
        private readonly IStorageService storageService;
        private readonly GlobalSettingsDbModel settings;
        private readonly BackgroundQueryDbModel linkedQuery;
        private ChatCompletionPresetsDbModel chatCompletionPreset;

        /// <param name="linkedQuery">Carries the refinement query id in LinkedId. Never stored, it only feeds the element builders.</param>
        public PromptContextCharacterCardRefinementBuilder(ChatCompletionPresetType presetType, IPromptContextElementBuilderFactory promptContextElementBuilderFactory, IStorageService storageService, GlobalSettingsDbModel settings, BackgroundQueryDbModel linkedQuery)
        {
            this.presetType = presetType;
            this.promptContextElementBuilderFactory = promptContextElementBuilderFactory;
            this.storageService = storageService;
            this.settings = settings;
            this.linkedQuery = linkedQuery;
        }

        public ChatCompletionPresetsDbModel GetChatCompletionPreset() => chatCompletionPreset;

        public async Task<IPromptContext> BuildAsync(string chatId)
        {
            string presetId = settings?.ChatCompletionPresetsMap?.Map?.FirstOrDefault(f => f.Type == presetType && f.IsDefault)?.ChatCompletionPresetId;
            if (presetId == null)
            {
                LoggingManager.LogToFile("8e0c4f12-5d63-4c59-9a17-3b2d6a41c9e0", $"Can't build the [{presetType}] prompt context. No default ChatCompletionPreset of this type is mapped in the global settings.");
                return null;
            }

            chatCompletionPreset = await storageService.GetChatCompletionPresetAsync(presetId);
            if (chatCompletionPreset?.Format?.OrderedElementsWithinTheGlobalPromptContext == null)
            {
                LoggingManager.LogToFile("c47b1a95-2e08-4d36-b6f4-0a9e5d7c3b18", $"Can't build the [{presetType}] prompt context. ChatCompletionPreset [{presetId}] was not found in storage.");
                return null;
            }

            List<IShareableContextLink> shareableLinks = new();
            StringBuilder str = new();
            foreach (PromptContextFormatElement contextElement in chatCompletionPreset.Format.OrderedElementsWithinTheGlobalPromptContext.Where(w => w != null && w.Enabled))
            {
                var builder = await promptContextElementBuilderFactory.GenerateBuilderAsync(contextElement, settings, null, linkedQuery, BackgroundQuerySystemTags.custom, null, null);
                if (builder == null)
                {
                    LoggingManager.LogToFile("2f9d6e03-a8b1-47c5-8d20-6e1c4b7a9f35", $"There was no builder from factory for [{contextElement.Tag}] tag context element.");
                    continue;
                }

                (string result, IShareableContextLink link) = await builder.BuildAsync();
                str.Append(result);
                shareableLinks.Add(link);
            }

            return new PromptContext
            {
                Value = str.ToString(),
                Messages =
                [
                    new OpenAIChatCompletionMessage
                    {
                        Role = OpenAIChatCompletionRole.system,
                        Content = str.ToString(),
                    }
                ],
                MaxTokensToGenerate = chatCompletionPreset.Format.MaxTokensToGenerate,
                ShareableContextLinks = shareableLinks,
                JsonSchemaName = chatCompletionPreset.Format.JsonSchemaName,
                JsonSchemaDocument = chatCompletionPreset.Format.JsonSchemaDocument,
            };
        }
    }
}
