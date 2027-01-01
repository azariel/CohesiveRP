using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CohesiveRP.Common.Configuration;
using CohesiveRP.Core.BackgroundServices.BackgroundQueries;
using CohesiveRP.Core.ComfyUI.Client;
using CohesiveRP.Core.DtoConverters;
using CohesiveRP.Core.DtoConverters.Abstractions;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.Queue;
using CohesiveRP.Core.LLMProviderProcessors.SceneTracker;
using CohesiveRP.Core.PromptContext;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.LLMApiProvider;
using CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp;
using CohesiveRP.Core.Services.Progress;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement;
using CohesiveRP.Core.WebApi.BackgroundServices.Characters;
using CohesiveRP.Core.WebApi.BackgroundServices.Characters.DynamicCharactersCreator;
using CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements;
using CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Characters;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets;
using CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Chat;
using CohesiveRP.Core.WebApi.Workflows.Chat.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.ChatCharacterRolls;
using CohesiveRP.Core.WebApi.Workflows.ChatCharacterRolls.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.ChatCompletionPresets.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Chats;
using CohesiveRP.Core.WebApi.Workflows.Chats.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.IllustrationQueries;
using CohesiveRP.Core.WebApi.Workflows.IllustrationQueries.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.InteractiveUserInputQueries;
using CohesiveRP.Core.WebApi.Workflows.InteractiveUserInputQueries.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Lorebooks.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Messages;
using CohesiveRP.Core.WebApi.Workflows.Messages.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Personas.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.SceneTrackers.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Settings;
using CohesiveRP.Core.WebApi.Workflows.Settings.Abstractions;
using CohesiveRP.Storage.Common;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeArchitecture;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.NarrativeDirection;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.ProseGuardian;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.Reflection;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.CharactersCohesionEnforcement;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.ProseCohesion;
using CohesiveRP.Storage.DataAccessLayer.Cohesion.StyleCohesion;
using CohesiveRP.Storage.DataAccessLayer.IllustrationQueries;
using CohesiveRP.Storage.DataAccessLayer.InteractiveUserInputQueries;
using CohesiveRP.Storage.DataAccessLayer.LorebookInstances;
using CohesiveRP.Storage.DataAccessLayer.Messages;
using CohesiveRP.Storage.DataAccessLayer.SceneAnalyzer;
using CohesiveRP.Storage.DataAccessLayer.SceneTracker;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.DataAccessLayer.Summary.Short;
using CohesiveRP.Storage.DataAccessLayer.Users;
using CohesiveRP.Core.ComfyUI.LoadBalancers;

namespace CohesiveRP.Core.WebApi
{
    internal static class CustomServices
    {
        internal static void AddCustomServices(this IServiceCollection services)
        {
            // Workflows.Chats
            services.AddSingleton<IGetAllSelectableChatsWorkflow, GetAllSelectableChatsWorkflow>();
            services.AddSingleton<IGetSpecificChatWorkflow, GetSpecificChatWorkflow>();
            services.AddSingleton<IDeleteSpecificChatWorkflow, DeleteSpecificChatWorkflow>();
            services.AddSingleton<IUpdateChatWorkflow, UpdateChatWorkflow>();

            // Workflows.Chat
            services.AddSingleton<IChatAddNewMessageWorkflow, AddNewMessageWorkflow>();
            services.AddSingleton<ICreateNewChatWorkflow, CreateNewChatWorkflow>();
            services.AddSingleton<IGetAllHotMessagesWorkflow, GetAllHotMessagesWorkflow>();
            services.AddSingleton<IGetSpecificMessageByIdWorkflow, GetSpecificMessageByIdWorkflow>();
            services.AddSingleton<IPatchSpecificMessageByIdWorkflow, PatchSpecificMessageByIdWorkflow>();
            services.AddSingleton<IDeleteSpecificMessageByIdWorkflow, DeleteSpecificMessageByIdWorkflow>();
            services.AddSingleton<ISwipeMessageWorkflow, SwipeMessageWorkflow>();
            services.AddSingleton<IGetPromptByChatIdWorkflow, GetPromptByChatIdWorkflow>();
            services.AddSingleton<IGetCharactersByChatIdWorkflow, GetCharactersByChatIdWorkflow>();

            // Workflows.ChatCharacterRolls
            services.AddSingleton<IChatCharacterRollsWorkflow, GetChatCharacterRollsWorkflow>();

            // Workflows.CharacterCardRefinements
            services.AddSingleton<IGetCharacterCardRefinementsWorkflow, GetCharacterCardRefinementsWorkflow>();

            // Workflows.Characters
            services.AddSingleton<IGetAllCharactersWorkflow, GetAllCharactersWorkflow>();
            services.AddSingleton<IImportNewCharacterWorkflow, ImportNewCharacterWorkflow>();
            services.AddSingleton<IGetCharacterByIdWorkflow, GetCharacterByIdWorkflow>();
            services.AddSingleton<IUpdateCharacterWorkflow, UpdateCharacterWorkflow>();
            services.AddSingleton<IGetCharacterLinksWorkflow, GetCharacterLinksWorkflow>();
            services.AddSingleton<IUpdateCharacterLinksWorkflow, UpdateCharacterLinksWorkflow>();
            services.AddSingleton<IDeleteCharacterWorkflow, DeleteCharacterWorkflow>();
            services.AddSingleton<IGetCharacterSheetWorkflow, GetCharacterSheetWorkflow>();
            services.AddSingleton<IUpdateCharacterSheetWorkflow, UpdateCharacterSheetWorkflow>();
            services.AddSingleton<IAddCharacterSheetWorkflow, AddCharacterSheetWorkflow>();
            services.AddSingleton<IRegenerateCharacterSheetWorkflow, RegenerateCharacterSheetWorkflow>();
            services.AddSingleton<IExportCharacterCardWorkflow, ExportCharacterCardWorkflow>();
            services.AddSingleton<IDeleteCharacterAvatarWorkflow, DeleteCharacterAvatarWorkflow>();
            services.AddSingleton<IGetCharacterSheetInstanceWorkflow, GetCharacterSheetInstanceWorkflow>();
            services.AddSingleton<IGetCharacterRelationshipsWorkflow, GetCharacterRelationshipsWorkflow>();
            services.AddSingleton<IUpdateCharacterRelationshipWorkflow, UpdateCharacterRelationshipWorkflow>();
            services.AddSingleton<IDeleteCharacterRelationshipWorkflow, DeleteCharacterRelationshipWorkflow>();
            services.AddSingleton<IUpdateCharacterSheetInstanceWorkflow, UpdateCharacterSheetInstanceWorkflow>();

            // Workflows.Personas
            services.AddSingleton<IGetAllPersonasWorkflow, GetAllPersonasWorkflow>();
            services.AddSingleton<IGetPersonaByIdWorkflow, GetPersonaByIdWorkflow>();
            services.AddSingleton<IAddPersonaWorkflow, AddPersonaWorkflow>();
            services.AddSingleton<IUpdatePersonaWorkflow, UpdatePersonaWorkflow>();
            services.AddSingleton<IDeletePersonaWorkflow, DeletePersonaWorkflow>();
            services.AddSingleton<IImportAndReplacePersonaAvatarWorkflow, ImportAndReplacePersonaAvatarWorkflow>();

            // Workflows.Lorebooks
            services.AddSingleton<IGetAllLorebooksWorkflow, GetAllLorebooksWorkflow>();
            services.AddSingleton<IGetLorebookByIdWorkflow, GetLorebookByIdWorkflow>();
            services.AddSingleton<IAddLorebookWorkflow, AddLorebookWorkflow>();
            services.AddSingleton<IUpdateLorebookWorkflow, UpdateLorebookWorkflow>();
            services.AddSingleton<IDeleteLorebookWorkflow, DeleteLorebookWorkflow>();
            services.AddSingleton<IImportAndReplaceLorebookAvatarWorkflow, ImportAndReplaceLorebookAvatarWorkflow>();
            services.AddSingleton<IImportLorebookWorkflow, ImportLorebookWorkflow>();

            // Workflows.SceneTrackers
            services.AddSingleton<IGetSceneTrackerByIdWorkflow, GetSceneTrackerByIdWorkflow>();
            services.AddSingleton<IUpdateSceneTrackerWorkflow, UpdateSceneTrackerWorkflow>();
            services.AddSingleton<IForceRefreshSceneTrackerWorkflow, ForceRefreshSceneTrackerWorkflow>();

            // Workflows.Settings
            services.AddSingleton<IGetGlobalSettingsWorkflow, GetGlobalSettingsWorkflow>();
            services.AddSingleton<IUpdateGlobalSettingsWorkflow, UpdateGlobalSettingsWorkflow>();

            // Workflows.BackgroundQueries
            services.AddSingleton<IGetBackgroundQueryWorkflow, GetBackgroundQueryWorkflow>();
            services.AddSingleton<IGetBackgroundQueriesByChatIdWorkflow, GetBackgroundQueriesByChatIdWorkflow>();

            // Workflows.ChatCompletionPresets
            services.AddSingleton<IChatCompletionPresetsWorkflow, ChatCompletionPresetsWorkflow>();
            services.AddSingleton<IGetBackgroundQueriesByChatIdWorkflow, GetBackgroundQueriesByChatIdWorkflow>();
            services.AddSingleton<IGetChatCompletionPresetByIdWorkflow, GetChatCompletionPresetByIdWorkflow>();
            services.AddSingleton<IAddChatCompletionPresetWorkflow, AddChatCompletionPresetWorkflow>();
            services.AddSingleton<IUpdateChatCompletionPresetWorkflow, UpdateChatCompletionPresetWorkflow>();
            services.AddSingleton<IDeleteChatCompletionPresetWorkflow, DeleteChatCompletionPresetWorkflow>();

            // Workflows.InteractiveUserInputQueries
            services.AddSingleton<IGetInteractiveUserInputQueriesFromChatIdWorkflow, GetInteractiveUserInputQueriesFromChatIdWorkflow>();
            services.AddSingleton<IPutInteractiveUserInputQueryWorkflow, PutInteractiveUserInputQueryWorkflow>();

            // Workflows.IllustrationQueries
            services.AddSingleton<IGetIllustrationQueriesWorkflow, GetIllustrationQueriesWorkflow>();
            services.AddSingleton<IAddIllustrationQueryWorkflow, AddIllustrationQueryWorkflow>();
            services.AddSingleton<IGeneratePromptInjectionForMainCharacterAvatarWorkflow, GeneratePromptInjectionForMainCharacterAvatarWorkflow>();

            // DtoConverters
            services.AddSingleton<ILorebookDtoConverter, LorebookDtoConverter>();

            // Services
            services.AddSingleton<IStorageService, StorageService>();
            services.AddSingleton<IHttpLLMApiProviderService, HttpLLMApiProviderService>();
            services.AddSingleton<ISummaryService, SummaryService>();
            services.AddSingleton<ILLMQueryProgressTracker, LLMQueryProgressTracker>();

            // Factories
            services.AddSingleton<ILLMProviderQueryerFactory, LLMProviderQueryerFactory>();
            services.AddSingleton<IPromptContextBuilderFactory, PromptContextBuilderFactory>();
            services.AddSingleton<IPromptContextElementBuilderFactory, PromptContextElementBuilderFactory>();
            services.AddSingleton<IBannedStringsProvider, FileBannedStringsProvider>();
            services.AddSingleton<ILLMApiQueryPayloadBuilderFactory, LLMApiQueryPayloadBuilderFactory>();

            // Processors
            services.AddSingleton<ILLMProviderProcessorQueuer, LLMProviderProcessorQueuer>();
            services.AddSingleton<ISceneTrackerPostProcess, SceneTrackerPostProcess>();

            // DataAccessLayers
            services.AddDbContextFactory<StorageDbContext>();
            // Those must be injected into StorageService ctor to make sure their CTOR is called upon service startup and thus default values are injected into storage at startup
            //services.AddSingleton<IUsersDal, UsersDal>();
            services.AddSingleton<IChatsDal, ChatsDal>();
            services.AddSingleton<ICharactersDal, CharactersDal>();
            services.AddSingleton<IPersonasDal, PersonasDal>();
            services.AddSingleton<ILorebooksDal, LorebooksDal>();
            services.AddSingleton<ILorebookInstanceDal, LorebookInstancesDal>();
            services.AddSingleton<IMessagesDal, MessagesDal>();
            services.AddSingleton<IGlobalSettingsDal, GlobalSettingsDal>();
            services.AddSingleton<IChatCompletionPresetsDal, ChatCompletionPresetsDal>();
            services.AddSingleton<IBackgroundQueriesDal, BackgroundQueriesDal>();
            services.AddSingleton<ILLMApiQueriesDal, LLMApiQueriesDal>();
            services.AddSingleton<ISummaryDal, SummaryDal>();
            services.AddSingleton<ISceneTrackerDal, SceneTrackerDal>();
            services.AddSingleton<ISceneAnalyzerDal, SceneAnalyzerDal>();
            services.AddSingleton<ICharacterSheetsDal, CharacterSheetsDal>();
            services.AddSingleton<ICharacterSheetInstancesDal, CharacterSheetInstancesDal>();
            services.AddSingleton<IChatCharactersRollsDal, ChatCharactersRollsDal>();
            services.AddSingleton<IInteractiveUserInputDal, InteractiveUserInputDal>();
            services.AddSingleton<IIllustrationQueryDal, IllustrationQueryDal>();
            services.AddSingleton<INarrativeArchitecturesDal, NarrativeArchitectureDal>();
            services.AddSingleton<INarrativeDirectionsDal, NarrativeDirectionDal>();
            services.AddSingleton<IProseGuardiansDal, ProseGuardianDal>();
            services.AddSingleton<IReflectionDal, ReflectionDal>();
            services.AddSingleton<ICharactersCohesionEnforcementsDal, CharactersCohesionEnforcementDal>();
            services.AddSingleton<IProseCohesionDal, ProseCohesionDal>();
            services.AddSingleton<IStyleCohesionsDal, StyleCohesionDal>();
            services.AddSingleton<ICharacterCardRefinementDal, CharacterCardRefinementDal>();
            services.AddSingleton<ICharacterCardRefinementLLMQueryProcessor, CharacterCardRefinementLLMQueryProcessor>();

            //// Load the API-format workflow from embedded resources or disk
            //string templateJson = File.ReadAllText("Workflows/CohesiveRP-MainAvatarGenerator-v1.0.api.json");

            //services.AddSingleton<ComfyUiEndpointConfig>(/* from appsettings */);
            //services.AddSingleton<IWorkflowInjector>(_ => new MainAvatarWorkflowInjector(templateJson));
            services.AddSingleton<ComfyUiEndpointConfig>(new ComfyUiEndpointConfig());
            //services.AddSingleton<IComfyUiClient, ComfyUiClient>();
            services.AddSingleton<IComfyUiLoadBalancer, ComfyUiLoadBalancer>();
            //services.AddSingleton<IComfyUiAvatarService, ComfyUiAvatarService>();

            // Default Json options
            services.AddSingleton(new JsonSerializerOptions()
            {
                AllowTrailingCommas = true,
                PropertyNameCaseInsensitive = true,
            });

            // Add background services
            services.AddHostedService<BackgroundQueriesWorker>();// run background queries, usually against an LLM Api
            services.AddHostedService<DynamicCharactersCreatorWorker>();// When an interactive query is completed and is of type DynamicCharacterCreation, queue a backgroundQuery to generate that character using an LLM Api
            services.AddHostedService<IllustratorMainAvatarsQueriesWorker>();// Parse the queued illustration images requests one by one and run them against an image provider such as ComfyUI to generate the image and move it to the right location for fluid usage by CohesiveRp backend and frontend.
            services.AddHostedService<CharacterCardsQueriesWorker>();// run background tasks on operations specific on characters, such as generating a characterSheet, refining a character description, greetings, etc.

            services.AddControllers().AddJsonOptions(option =>
            {
                option.JsonSerializerOptions.AllowTrailingCommas = true;
                option.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()); // Convert enum value to string instead of integer
            });
        }
    }
}
