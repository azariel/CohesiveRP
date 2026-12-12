using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeArchitecture;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeDirection;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.ProseGuardian;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.Reflection;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.CharactersCohesionEnforcement;
using CohesiveRP.Storage.DataAccessLayer.InteractiveUserInputQueries;
using CohesiveRP.Storage.DataAccessLayer.Messages;
using CohesiveRP.Storage.DataAccessLayer.Messages.Hot;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.QueryModels.BackgroundQuery;
using CohesiveRP.Storage.QueryModels.Chat;
using CohesiveRP.Storage.QueryModels.Message;
using CohesiveRP.Storage.QueryModels.Personas;

namespace CohesiveRP.Core.Services
{
    public interface IStorageService
    {
        // Chats
        Task<ChatDbModel> AddChatAsync(CreateChatQueryModel queryModel);
        Task<ChatDbModel[]> GetAllChatsAsync();
        Task<ChatDbModel> GetChatAsync(string chatId);
        Task<bool> UpdateChatAsync(ChatDbModel chat);
        Task<bool> DeleteChatAsync(string chatId);

        // Messages
        Task<HotMessagesDbModel> GetAllHotMessagesAsync(string chatId);
        Task<IMessageDbModel> GetSpecificMessageAsync(string chatId, string messageId);
        Task<bool> DeleteSpecificMessageAsync(string chatId, string messageId);
        Task<IMessageDbModel> AddMessageAsync(CreateMessageQueryModel message);
        Task<bool> UpdateHotMessagesAsync(HotMessagesDbModel messages);
        Task<bool> UpdateHotMessageAsync(string chatId, MessageDbModel message);
        Task<bool> DeleteColdMessagesAsync(string chatId);
        Task<bool> DeleteHotMessagesAsync(string chatId);

        // GlobalSettings
        Task<GlobalSettingsDbModel> GetGlobalSettingsAsync();
        Task<bool> UpdateGlobalSettingsAsync(GlobalSettingsDbModel dbModel);

        // CompletionPresets
        Task<ChatCompletionPresetsDbModel> GetChatCompletionPresetAsync(string chatCompletionPresetId);
        Task<ChatCompletionPresetsDbModel[]> GetChatCompletionPresetsAsync();
        Task<ChatCompletionPresetsDbModel> AddChatCompletionPresetAsync(ChatCompletionPresetsDbModel dbModel);
        Task<bool> UpdateChatCompletionPresetAsync(ChatCompletionPresetsDbModel currentChatCompletionPreset);
        Task<bool> DeleteChatCompletionPresetAsync(string chatCompletionPresetId);

        // BackgroundQueries (background tasks)
        Task<BackgroundQueryDbModel> AddBackgroundQueryAsync(CreateBackgroundQueryQueryModel queryModel);
        Task<BackgroundQueryDbModel> GetBackgroundQueryAsync(string queryId);
        Task<BackgroundQueryDbModel[]> GetBackgroundQueriesByChatIdAsync(string chatId);
        Task<BackgroundQueryDbModel[]> GetPendingOrProcessingBackgroundQueryAsync();
        Task<LLMApiQueryDbModel[]> GetQueriesOnLLMApisAsync(string tag);
        Task<bool> UpdateBackgroundQueryAsync(BackgroundQueryDbModel backgroundQueryDbModel);
        Task<bool> DeleteQueryByIdAsync(string lLMApiQueryId);
        Task<bool> DeleteBackgroundQueriesByChatIdAsync(string chatId);

        // InteractiveUserInputQuery (background tasks)
        Task<InteractiveUserInputDbModel[]> GetInteractiveUserInputQueriesAsync(Func<InteractiveUserInputDbModel, bool> func);
        Task<InteractiveUserInputDbModel[]> GetInteractiveUserInputQueriesAsync();
        Task<InteractiveUserInputDbModel> AddInteractiveUserInputQueryAsync(InteractiveUserInputDbModel interactiveUserInputDbModel);
        Task<bool> UpdateInteractiveUserInputQueryAsync(InteractiveUserInputDbModel interactiveUserInputDbModel);
        Task<bool> DeleteInteractiveUserInputQueryAsync(string interactiveUserInputDbModel);
        Task<bool> DeleteInteractiveUserInputQueryAsync(Func<InteractiveUserInputDbModel, bool> func);

        // IllustrationQueries (background tasks)
        Task<IllustrationQueryDbModel[]> GetIllustrationQueriesAsync(Func<IllustrationQueryDbModel, bool> func);
        Task<IllustrationQueryDbModel> AddIllustrationQueryAsync(IllustrationQueryDbModel illustrationQueryDbModel);
        Task<bool> UpdateIllustrationQueryAsync(IllustrationQueryDbModel illustrationQueryDbModel);
        Task<bool> DeleteIllustrationQueryAsync(string illustrationQueryId);
        Task<bool> DeleteIllustrationQueryAsync(Func<IllustrationQueryDbModel, bool> func);

        // CharacterCardsQueries (background tasks)
        Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync(Func<CharacterCardRefinementDbModel, bool> func);
        Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync();
        Task<CharacterCardRefinementDbModel> AddCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel);
        Task<bool> UpdateCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel);
        Task<bool> DeleteCharacterCardRefinementQueryAsync(string characterCardRefinementQueryId);
        Task<bool> DeleteCharacterCardRefinementQueryAsync(Func<CharacterCardRefinementDbModel, bool> func);

        // Summary
        Task<ISummaryEntryDbModel> AddShortTermSummaryAsync(CreateSummaryQueryModel queryModel);
        Task<ISummaryEntryDbModel> AddMediumTermSummaryAsync(CreateSummaryQueryModel queryModel);
        Task<ISummaryEntryDbModel> AddLongTermSummaryAsync(CreateSummaryQueryModel queryModel);
        Task<ISummaryEntryDbModel> AddExtraTermSummaryAsync(CreateSummaryQueryModel queryModel);
        Task<ISummaryEntryDbModel> AddOverflowTermSummaryAsync(CreateSummaryQueryModel queryModel);
        Task<SummaryDbModel> GetSummaryAsync(string chatId);
        Task<bool> DeleteShortTermSummariesEntriesAsync(string chatId, string[] summariesIds);
        Task<bool> DeleteMediumTermSummariesEntriesAsync(string chatId, string[] summariesIds);
        Task<bool> DeleteLongTermSummariesEntriesAsync(string chatId, string[] summariesIds);
        Task<bool> DeleteExtraTermSummariesEntriesAsync(string chatId, string[] summariesIds);
        Task<bool> DeleteOverflowTermSummariesEntriesAsync(string chatId, string[] summariesId);
        Task<bool> DeleteSummaryFromChatIdAsync(string chatId);
        Task<bool> UpdateSummaryAsync(SummaryDbModel dbModel);

        // SceneTracker
        Task<SceneTrackerDbModel> GetSceneTrackerAsync(string chatId);
        Task<SceneTrackerDbModel> AddSceneTrackerAsync(SceneTrackerDbModel queryModel);
        Task<SceneTrackerDbModel> CreateOrUpdateSceneTrackerAsync(SceneTrackerDbModel queryModel, bool autoUpdatePreviousContent = true);
        Task<bool> DeleteSceneTrackerAsync(string chatId);

        // SceneAnalyzer
        Task<SceneAnalyzerDbModel> GetSceneAnalyzerAsync(string chatId);
        Task<SceneAnalyzerDbModel> AddSceneAnalyzerAsync(SceneAnalyzerDbModel dbModel);
        Task<SceneAnalyzerDbModel> CreateOrUpdateSceneAnalyzerAsync(SceneAnalyzerDbModel dbModel);
        Task<bool> DeleteSceneAnalyzerAsync(string chatId);

        // Characters
        Task<CharacterDbModel[]> GetCharactersAsync();
        Task<CharacterDbModel> GetCharacterByIdAsync(string characterId);
        Task<CharacterDbModel> AddCharacterAsync(AddCharacterQueryModel queryModel);
        Task<bool> UpdateCharacterAsync(CharacterDbModel characterDbModel);
        Task<bool> SetLinkedCharacterIdsAsync(string characterId, List<string> linkedCharacterIds);
        Task<bool> DeleteCharacterAsync(CharacterDbModel characterDbModel);

        // Pathfinder.CharacterSheets
        Task<CharacterSheetDbModel[]> GetCharacterSheetsAsync();
        Task<CharacterSheetDbModel[]> GetCharacterSheetsByFuncAsync(Func<CharacterSheetDbModel, bool> func);
        Task<CharacterSheetDbModel> GetCharacterSheetByCharacterIdAsync(string characterId);
        Task<CharacterSheetDbModel> AddCharacterSheetAsync(CharacterSheetDbModel dbModel);
        Task<bool> UpdateCharacterSheetAsync(CharacterSheetDbModel dbModel);
        Task<bool> DeleteCharacterSheetAsync(CharacterSheetDbModel dbModel);

        // Pathfinder.CharacterSheetInstances
        Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesAsync();
        Task<CharacterSheetInstancesDbModel> GetCharacterSheetsInstanceByChatIdAsync(string chatId);
        Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesByFuncAsync(Func<CharacterSheetInstancesDbModel, bool> func);
        Task<CharacterSheetInstancesDbModel> AddCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> UpdateCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> MutateCharacterSheetInstancesAsync(string chatId, Func<CharacterSheetInstancesDbModel, Task<bool>> mutator);
        Task<bool> DeleteCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> DeleteCharacterSheetsInstanceAsync(Func<CharacterSheetInstancesDbModel, bool> func);

        // Pathfinder.ChatCharactersRolls
        Task<ChatCharactersRollsDbModel[]> GetChatCharactersRollsAsync();
        Task<ChatCharactersRollsDbModel> GetChatCharactersRollsByChatIdAsync(string chatId);
        Task<ChatCharactersRollsDbModel> AddChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel);
        Task<bool> UpdateChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel);
        Task<bool> DeleteChatCharactersRollsAsync(ChatCharactersRollsDbModel dbModel);

        // Personas
        Task<PersonaDbModel[]> GetPersonasAsync();
        Task<PersonaDbModel> GetPersonaByIdAsync(string personaId);
        Task<bool> UpdatePersonaAsync(PersonaDbModel personaDbModel);
        Task<bool> DeletePersonaAsync(PersonaDbModel personaDbModel);
        Task<PersonaDbModel> AddPersonaAsync(AddPersonaQueryModel queryModel);

        // Lorebooks
        Task<LorebookDbModel[]> GetLorebooksAsync();
        Task<LorebookDbModel[]> GetLorebooksAsync(Func<LorebookDbModel, bool> func);
        Task<LorebookDbModel> GetLorebookByIdAsync(string lorebookId);
        Task<bool> UpdateLorebookAsync(LorebookDbModel lorebookDbModel);
        Task<bool> DeleteLorebookAsync(LorebookDbModel lorebookDbModel);
        Task<LorebookDbModel> AddEmptyLorebookAsync();
        Task<LorebookDbModel> AddLorebookAsync(LorebookDbModel dbModel);

        // Lorebook Instances
        Task<LorebookInstanceDbModel[]> GetLorebookInstancesAsync();
        Task<LorebookInstanceDbModel[]> GetLorebookInstancesAsync(Func<LorebookInstanceDbModel, bool> func);
        Task<LorebookInstanceDbModel> AddLorebookInstanceAsync(LorebookInstanceDbModel dbModel);
        Task<bool> UpdateLorebookInstanceAsync(LorebookInstanceDbModel lorebookDbModel);
        Task<bool> DeleteLorebookInstanceAsync(string chatId);

        // LLMQueries
        Task<LLMApiQueryDbModel> AddNewQueryAsync(LLMApiQueryDbModel newQuery);

        // CharactersCohesionEnforcement
        Task<CharactersCohesionEnforcementDbModel[]> GetCharactersCohesionEnforcementsAsync(Func<CharactersCohesionEnforcementDbModel, bool> func);
        Task<CharactersCohesionEnforcementDbModel> AddCharactersCohesionEnforcementAsync(CharactersCohesionEnforcementDbModel dbModel);
        Task<CharactersCohesionEnforcementDbModel> UpdateCharactersCohesionEnforcementAsync(CharactersCohesionEnforcementDbModel dbModel);
        Task<bool> DeleteCharactersCohesionEnforcementsAsync(Func<CharactersCohesionEnforcementDbModel, bool> func);

        // NarrativeArchitecture
        Task<NarrativeArchitectureDbModel[]> GetNarrativeArchitecturesAsync(Func<NarrativeArchitectureDbModel, bool> func);
        Task<NarrativeArchitectureDbModel> AddNarrativeArchitectureAsync(NarrativeArchitectureDbModel dbModel);
        Task<NarrativeArchitectureDbModel> UpdateNarrativeArchitectureAsync(NarrativeArchitectureDbModel dbModel);
        Task<bool> DeleteNarrativeArchitecturesAsync(Func<NarrativeArchitectureDbModel, bool> func);

        // NarrativeDirection
        Task<NarrativeDirectionDbModel[]> GetNarrativeDirectionsAsync(Func<NarrativeDirectionDbModel, bool> func);
        Task<NarrativeDirectionDbModel> AddNarrativeDirectionAsync(NarrativeDirectionDbModel dbModel);
        Task<NarrativeDirectionDbModel> UpdateNarrativeDirectionAsync(NarrativeDirectionDbModel dbModel);
        Task<bool> DeleteNarrativeDirectionsAsync(Func<NarrativeDirectionDbModel, bool> func);

        // ProseGuardian
        Task<ProseGuardianDbModel[]> GetProseGuardiansAsync(Func<ProseGuardianDbModel, bool> func);
        Task<ProseGuardianDbModel> AddProseGuardianAsync(ProseGuardianDbModel dbModel);
        Task<ProseGuardianDbModel> UpdateProseGuardianAsync(ProseGuardianDbModel dbModel);
        Task<bool> DeleteProseGuardiansAsync(Func<ProseGuardianDbModel, bool> func);

        // Reflections
        Task<ReflectionDbModel[]> GetReflectionsAsync(Func<ReflectionDbModel, bool> func);
        Task<ReflectionDbModel> AddReflectionAsync(ReflectionDbModel dbModel);
        Task<ReflectionDbModel> UpdateReflectionAsync(ReflectionDbModel dbModel);
        Task<bool> DeleteReflectionsAsync(Func<ReflectionDbModel, bool> func);

        // ProseCohesion
        Task<ProseCohesionDbModel[]> GetProseCohesionsAsync(Func<ProseCohesionDbModel, bool> func);
        Task<ProseCohesionDbModel> AddProseCohesionAsync(ProseCohesionDbModel dbModel);
        Task<ProseCohesionDbModel> UpdateProseCohesionAsync(ProseCohesionDbModel dbModel);
        Task<bool> DeleteProseCohesionsAsync(Func<ProseCohesionDbModel, bool> func);

        // StyleCohesion
        Task<StyleCohesionDbModel[]> GetStyleCohesionsAsync(Func<StyleCohesionDbModel, bool> func);
        Task<StyleCohesionDbModel> AddStyleCohesionAsync(StyleCohesionDbModel dbModel);
        Task<StyleCohesionDbModel> UpdateStyleCohesionAsync(StyleCohesionDbModel dbModel);
        Task<bool> DeleteStyleCohesionsAsync(Func<StyleCohesionDbModel, bool> func);
    }
}
