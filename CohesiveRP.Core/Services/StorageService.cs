using System.ComponentModel;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.CharacterCards;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeArchitecture;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeDirection;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.ProseGuardian;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.Reflection;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.CharactersCohesionEnforcement;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.ProseCohesion;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.StyleCohesion;
using CohesiveRP.Storage.DataAccessLayer.InteractiveUserInputQueries;
using CohesiveRP.Storage.DataAccessLayer.LorebookInstances;
using CohesiveRP.Storage.DataAccessLayer.Messages;
using CohesiveRP.Storage.DataAccessLayer.Messages.Hot;
using CohesiveRP.Storage.DataAccessLayer.SceneAnalyzer;
using CohesiveRP.Storage.DataAccessLayer.SceneTracker;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.DataAccessLayer.Settings.ChatCompletionPresets;
using CohesiveRP.Storage.DataAccessLayer.Summary.Short;
using CohesiveRP.Storage.DataAccessLayer.Users;
using CohesiveRP.Storage.QueryModels.BackgroundQuery;
using CohesiveRP.Storage.QueryModels.Chat;
using CohesiveRP.Storage.QueryModels.Lorebooks;
using CohesiveRP.Storage.QueryModels.Message;
using CohesiveRP.Storage.QueryModels.Personas;

namespace CohesiveRP.Core.Services
{
    /// <summary>
    /// Expose and handle operations to the Storage service.
    /// </summary>
    public class StorageService : IStorageService
    {
        private IChatsDal chatsDal;
        private ICharactersDal charactersDal;
        private ICharacterSheetsDal characterSheetsDal;
        private ICharacterSheetInstancesDal characterSheetInstancesDal;
        private IChatCharactersRollsDal chatCharactersRollsDal;
        private IPersonasDal personasDal;
        private ILorebooksDal lorebooksDal;
        private ILorebookInstanceDal lorebookInstancesDal;
        private IMessagesDal messagesDal;
        private IGlobalSettingsDal globalSettingsDal;
        private IChatCompletionPresetsDal chatCompletionPresetsDal;
        private IBackgroundQueriesDal backgroundQueriesDal;
        private ILLMApiQueriesDal llmApiQueriesDal;
        private ISummaryDal summaryDal;
        private ISceneTrackerDal sceneTrackerDal;
        private ISceneAnalyzerDal sceneAnalyzerDal;
        private IInteractiveUserInputDal interactiveUserInputDal;
        private IIllustrationQueryDal illustrationQueriesDal;
        private ICharactersCohesionEnforcementsDal cohesionEnforcementsDal;
        private INarrativeArchitecturesDal narrativeArchitecturesDal;
        private INarrativeDirectionsDal narrativeDirectionsDal;
        private IProseGuardiansDal proseGuardiansDal;
        private IReflectionDal reflectionsDal;
        private IProseCohesionDal proseCohesionsDal;
        private IStyleCohesionsDal styleCohesionsDal;
        private ICharacterCardRefinementDal characterCardRefinementQueriesDal;

        public StorageService(
            IChatsDal chatsDal,
            ICharactersDal charactersDal,
            ICharacterSheetsDal characterSheetsDal,
            ICharacterSheetInstancesDal characterSheetInstancesDal,
            IChatCharactersRollsDal chatCharactersRollsDal,
            IPersonasDal personasDal,
            ILorebooksDal lorebooksDal,
            ILorebookInstanceDal lorebookInstancesDal,
            IMessagesDal messagesDal,
            IGlobalSettingsDal globalSettingsDal,
            IChatCompletionPresetsDal chatCompletionPresetsDal,
            IBackgroundQueriesDal backgroundQueriesDal,
            ILLMApiQueriesDal llmApiQueriesDal,
            ISummaryDal summaryDal,
            ISceneTrackerDal sceneTrackerDal,
            ISceneAnalyzerDal sceneAnalyzerDal,
            IInteractiveUserInputDal interactiveUserInputDal,
            IIllustrationQueryDal illustrationQueriesDal,
            ICharactersCohesionEnforcementsDal cohesionEnforcementsDal,
            INarrativeArchitecturesDal narrativeArchitecturesDal,
            INarrativeDirectionsDal narrativeDirectionsDal,
            IProseGuardiansDal proseGuardiansDal,
            IReflectionDal reflectionsDal,
            IProseCohesionDal proseCohesionsDal,
            IStyleCohesionsDal styleCohesionsDal,
            ICharacterCardRefinementDal characterCardRefinementQueriesDal)
        {
            this.chatsDal = chatsDal;
            this.charactersDal = charactersDal;
            this.characterSheetsDal = characterSheetsDal;
            this.characterSheetInstancesDal = characterSheetInstancesDal;
            this.chatCharactersRollsDal = chatCharactersRollsDal;
            this.personasDal = personasDal;
            this.lorebooksDal = lorebooksDal;
            this.lorebookInstancesDal = lorebookInstancesDal;
            this.messagesDal = messagesDal;
            this.globalSettingsDal = globalSettingsDal;
            this.chatCompletionPresetsDal = chatCompletionPresetsDal;
            this.backgroundQueriesDal = backgroundQueriesDal;
            this.llmApiQueriesDal = llmApiQueriesDal;
            this.summaryDal = summaryDal;
            this.sceneTrackerDal = sceneTrackerDal;
            this.sceneAnalyzerDal = sceneAnalyzerDal;
            this.interactiveUserInputDal = interactiveUserInputDal;
            this.illustrationQueriesDal = illustrationQueriesDal;
            this.cohesionEnforcementsDal = cohesionEnforcementsDal;
            this.narrativeArchitecturesDal = narrativeArchitecturesDal;
            this.narrativeDirectionsDal = narrativeDirectionsDal;
            this.proseGuardiansDal = proseGuardiansDal;
            this.reflectionsDal = reflectionsDal;
            this.proseCohesionsDal = proseCohesionsDal;
            this.styleCohesionsDal = styleCohesionsDal;
            this.characterCardRefinementQueriesDal = characterCardRefinementQueriesDal;
        }

        // Chats
        public async Task<ChatDbModel> AddChatAsync(CreateChatQueryModel queryModel)
        {
            // If the new chat to create isn't linked to a chat completion preset configuration
            if (queryModel != null && (queryModel.SelectedChatCompletionPresets == null || queryModel.SelectedChatCompletionPresets.Count <= 0))
            {
                try
                {
                    // Fetch defaults from globalSettings
                    var globalSettings = await GetGlobalSettingsAsync();
                    var defaultChatCompletionPresets = globalSettings.ChatCompletionPresetsMap.Map.Where(w => w.IsDefault).ToArray();

                    List<ChatCompletionPresetsMapElement> defaultChatCompletionPresetsFiltered = [];
                    foreach (var defaultChatCompletionPreset in defaultChatCompletionPresets)
                    {
                        if (defaultChatCompletionPresetsFiltered.Any(a => a.Type == defaultChatCompletionPreset.Type))
                        {
                            continue;
                        }

                        defaultChatCompletionPresetsFiltered.Add(defaultChatCompletionPreset);
                    }

                    queryModel.SelectedChatCompletionPresets =
                    [
                        ..defaultChatCompletionPresetsFiltered.Select(s=> new ChatCompletionPresetSelection
                        {
                            ChatCompletionPresetId = s.ChatCompletionPresetId,
                            Type = s.Type,
                        }),
                    ];
                } catch (Exception e)
                {
                    LoggingManager.LogToFile("73d8e0f2-2e34-4624-9c79-baedde5d3e40", $"Couldn't force default ChatCompletionPresets on the new Chat. Chat can't be created without ChatCompletionPresets. Either fix the default presets or specify them.", e);
                    return null; ;
                }
            }

            return await chatsDal.CreateChatAsync(queryModel);
        }

        public async Task<ChatDbModel[]> GetAllChatsAsync() => await chatsDal.GetChatsAsync();
        public async Task<ChatDbModel> GetChatAsync(string chatId) => await chatsDal.GetChatByIdAsync(chatId);
        public async Task<bool> UpdateChatAsync(ChatDbModel dbModel) => await chatsDal.UpdateChatAsync(dbModel);
        public async Task<bool> DeleteChatAsync(string chatId) => await chatsDal.DeleteChatAsync(chatId);

        // Characters
        public async Task<CharacterDbModel[]> GetCharactersAsync() => await charactersDal.GetCharactersAsync();
        public async Task<CharacterDbModel> GetCharacterByIdAsync(string characterId) => await charactersDal.GetCharacterByIdAsync(characterId);
        public async Task<CharacterDbModel> AddCharacterAsync(AddCharacterQueryModel queryModel) => await charactersDal.AddCharacterAsync(queryModel);
        public async Task<bool> UpdateCharacterAsync(CharacterDbModel characterDbModel) => await charactersDal.UpdateCharacterAsync(characterDbModel);
        public async Task<bool> SetLinkedCharacterIdsAsync(string characterId, List<string> linkedCharacterIds) => await charactersDal.SetLinkedCharacterIdsAsync(characterId, linkedCharacterIds);
        public async Task<bool> DeleteCharacterAsync(CharacterDbModel characterDbModel) => await charactersDal.DeleteCharacterAsync(characterDbModel);

        // Pathfinder.CharacterSheets
        public async Task<CharacterSheetDbModel[]> GetCharacterSheetsAsync() => await characterSheetsDal.GetCharacterSheetsAsync();
        public async Task<CharacterSheetDbModel[]> GetCharacterSheetsByFuncAsync(Func<CharacterSheetDbModel, bool> func) => await characterSheetsDal.GetCharacterSheetsByFuncAsync(func);
        public async Task<CharacterSheetDbModel> GetCharacterSheetByCharacterIdAsync(string characterId) => await characterSheetsDal.GetCharacterSheetByCharacterIdAsync(characterId);
        public async Task<CharacterSheetDbModel> AddCharacterSheetAsync(CharacterSheetDbModel dbModel) => await characterSheetsDal.AddCharacterSheetAsync(dbModel);
        public async Task<bool> UpdateCharacterSheetAsync(CharacterSheetDbModel dbModel) => await characterSheetsDal.UpdateCharacterSheetAsync(dbModel);
        public async Task<bool> DeleteCharacterSheetAsync(CharacterSheetDbModel dbModel) => await characterSheetsDal.DeleteCharacterSheetAsync(dbModel);

        // Pathfinder.CharacterSheetInstances
        public async Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesAsync() => await characterSheetInstancesDal.GetCharacterSheetInstancesAsync();
        public async Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesByFuncAsync(Func<CharacterSheetInstancesDbModel, bool> func) => await characterSheetInstancesDal.GetCharacterSheetInstancesByFuncAsync(func);
        public async Task<CharacterSheetInstancesDbModel> GetCharacterSheetsInstanceByChatIdAsync(string chatId) => await characterSheetInstancesDal.GetCharacterSheetsInstanceByChatIdAsync(chatId);
        public async Task<CharacterSheetInstancesDbModel> AddCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel) => await characterSheetInstancesDal.AddCharacterSheetsInstanceAsync(dbModel);
        public async Task<bool> UpdateCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel) => await characterSheetInstancesDal.UpdateCharacterSheetsInstanceAsync(dbModel);
        public async Task<bool> MutateCharacterSheetInstancesAsync(string chatId, Func<CharacterSheetInstancesDbModel, Task<bool>> mutator) => await characterSheetInstancesDal.MutateCharacterSheetInstancesAsync(chatId, mutator);
        public async Task<bool> DeleteCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel) => await characterSheetInstancesDal.DeleteCharacterSheetsInstanceAsync(dbModel);
        public async Task<bool> DeleteCharacterSheetsInstanceAsync(Func<CharacterSheetInstancesDbModel, bool> func) => await characterSheetInstancesDal.DeleteCharacterSheetsInstanceAsync(func);

        // Pathfinder.ChatCharactersRolls
        public async Task<ChatCharactersRollsDbModel[]> GetChatCharactersRollsAsync() => await chatCharactersRollsDal.GetChatCharactersRollsAsync();
        public async Task<ChatCharactersRollsDbModel[]> GetChatCharactersRollsByFuncAsync(Func<ChatCharactersRollsDbModel, bool> func) => await chatCharactersRollsDal.GetChatCharactersRollsByFuncAsync(func);
        public async Task<ChatCharactersRollsDbModel> GetChatCharactersRollsByChatIdAsync(string chatId) => await chatCharactersRollsDal.GetChatCharactersRollsEntrybyChatIdAsync(chatId);
        public async Task<ChatCharactersRollsDbModel> AddChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel) => await chatCharactersRollsDal.AddChatCharactersRollsAsync(dbModel);
        public async Task<bool> UpdateChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel) => await chatCharactersRollsDal.UpdateChatCharactersRollsAsync(dbModel);
        public async Task<bool> DeleteChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel) => await chatCharactersRollsDal.DeleteChatCharactersRollsAsync(dbModel);

        // Personas
        public async Task<PersonaDbModel[]> GetPersonasAsync() => await personasDal.GetPersonasAsync();
        public async Task<PersonaDbModel> GetPersonaByIdAsync(string personaId) => await personasDal.GetPersonaByIdAsync(personaId);
        public async Task<bool> UpdatePersonaAsync(PersonaDbModel personaDbModel) => await personasDal.UpdatePersonaAsync(personaDbModel);
        public async Task<bool> DeletePersonaAsync(PersonaDbModel personaDbModel) => await personasDal.DeletePersonaAsync(personaDbModel);
        public async Task<PersonaDbModel> AddPersonaAsync(AddPersonaQueryModel queryModel) => await personasDal.AddPersonaAsync(queryModel);

        // Lorebooks
        public async Task<LorebookDbModel[]> GetLorebooksAsync() => await lorebooksDal.GetLorebooksAsync();
        public async Task<LorebookDbModel[]> GetLorebooksAsync(Func<LorebookDbModel, bool> func) => await lorebooksDal.GetLorebooksByFuncAsync(func);
        public async Task<LorebookDbModel> GetLorebookByIdAsync(string lorebookId) => await lorebooksDal.GetLorebookByIdAsync(lorebookId);
        public async Task<bool> UpdateLorebookAsync(LorebookDbModel lorebookDbModel) => await lorebooksDal.UpdateLorebookAsync(lorebookDbModel);
        public async Task<bool> DeleteLorebookAsync(LorebookDbModel lorebookDbModel) => await lorebooksDal.DeleteLorebookAsync(lorebookDbModel);
        public async Task<LorebookDbModel> AddEmptyLorebookAsync() => await lorebooksDal.AddLorebookAsync(new AddLorebookQueryModel { Name = $"New Lorebook ({Guid.NewGuid()})", Entries = [] });
        public async Task<LorebookDbModel> AddLorebookAsync(LorebookDbModel dbModel) => await lorebooksDal.AddLorebookAsync(dbModel);

        // Lorebook Instances
        public async Task<LorebookInstanceDbModel[]> GetLorebookInstancesAsync() => await lorebookInstancesDal.GetLorebookInstancesAsync();
        public async Task<LorebookInstanceDbModel[]> GetLorebookInstancesAsync(Func<LorebookInstanceDbModel, bool> func) => await lorebookInstancesDal.GetLorebookInstancesAsync(func);
        public async Task<LorebookInstanceDbModel> AddLorebookInstanceAsync(LorebookInstanceDbModel dbModel) => await lorebookInstancesDal.AddLorebookInstanceAsync(dbModel);
        public async Task<bool> UpdateLorebookInstanceAsync(LorebookInstanceDbModel lorebookDbModel) => await lorebookInstancesDal.UpdateLorebookInstanceAsync(lorebookDbModel);
        public async Task<bool> DeleteLorebookInstanceAsync(string chatId) => await lorebookInstancesDal.DeleteLorebookInstanceAsync(chatId);

        // Messages
        public async Task<HotMessagesDbModel> GetAllHotMessagesAsync(string chatId) => await messagesDal.GetHotMessagesAsync(chatId);
        public async Task<IMessageDbModel> GetSpecificMessageAsync(string chatId, string messageId) => await messagesDal.GetMessageByIdAsync(chatId, messageId);
        public async Task<IMessageDbModel> AddMessageAsync(CreateMessageQueryModel message) => await messagesDal.CreateOrUpdateMessageAsync(message);
        public async Task<bool> UpdateHotMessagesAsync(HotMessagesDbModel messages) => await messagesDal.UpdateHotMessagesAsync(messages);
        public async Task<bool> UpdateHotMessageAsync(string chatId, MessageDbModel message) => await messagesDal.UpdateHotMessageAsync(chatId, message);
        public async Task<bool> DeleteSpecificMessageAsync(string chatId, string messageId) => await messagesDal.DeleteSpecificMessageAsync(chatId, messageId);
        public async Task<bool> DeleteColdMessagesAsync(string chatId)  => await messagesDal.DeleteColdMessageAsync(chatId);
        public async Task<bool> DeleteHotMessagesAsync(string chatId)  => await messagesDal.DeleteHotMessageAsync(chatId);

        // Settings
        public async Task<GlobalSettingsDbModel> GetGlobalSettingsAsync() => await globalSettingsDal.GetGlobalSettingsAsync();
        public async Task<bool> UpdateGlobalSettingsAsync(GlobalSettingsDbModel dbModel) => await globalSettingsDal.UpdateGlobalSettingsAsync(dbModel);

        // BackgroundQueries
        public async Task<BackgroundQueryDbModel> AddBackgroundQueryAsync(CreateBackgroundQueryQueryModel queryModel) => await backgroundQueriesDal.CreateBackgroundQueryAsync(queryModel);
        public async Task<BackgroundQueryDbModel> GetBackgroundQueryAsync(string queryId) => await backgroundQueriesDal.GetBackgroundQueryAsync(queryId);
        public async Task<BackgroundQueryDbModel[]> GetPendingOrProcessingBackgroundQueryAsync() => await backgroundQueriesDal.GetPendingOrProcessingBackgroundQueryAsync();
        public async Task<BackgroundQueryDbModel[]> GetBackgroundQueriesByChatIdAsync(string chatId) => await backgroundQueriesDal.GetBackgroundQueriesByChatIdAsync(chatId);
        public async Task<bool> UpdateBackgroundQueryAsync(BackgroundQueryDbModel backgroundQueryDbModel) => await backgroundQueriesDal.UpdateBackgroundQueryAsync(backgroundQueryDbModel);
        public async Task<bool> DeleteBackgroundQueriesByChatIdAsync(string chatId) => await backgroundQueriesDal.DeleteBackgroundQueriesByChatIdAsync(chatId);

        // InteractiveUserInputQueries
        public async Task<InteractiveUserInputDbModel[]> GetInteractiveUserInputQueriesAsync(Func<InteractiveUserInputDbModel, bool> func) => await interactiveUserInputDal.GetInteractiveUserInputQueriesAsync(func);
        public async Task<InteractiveUserInputDbModel[]> GetInteractiveUserInputQueriesAsync() => await interactiveUserInputDal.GetInteractiveUserInputQueriesAsync();
        public async Task<InteractiveUserInputDbModel> AddInteractiveUserInputQueryAsync(InteractiveUserInputDbModel interactiveUserInputDbModel) => await interactiveUserInputDal.AddInteractiveUserInputQueryAsync(interactiveUserInputDbModel);
        public async Task<bool> UpdateInteractiveUserInputQueryAsync(InteractiveUserInputDbModel interactiveUserInputDbModel) => await interactiveUserInputDal.UpdateInteractiveUserInputQueryAsync(interactiveUserInputDbModel);
        public async Task<bool> DeleteInteractiveUserInputQueryAsync(string interactiveUserInputQueryId) => await interactiveUserInputDal.DeleteInteractiveUserInputQueryAsync(interactiveUserInputQueryId);
        public async Task<bool> DeleteInteractiveUserInputQueryAsync(Func<InteractiveUserInputDbModel, bool> func) => await interactiveUserInputDal.DeleteInteractiveUserInputQueryAsync(func);

        // IllustrationQueries
        public async Task<IllustrationQueryDbModel[]> GetIllustrationQueriesAsync(Func<IllustrationQueryDbModel, bool> func) => await illustrationQueriesDal.GetIllustrationQueriesAsync(func);
        public async Task<IllustrationQueryDbModel> AddIllustrationQueryAsync(IllustrationQueryDbModel illustrationQueryDbModel) => await illustrationQueriesDal.AddIllustrationQueryAsync(illustrationQueryDbModel);
        public async Task<bool> UpdateIllustrationQueryAsync(IllustrationQueryDbModel illustrationQueryDbModel) => await illustrationQueriesDal.UpdateIllustrationQueryAsync(illustrationQueryDbModel);
        public async Task<bool> DeleteIllustrationQueryAsync(string illustrationQueryId) => await illustrationQueriesDal.DeleteIllustrationQueryAsync(illustrationQueryId);
        public async Task<bool> DeleteIllustrationQueryAsync(Func<IllustrationQueryDbModel, bool> func) => await illustrationQueriesDal.DeleteIllustrationQueryAsync(func);

        // CharacterCardsQueries (background tasks)
        public async Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync(Func<CharacterCardRefinementDbModel, bool> func) => await characterCardRefinementQueriesDal.GetCharacterCardRefinementQueriesAsync(func);
        public async Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync() => await characterCardRefinementQueriesDal.GetCharacterCardRefinementQueriesAsync();
        public async Task<CharacterCardRefinementDbModel> AddCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel) => await characterCardRefinementQueriesDal.AddCharacterCardRefinementQueryAsync(dbModel);
        public async Task<bool> UpdateCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel) => await characterCardRefinementQueriesDal.UpdateCharacterCardRefinementQueryAsync(dbModel);
        public async Task<bool> DeleteCharacterCardRefinementQueryAsync(string characterCardRefinementQueryId) => await characterCardRefinementQueriesDal.DeleteCharacterCardRefinementQueryAsync(characterCardRefinementQueryId);
        public async Task<bool> DeleteCharacterCardRefinementQueryAsync(Func<CharacterCardRefinementDbModel, bool> func) => await characterCardRefinementQueriesDal.DeleteCharacterCardRefinementQueryAsync(func);

        // ChatCompletionPresets
        public async Task<ChatCompletionPresetsDbModel[]> GetChatCompletionPresetsAsync() => await chatCompletionPresetsDal.GetChatCompletionPresetsAsync();
        public async Task<ChatCompletionPresetsDbModel> GetChatCompletionPresetAsync(string chatCompletionPresetId) => await chatCompletionPresetsDal.GetChatCompletionPresetAsync(chatCompletionPresetId);
        public async Task<ChatCompletionPresetsDbModel> AddChatCompletionPresetAsync(ChatCompletionPresetsDbModel dbModel) => await chatCompletionPresetsDal.AddChatCompletionPresetAsync(dbModel);
        public async Task<bool> UpdateChatCompletionPresetAsync(ChatCompletionPresetsDbModel currentChatCompletionPreset) => await chatCompletionPresetsDal.UpdateChatCompletionPresetAsync(currentChatCompletionPreset);
        public async Task<bool> DeleteChatCompletionPresetAsync(string chatCompletionPresetId) => await chatCompletionPresetsDal.DeleteChatCompletionPresetAsync(chatCompletionPresetId);

        // LLMQueries
        public async Task<LLMApiQueryDbModel[]> GetQueriesOnLLMApisAsync(string tag) => await llmApiQueriesDal.GetQueriesOnLLMApisAsync(tag);
        public async Task<LLMApiQueryDbModel> AddNewQueryAsync(LLMApiQueryDbModel newQuery) => await llmApiQueriesDal.AddNewQueryAsync(newQuery);
        public async Task<bool> DeleteQueryByIdAsync(string lLMApiQueryId) => await llmApiQueriesDal.DeleteQueryByIdAsync(lLMApiQueryId);

        // Summary
        public async Task<ISummaryEntryDbModel> AddShortTermSummaryAsync(CreateSummaryQueryModel queryModel) => await summaryDal.AddShortTermSummaryAsync(queryModel);
        public async Task<ISummaryEntryDbModel> AddMediumTermSummaryAsync(CreateSummaryQueryModel queryModel) => await summaryDal.AddMediumTermSummaryAsync(queryModel);
        public async Task<ISummaryEntryDbModel> AddLongTermSummaryAsync(CreateSummaryQueryModel queryModel) => await summaryDal.AddLongTermSummaryAsync(queryModel);
        public async Task<ISummaryEntryDbModel> AddExtraTermSummaryAsync(CreateSummaryQueryModel queryModel) => await summaryDal.AddExtraTermSummaryAsync(queryModel);
        public async Task<ISummaryEntryDbModel> AddOverflowTermSummaryAsync(CreateSummaryQueryModel queryModel) => await summaryDal.AddOverflowTermSummaryAsync(queryModel);
        public async Task<SummaryDbModel> GetSummaryAsync(string chatId) => await summaryDal.GetSummaryAsync(chatId);
        public async Task<bool> DeleteShortTermSummariesEntriesAsync(string chatId, string[] summariesIds) => await summaryDal.DeleteShortTermSummariesEntriesAsync(chatId, summariesIds);
        public async Task<bool> DeleteMediumTermSummariesEntriesAsync(string chatId, string[] summariesIds) => await summaryDal.DeleteMediumTermSummariesEntriesAsync(chatId, summariesIds);
        public async Task<bool> DeleteLongTermSummariesEntriesAsync(string chatId, string[] summariesIds) => await summaryDal.DeleteLongTermSummariesEntriesAsync(chatId, summariesIds);
        public async Task<bool> DeleteExtraTermSummariesEntriesAsync(string chatId, string[] summariesIds) => await summaryDal.DeleteExtraTermSummariesEntriesAsync(chatId, summariesIds);
        public async Task<bool> DeleteOverflowTermSummariesEntriesAsync(string chatId, string[] summariesIds) => await summaryDal.DeleteOverflowTermSummariesEntriesAsync(chatId, summariesIds);
        public async Task<bool> DeleteSummaryFromChatIdAsync(string chatId) => await summaryDal.DeleteSummaryFromChatIdAsync(chatId);
        public async Task<bool> UpdateSummaryAsync(SummaryDbModel dbModel) => await summaryDal.UpdateSummaryAsync(dbModel);

        // SceneTracker
        public async Task<SceneTrackerDbModel> GetSceneTrackerAsync(string chatId) => await sceneTrackerDal.GetSceneTrackerAsync(chatId);
        public async Task<SceneTrackerDbModel> AddSceneTrackerAsync(SceneTrackerDbModel queryModel) => await sceneTrackerDal.AddSceneTrackerAsync(queryModel);
        public async Task<SceneTrackerDbModel> CreateOrUpdateSceneTrackerAsync(SceneTrackerDbModel queryModel, bool autoUpdatePreviousContent) => await sceneTrackerDal.CreateOrUpdateSceneTrackerAsync(queryModel, autoUpdatePreviousContent);
        public async Task<bool> DeleteSceneTrackerAsync(string chatId) => await sceneTrackerDal.DeleteSceneTrackerAsync(chatId);

        // SceneAnalyzer
        public async Task<SceneAnalyzerDbModel> GetSceneAnalyzerAsync(string chatId) => await sceneAnalyzerDal.GetSceneAnalyzerAsync(chatId);
        public async Task<SceneAnalyzerDbModel> AddSceneAnalyzerAsync(SceneAnalyzerDbModel dbModel) => await sceneAnalyzerDal.AddSceneAnalyzerAsync(dbModel);
        public async Task<SceneAnalyzerDbModel> CreateOrUpdateSceneAnalyzerAsync(SceneAnalyzerDbModel dbModel) => await sceneAnalyzerDal.CreateOrUpdateSceneAnalyzerAsync(dbModel);
        public async Task<bool> DeleteSceneAnalyzerAsync(string chatId) => await sceneAnalyzerDal.DeleteSceneAnalyzerAsync(chatId);

        // CharactersCohesionEnforcement
        public async Task<CharactersCohesionEnforcementDbModel[]> GetCharactersCohesionEnforcementsAsync(Func<CharactersCohesionEnforcementDbModel, bool> func) => await cohesionEnforcementsDal.GetCharactersCohesionEnforcementsAsync(func);
        public async Task<CharactersCohesionEnforcementDbModel> AddCharactersCohesionEnforcementAsync(CharactersCohesionEnforcementDbModel dbModel) => await cohesionEnforcementsDal.AddCharactersCohesionEnforcementAsync(dbModel);
        public async Task<CharactersCohesionEnforcementDbModel> UpdateCharactersCohesionEnforcementAsync(CharactersCohesionEnforcementDbModel dbModel) => await cohesionEnforcementsDal.UpdateCharactersCohesionEnforcementAsync(dbModel);
        public async Task<bool> DeleteCharactersCohesionEnforcementsAsync(Func<CharactersCohesionEnforcementDbModel, bool> func) => await cohesionEnforcementsDal.DeleteCharactersCohesionEnforcementAsync(func);

        // NarrativeArchitecture
        public async Task<NarrativeArchitectureDbModel[]> GetNarrativeArchitecturesAsync(Func<NarrativeArchitectureDbModel, bool> func) => await narrativeArchitecturesDal.GetNarrativeArchitecturesAsync(func);
        public async Task<NarrativeArchitectureDbModel> AddNarrativeArchitectureAsync(NarrativeArchitectureDbModel dbModel) => await narrativeArchitecturesDal.AddNarrativeArchitectureAsync(dbModel);
        public async Task<NarrativeArchitectureDbModel> UpdateNarrativeArchitectureAsync(NarrativeArchitectureDbModel dbModel) => await narrativeArchitecturesDal.UpdateNarrativeArchitectureAsync(dbModel);
        public async Task<bool> DeleteNarrativeArchitecturesAsync(Func<NarrativeArchitectureDbModel, bool> func) => await narrativeArchitecturesDal.DeleteNarrativeArchitectureAsync(func);

        // NarrativeDirection
        public async Task<NarrativeDirectionDbModel[]> GetNarrativeDirectionsAsync(Func<NarrativeDirectionDbModel, bool> func) => await narrativeDirectionsDal.GetNarrativeDirectionsAsync(func);
        public async Task<NarrativeDirectionDbModel> AddNarrativeDirectionAsync(NarrativeDirectionDbModel dbModel) => await narrativeDirectionsDal.AddNarrativeDirectionAsync(dbModel);
        public async Task<NarrativeDirectionDbModel> UpdateNarrativeDirectionAsync(NarrativeDirectionDbModel dbModel) => await narrativeDirectionsDal.UpdateNarrativeDirectionAsync(dbModel);
        public async Task<bool> DeleteNarrativeDirectionsAsync(Func<NarrativeDirectionDbModel, bool> func) => await narrativeDirectionsDal.DeleteNarrativeDirectionAsync(func);

        // ProseGuardian
        public async Task<ProseGuardianDbModel[]> GetProseGuardiansAsync(Func<ProseGuardianDbModel, bool> func) => await proseGuardiansDal.GetProseGuardiansAsync(func);
        public async Task<ProseGuardianDbModel> AddProseGuardianAsync(ProseGuardianDbModel dbModel) => await proseGuardiansDal.AddProseGuardianAsync(dbModel);
        public async Task<ProseGuardianDbModel> UpdateProseGuardianAsync(ProseGuardianDbModel dbModel) => await proseGuardiansDal.UpdateProseGuardianAsync(dbModel);
        public async Task<bool> DeleteProseGuardiansAsync(Func<ProseGuardianDbModel, bool> func) => await proseGuardiansDal.DeleteProseGuardianAsync(func);

        // Reflections
        public async Task<ReflectionDbModel[]> GetReflectionsAsync(Func<ReflectionDbModel, bool> func) => await reflectionsDal.GetReflectionsAsync(func);
        public async Task<ReflectionDbModel> AddReflectionAsync(ReflectionDbModel dbModel) => await reflectionsDal.AddReflectionAsync(dbModel);
        public async Task<ReflectionDbModel> UpdateReflectionAsync(ReflectionDbModel dbModel) => await reflectionsDal.UpdateReflectionAsync(dbModel);
        public async Task<bool> DeleteReflectionsAsync(Func<ReflectionDbModel, bool> func) => await reflectionsDal.DeleteReflectionAsync(func);

        // ProseCohesion
        public async Task<ProseCohesionDbModel[]> GetProseCohesionsAsync(Func<ProseCohesionDbModel, bool> func) => await proseCohesionsDal.GetProseCohesionsAsync(func);
        public async Task<ProseCohesionDbModel> AddProseCohesionAsync(ProseCohesionDbModel dbModel) => await proseCohesionsDal.AddProseCohesionAsync(dbModel);
        public async Task<ProseCohesionDbModel> UpdateProseCohesionAsync(ProseCohesionDbModel dbModel) => await proseCohesionsDal.UpdateProseCohesionAsync(dbModel);
        public async Task<bool> DeleteProseCohesionsAsync(Func<ProseCohesionDbModel, bool> func) => await proseCohesionsDal.DeleteProseCohesionAsync(func);

        // StyleCohesion
        public async Task<StyleCohesionDbModel[]> GetStyleCohesionsAsync(Func<StyleCohesionDbModel, bool> func) => await styleCohesionsDal.GetStyleCohesionsAsync(func);
        public async Task<StyleCohesionDbModel> AddStyleCohesionAsync(StyleCohesionDbModel dbModel) => await styleCohesionsDal.AddStyleCohesionAsync(dbModel);
        public async Task<StyleCohesionDbModel> UpdateStyleCohesionAsync(StyleCohesionDbModel dbModel) => await styleCohesionsDal.UpdateStyleCohesionAsync(dbModel);
        public async Task<bool> DeleteStyleCohesionsAsync(Func<StyleCohesionDbModel, bool> func) => await styleCohesionsDal.DeleteStyleCohesionAsync(func);
    }
}
