using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.DynamicCharacterCreator.BusinessObjects;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.PromptContext.Builders.Directive;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.LLMApiProvider;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.InteractiveUserInputQueries.BusinessObjects;
using CohesiveRP.Storage.DTOs;
using CohesiveRP.Storage.QueryModels.BackgroundQuery;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderProcessors.DynamicCharacterCreator
{
    internal class DynamicCharacterCreatorLLMQueryProcessor : LLMQueryProcessor
    {
        public const int NB_RETRIES_LIMIT = 5;

        public DynamicCharacterCreatorLLMQueryProcessor(
            ChatCompletionPresetType completionPresetType,
            BackgroundQuerySystemTags tag,
            BackgroundQueryDbModel backgroundQueryDbModel,
            IPromptContextBuilderFactory contextBuilderFactory,
            IPromptContextElementBuilderFactory promptContextElementBuilderFactory,
            IStorageService storageService,
            IHttpLLMApiProviderService httpLLMApiProviderService,
            ISummaryService summaryService) : base(
                completionPresetType,
                tag,
                backgroundQueryDbModel,
                contextBuilderFactory,
                promptContextElementBuilderFactory,
                storageService,
                httpLLMApiProviderService,
                summaryService)
        { }

        public override async Task<bool> ProcessCompletedQueryAsync()
        {
            if (!await base.ProcessCompletedQueryAsync())
            {
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                backgroundQueryDbModel.RetryCount++;
                return false;
            }

            // Deserialize the generic content into a valid Character
            try
            {
                LLMApiResponseMessage LLMmessage = messages.LastOrDefault();
                IShareableContextLink shareableContextLink = promptContext.ShareableContextLinks.FirstOrDefault(f => f.LinkedBuilder is PromptContextCharacterCreationBuilder);
                if (shareableContextLink == null)
                {
                    LoggingManager.LogToFile("a895742d-afff-4f93-97da-38aa4aee66a9", $"No ShareableContextLink of type [{nameof(PromptContextCharacterCreationBuilder)}] found.");
                    return false;
                }

                string characterJson = LLMResponseParser.ParseOnlyJson(messages.First().Content);
                Character characterFromLLMApi = JsonCommonSerializer.DeserializeFromString<Character>(characterJson);

                if (string.IsNullOrWhiteSpace(characterFromLLMApi?.Description) || string.IsNullOrWhiteSpace(characterFromLLMApi?.Name))
                {
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                // Add a brand new character
                string linkedInteractiveUserInputQueryId = backgroundQueryDbModel.LinkedId;
                AddCharacterQueryModel dbModel = new()
                {
                    Creator = "CoherentRp",
                    CreatorNotes = "Character was inferred from the story context and created dynamically.",
                    Tags = ["AUTO-GENERATED"],
                    Description = characterFromLLMApi.Description,
                    IncludeDescriptionInPrompt = false,
                    Name = characterFromLLMApi.Name.Trim(),
                    ImageGenerationConfiguration = new(),
                    ConciseDescription = null,
                    Scenario = null,
                    Personality = null,// TODO: generate one here
                };

                CharacterDbModel characterDbModel = await storageService.AddCharacterAsync(dbModel);
                if (characterDbModel == null)
                {
                    LoggingManager.LogToFile("d47f6cad-936d-42e8-8789-f829600ee932", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}] of Type [{tag}]. Couldn't create new character in storage.");
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                CharacterUtils.CreateCharacterAssets(characterDbModel.Name);

                // Update the chat to include that character
                var chat = await storageService.GetChatAsync(backgroundQueryDbModel.ChatId);
                bool chatUpdated = false;
                if (chat != null)
                {
                    if (chat.CharacterIds.All(a => a != characterDbModel.CharacterId))
                    {
                        chat.CharacterIds.Add(characterDbModel.CharacterId);
                    }

                    chatUpdated = await storageService.UpdateChatAsync(chat);
                }

                if (!chatUpdated)
                {
                    // Clean up the orphan character
                    await storageService.DeleteCharacterAsync(characterDbModel);
                    LoggingManager.LogToFile("543074253-0e7d-4720-8ece-66cd985e9c94", $"Couldn't update chat to include character [{characterDbModel.Name}]. Character that was created dynamically for this (now missing) chat was deleted.");
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                    return true;
                }

                // At this point, the character has been created successfully in the storage, we need to queue a backgroundQuery to create the related CharacterSheet and then the CharacterSheetInstance to link the character to the chat.
                await QueueBackgroundQueryToCreateCharacterSheetAsync(characterDbModel);

                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return true;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("ffbae5ea-622f-497d-9bd1-f3b31d04803b", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}]. Task will be set to Pending status for re-generation.", e);
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.RetryCount++;

                // If we've exceeded retry limit, give up and mark as error
                if (backgroundQueryDbModel.RetryCount >= NB_RETRIES_LIMIT)
                {
                    // This backgroundQuery goes to Error, but the interactive query (if any) does so too
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Error;
                    await MarkInteractiveQueryErrorAsync();
                }
                else
                {
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                }
                
                return false;
            }
        }

        private async Task MarkInteractiveQueryErrorAsync()
        {
            if (string.IsNullOrWhiteSpace(backgroundQueryDbModel.LinkedId))
                return;

            var interactiveQueries = await storageService.GetInteractiveUserInputQueriesAsync(q => q.InteractiveUserInputQueryId == backgroundQueryDbModel.LinkedId);
            if (interactiveQueries == null || interactiveQueries.Length <= 0)
                return;

            // All dependent interactive queries are set in Error
            foreach(var interactiveQuery in interactiveQueries)
            {
                interactiveQuery.Status = InteractiveUserInputStatus.Error;
                await storageService.UpdateInteractiveUserInputQueryAsync(interactiveQuery);
            }
        }

        private async Task QueueBackgroundQueryToCreateCharacterSheetAsync(CharacterDbModel characterDbModel)
        {
            if (characterDbModel == null)
                return;

            CreateBackgroundQueryQueryModel addCharacterSheetForCharacterQueryModel = new()
            {
                ChatId = backgroundQueryDbModel.ChatId,
                Priority = BackgroundQueryPriority.Lowest,
                LinkedId = JsonCommonSerializer.SerializeToString(new ShareableNewCharacterLinks { InteractiveUserInputQueryId = backgroundQueryDbModel.LinkedId, CharacterId = characterDbModel.CharacterId }),// Keep link to the initial InteractiveUserInputQuery
                Tags = [BackgroundQuerySystemTags.dynamicCharacterSheetCreation.ToString()],
                DependenciesTags = Enum.GetValues<BackgroundQuerySystemTags>()// this one is blocked by basically ANYTHING except the same type
                    .Where(w => w != BackgroundQuerySystemTags.dynamicCharacterSheetCreation)
                    .Select(s => s.ToString())
                    .ToList(),
            };

            await storageService.AddBackgroundQueryAsync(addCharacterSheetForCharacterQueryModel);
        }
    }
}
