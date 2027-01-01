using System.Text.Json;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Storage.Common;
using CohesiveRP.Storage.DataAccessLayer.LLMApiQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.DataAccessLayer.Settings.ChatCompletionPresets;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders.FallbackStrategies;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders.SamplingSettings.ChatTemplateKw;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders.TimeoutStrategies;
using CohesiveRP.Storage.DataAccessLayer.Settings.Summary;
using CohesiveRP.Storage.QueryModels.Chat;
using Microsoft.EntityFrameworkCore;

namespace CohesiveRP.Storage.DataAccessLayer.Users
{
    /// <summary>
    /// DataAccessLayer around Global Settings.
    /// </summary>
    public class GlobalSettingsDal : StorageDal, IGlobalSettingsDal
    {
        private const EnvironmentSelection ENVIRONMENT_SELECTION = EnvironmentSelection.HomeWith2ServersSingleTextInference;

        private enum EnvironmentSelection
        {
            HomeWith2ServersSingleTextInference = 0,
            HomeWith2ServersDoubleTextInference = 1,
            HomeWith1ServerMainPC = 2,
            HomeWith1ServerSecondaryPC = 3,
            WorkWith1Server = 4,
        }

        private readonly IDbContextFactory<StorageDbContext> contextFactory;
        private string LOCAL_MAIN_INFERENCE_SERVER_URL = null;
        private string LOCAL_SECONDARY_INFERENCE_SERVER_URL = null;

        // High TEMP
        private readonly List<ChatCompletionPresetType> localInferenceServerHighTempCompletionPresets =
        [
            // Main Roleplay
            ChatCompletionPresetType.Main,

            
        ];

        // Low TEMP
        private readonly List<ChatCompletionPresetType> localInferenceServerFastLowTempCompletionPresets =
        [
            ChatCompletionPresetType.RelevantSummaries,// PRE+
            ChatCompletionPresetType.SkillChecksInitiator,// PRE
            ChatCompletionPresetType.SceneTracker,// PRE
            ChatCompletionPresetType.SceneTrackerRefiner,// PRE
            ChatCompletionPresetType.Reflection,// PRE+
            ChatCompletionPresetType.CharactersCohesionEnforcement,// PRE
            ChatCompletionPresetType.SkillChecksDescriptor,// During Main
            ChatCompletionPresetType.CharactersAdherenceEnforcement,// POST
            ChatCompletionPresetType.ProseValidator,// POST
            ChatCompletionPresetType.ProseEdition,// POST
            ChatCompletionPresetType.StyleValidator,// POST
            ChatCompletionPresetType.StyleEdition,// POST
            ChatCompletionPresetType.ProseGuardian,// POST++
            ChatCompletionPresetType.CharacterStatusUpdate,// POST++
            ChatCompletionPresetType.Summarize,// POST++
            ChatCompletionPresetType.SummariesMerge,// POST++

            // Could use more brain power
            ChatCompletionPresetType.NarrativeDirection,// PRE
            ChatCompletionPresetType.SceneTrackerValidator,// PRE
            ChatCompletionPresetType.CharacterRelationshipUpdate,// POST++
            ChatCompletionPresetType.NarrativeArchitecture,// POST (secretPlot)
            // --------------------------
            
            ChatCompletionPresetType.IllustrationPromptInjectionForCharacterAvatar,

            ChatCompletionPresetType.CharacterCardScenarioRefinement,
            ChatCompletionPresetType.CharacterCardDescriptionRefinement,
            ChatCompletionPresetType.CharacterCardPersonalityRefinement,
            ChatCompletionPresetType.CharacterCardConciseDescriptionRefinement,
            ChatCompletionPresetType.CharacterCardGreetingRefinement,

            // -- Toolings --
            // Dynamic Character Creation
            ChatCompletionPresetType.DynamicCharacterCreation,
            ChatCompletionPresetType.DynamicCharacterSheetCreation,

            // Manual Character Sheet Creation
            ChatCompletionPresetType.SPECIAL_CharacterSheetGeneration,
        ];

        private readonly List<ChatCompletionPresetType> GLMthinkCompletionPresets = [];
        private readonly List<ChatCompletionPresetType> DSthinkCompletionPresets = [];
        private readonly List<ChatCompletionPresetType> KimithinkCompletionPresets = [];
        private readonly List<ChatCompletionPresetType> GLMchatCompletionPresets = [];
        private readonly List<ChatCompletionPresetType> DSchatCompletionPresets = [];
        private readonly List<ChatCompletionPresetType> KimichatCompletionPresets = [];
        // -----------

        public GlobalSettingsDal(JsonSerializerOptions jsonSerializerOptions, IDbContextFactory<StorageDbContext> contextFactory) : base(jsonSerializerOptions)
        {
            this.contextFactory = contextFactory;

            SetupRuntimeConfigSelection();
            CleanupAndGenerateDefault();
        }

        private void SetupRuntimeConfigSelection()
        {
            switch (ENVIRONMENT_SELECTION)
            {
                case EnvironmentSelection.HomeWith2ServersSingleTextInference:
                    LOCAL_MAIN_INFERENCE_SERVER_URL = "https://192.168.0.237:5001/v1/chat/completions";
                    LOCAL_SECONDARY_INFERENCE_SERVER_URL = "https://192.168.0.237:5001/v1/chat/completions";
                    break;
                case EnvironmentSelection.HomeWith2ServersDoubleTextInference:
                    LOCAL_MAIN_INFERENCE_SERVER_URL = "https://192.168.0.237:5001/v1/chat/completions";
                    LOCAL_SECONDARY_INFERENCE_SERVER_URL = "https://127.0.0.1:5001/v1/chat/completions";
                    break;
                case EnvironmentSelection.HomeWith1ServerMainPC:
                    LOCAL_MAIN_INFERENCE_SERVER_URL = "https://127.0.0.1:5001/v1/chat/completions";
                    LOCAL_SECONDARY_INFERENCE_SERVER_URL = "https://127.0.0.1:5001/v1/chat/completions";
                    break;
                case EnvironmentSelection.HomeWith1ServerSecondaryPC:
                    LOCAL_MAIN_INFERENCE_SERVER_URL = "https://192.168.0.237:5001/v1/chat/completions";
                    LOCAL_SECONDARY_INFERENCE_SERVER_URL = "https://192.168.0.237:5001/v1/chat/completions";
                    break;
                case EnvironmentSelection.WorkWith1Server:
                    LOCAL_MAIN_INFERENCE_SERVER_URL = "https://192.168.100.1:5001/v1/chat/completions";
                    LOCAL_SECONDARY_INFERENCE_SERVER_URL = "https://192.168.100.1:5001/v1/chat/completions";
                    break;
                default:
                    throw new NotImplementedException($"Environment Selection [{ENVIRONMENT_SELECTION}] is unhandled.");
            }
        }

        private void CleanupAndGenerateDefault()
        {
            using var dbContext = contextFactory.CreateDbContext();
            dbContext.Database.EnsureCreated();

            // Handle dev-mode
            bool DevModeEnabled = dbContext.GlobalSettings?.FirstOrDefault()?.FeaturesSettings?.DevMode ?? false;
            if (DevModeEnabled)
            {
                // remove both the globalSettings and the chatCompletionPresets
                dbContext.GlobalSettings.RemoveRange(dbContext.GlobalSettings);

                if (dbContext.ChatCompletionPresets.Count() > 0)
                    dbContext.ChatCompletionPresets.RemoveRange(dbContext.ChatCompletionPresets);

                dbContext.SaveChanges();
            }
            // ---------------

            int GlobalSettings = dbContext.GlobalSettings.Count();

            if (GlobalSettings <= 0)
            {
                // Create default settings
                var dbSetToAdd = new GlobalSettingsDbModel
                {
                    GlobalSettingsId = Guid.NewGuid().ToString(),
                    CreatedAtUtc = DateTime.UtcNow,
                    ComfyUiSettings = new()
                    {
                        ExecutionTimeoutMinutes = 15,
                        ComfyUIServerUrls = [
                            "http://127.0.0.1:8188",
                            "http://192.168.0.237:8188",
                            "http://192.168.100.1:8188",
                        ],
                    },
                    FeaturesSettings = new()
                    {
                        DevMode = true,// refresh dev-variables when starting the projects
                        EnableRelevantSummariesFeature = true,
                        EnableCharacterCardRefinements = true,
                        EnableComfyUI = true,
                    },
                    // TODO: replace this dev option
                    LLMProviders = new List<LLMProviderConfig>()
                    {
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_7,
                            Name = "Local-Inference-Server-Main",
                            AuthBearerValue = "o39[1|'DJp>48ZXKb2[3fFs>!n2|{gsd/dssd",
                            Model = "Artemis-31B.kcpps",//"TheDrummer_Amuse-Glummer-30B-v1-Q4_K_M.kcpps",
                            Stream = true,
                            ApiUrl = LOCAL_MAIN_INFERENCE_SERVER_URL,
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = localInferenceServerHighTempCompletionPresets,
                            SamplingSettings = new()
                            {
                                Temperature = 0.85f,
                                MinP = 0.05f,
                                TopP = 0.95f,
                                RepetitionPenalty = 1.0f,
                                RepetitionPenaltyRange = 1024,
                                DryMultiplier = 0.6f,
                                DryBase = 1.75f,
                                DryAllowedLength = 2,
                                TopK = 64,// 64 for Gemma4/Muse, 20 for Qwen4
                                XTCTreshold = 0.1f,
                                XTCProbability = 0.3f,
                                AdaptivePTarget = 0.4f,
                                AdaptivePDecay = 0.9f,
                                ChatTemplateKwargs = new ChatTemplateKwargs {
                                    ReasoningEffort = "medium",
                                },
                            },
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              //new FallbackStrategy()
                              //{
                              //    // After 2 errors, fallback to backup provider
                              //    ErrorsTreshold = 2,
                              //    ErrorsTresholdBelowXToAllowFallback = 3,
                              //    ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_8,
                              //},
                              //new FallbackStrategy()
                              //{
                              //    // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                              //    ErrorsTreshold = 2,
                              //    ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_5,
                              //},
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_8,
                            Name = "Local-Inference-Server-Secondary",
                            AuthBearerValue = "o39[1|'DJp>48ZXKb2[3fFs>!n2|{gsd/dssd",
                            Model = "Qwen4-35B-A3B-Q8.kcpps",
                            Stream = true,
                            ApiUrl = LOCAL_SECONDARY_INFERENCE_SERVER_URL,
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = localInferenceServerFastLowTempCompletionPresets,
                            SamplingSettings = new()
                            {
                                Temperature = 0.2f,
                                MinP = 0.05f,
                                TopP = 0.95f,
                                TopK = 20,
                                XTCProbability = 0.0f,// we certainly don't want to remove the most probable tokens for the secondary inference server as we're running the cohesion tools on this server
                                DryMultiplier = 0.0f,
                                ChatTemplateKwargs = new ChatTemplateKwargs {
                                    ReasoningEffort = "off",
                                },
                            },
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              //new FallbackStrategy()
                              //{
                              //    // After 2 errors, fallback to backup provider
                              //    ErrorsTreshold = 2,
                              //    ErrorsTresholdBelowXToAllowFallback = 3,
                              //    ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_7,
                              //},
                              //new FallbackStrategy()
                              //{
                              //    // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                              //    ErrorsTreshold = 2,
                              //    ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_5,
                              //},
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_1,
                            Name = "IntenseRP-V2-GLM-Think",
                            Model = "glm-reasoner",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7777/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = GLMthinkCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 2 errors, fallback to backup provider
                                  ErrorsTreshold = 2,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_2,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_3,
                              },
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_2,
                            Name = "IntenseRP-V2-DS-Think",
                            Model = "deepseek-reasoner",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7777/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = DSthinkCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 1,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 3 errors, fallback to backup provider
                                  ErrorsTreshold = 3,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_3,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_1,
                              },
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_3,
                            Name = "IntenseRP-V2-KIMI-Think",
                            Model = "moonshot-reasoner",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7777/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = KimithinkCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 3 errors, fallback to backup provider
                                  ErrorsTreshold = 3,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_2,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_1,
                              },
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_4,
                            Name = "IntenseRP-V2-GLM-Chat",
                            Model = "glm-chat",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7778/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = GLMchatCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 2 errors, fallback to backup provider
                                  ErrorsTreshold = 2,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_5,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_6,
                              },
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_5,
                            Name = "IntenseRP-V2-DS-Chat",
                            Model = "deepseek-chat",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7778/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = DSchatCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 1,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 3 errors, fallback to backup provider
                                  ErrorsTreshold = 3,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_6,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_4,
                              },
                            ]
                        },
                        new LLMProviderConfig
                        {
                            ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_6,
                            Name = "IntenseRP-V2-KIMI-Chat",
                            Model = "moonshot-chat",
                            Stream = true,
                            ApiUrl = "http://127.0.0.1:7778/v1/chat/completions",
                            Type = LLMProviderType.KoboldCpp,
                            Priority = LLMProviderPriority.Standard,
                            ConcurrencyLimit = 1,
                            Tags = KimichatCompletionPresets,
                            TimeoutStrategy = new TimeoutStrategy
                            {
                                Type = LLMProviderTimeoutStrategyType.RetryXtimesThenGiveUp,
                                Retries = 3,
                            },
                            ErrorsBehavior =
                            {
                                NbErrorsBeforeTimeout = 3,
                                TimeoutInSeconds = 300,
                            },
                            FallbackStrategies = [
                              new FallbackStrategy()
                              {
                                  // After 3 errors, fallback to backup provider
                                  ErrorsTreshold = 3,
                                  ErrorsTresholdBelowXToAllowFallback = 3,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_5,
                              },
                              new FallbackStrategy()
                              {
                                  // After 2 errors, but after this preceding fallback (if concurrrency is too high for ex), fallback to second backup provider
                                  ErrorsTreshold = 2,
                                  ProviderConfigId = StorageConstants.DEFAULT_LLM_PROVIDER_CONFIG_ID_4,
                              },
                            ]
                        },
                    },
                    ChatCompletionPresetsMap = new ChatCompletionPresetsMap()
                    {
                        Map = new List<ChatCompletionPresetsMapElement>()
                        {
                            new ChatCompletionPresetsMapElement
                            {

                                Type = ChatCompletionPresetType.Main,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHAT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.Summarize,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_SUMMARIZE_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SummariesMerge,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_SUMMARIZES_MERGER_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SceneTracker,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_SCENE_TRACKER_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SkillChecksInitiator,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_PATHFINDER_SKILLS_CHECKS_INITIATOR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            //new ChatCompletionPresetsMapElement
                            //{
                            //    Type = ChatCompletionPresetType.SceneAnalyze,
                            //    ChatCompletionPresetId = StorageConstants.DEFAULT_SCENE_ANALYZE_COMPLETION_PRESET,
                            //    IsDefault = true,
                            //},
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.DynamicCharacterCreation,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_DYNAMIC_CHARACTER_CREATION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.DynamicCharacterSheetCreation,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_DYNAMIC_CHARACTER_SHEET_CREATION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.IllustrationPromptInjectionForCharacterAvatar,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_ILLUSTRATION_PROMPT_INJECTION_FOR_CHARACTER_AVATAR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.NarrativeDirection,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_NARRATIVE_DIRECTION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.ProseGuardian,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_PROSE_GUARDIAN_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterStatusUpdate,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_STATUS_UPDATE_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterRelationshipUpdate,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_RELATIONSHIP_UPDATE_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharactersCohesionEnforcement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTERS_COHESION_ENCORCEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.NarrativeArchitecture,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_NARRATIVE_ARCHITECTURE_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SkillChecksDescriptor,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_PATHFINDER_SKILLS_CHECKS_DESCRIPTOR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.Reflection,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_REFLECTION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.RelevantSummaries,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_RELEVANT_SUMMARIES_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SceneTrackerValidator,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_SCENE_TRACKER_VALIDATOR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharactersAdherenceEnforcement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_ADHERENCE_ENFORCEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.ProseEdition,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_PROSE_EDITION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.ProseValidator,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_PROSE_VALIDATOR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.StyleEdition,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_STYLE_EDITION_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.StyleValidator,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_STYLE_VALIDATOR_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.SceneTrackerRefiner,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_SCENE_TRACKER_REFINER_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterCardScenarioRefinement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_CARD_SCENARIO_REFINEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterCardDescriptionRefinement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_CARD_DESCRIPTION_REFINEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterCardPersonalityRefinement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_CARD_PERSONALITY_REFINEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterCardConciseDescriptionRefinement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_CARD_CONCISE_DESCRIPTION_REFINEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                            new ChatCompletionPresetsMapElement
                            {
                                Type = ChatCompletionPresetType.CharacterCardGreetingRefinement,
                                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_CARD_GREETING_REFINEMENT_COMPLETION_PRESET,
                                IsDefault = true,
                            },
                        }
                    },
                    Summary = new SummarySettings()
                    {
                        NbRawMessagesToKeepInContext = 10,
                        HotMessagesAmountLimit = 30,
                        ColdMessagesAmountLimit = 1000,
                        Short = new ShortSummaryConfig
                        {
                            NbMessageInChunk = 3,
                            MaxShortTermSummaryTokens = 4096,// Standard would probably be 4096
                        },
                        Medium = new ExtensibleSummaryConfig
                        {
                            SummarizeLastXTokens = 1024,// Standard would probably be 1024 (about 25% of Short.MaxShortTermSummaryTokens)
                            MaxTotalSummariesTokens = 2048,// Standard would probably be 2048
                        },
                        Long = new ExtensibleSummaryConfig
                        {
                            SummarizeLastXTokens = 512,// Standard would probably be 512 (about 25% of Medium.MaxShortTermSummaryTokens)
                            MaxTotalSummariesTokens = 2048,// Standard would probably be 2048
                        },
                        Extra = new ExtensibleSummaryConfig
                        {
                            SummarizeLastXTokens = 512,// Standard would probably be 512 (about 25% of Long.MaxShortTermSummaryTokens)
                            MaxTotalSummariesTokens = 2048,// Standard would probably be 2048
                        },
                        Overflow = new OverflowSummaryConfig
                        {
                            SummarizeLastXTokens = 512,// Standard would probably be 512 (about 25% of Extra.MaxShortTermSummaryTokens)
                            MaxOverflowSummaryTokens = 2048,// Standard would probably be 1024
                        },
                    }
                };

                dbContext.GlobalSettings.Add(dbSetToAdd);
                dbContext.SaveChangesAsync();
                return;
            }

            try
            {
                AddMissingRelationshipUpdateSettings(dbContext);
            } catch (Exception ex)
            {
                // An upgrade step must never prevent the app from starting
                LoggingManager.LogToFile("e4b8a1d7-6c25-4f93-8a0e-1d7c3b9f5a62", $"Couldn't add the missing relationship update settings.", ex);
            }
        }

        /// <summary>
        /// Existing database: the seed above only runs on an empty table, so add the relationship update preset mapping and, in that same run,
        /// make the providers that serve the character status update serve it too. Later runs leave the providers alone so a user can opt one out.
        /// Reassigns the JSON columns so the change is detected.
        /// </summary>
        private static void AddMissingRelationshipUpdateSettings(StorageDbContext dbContext)
        {
            var globalSettings = dbContext.GlobalSettings.FirstOrDefault();
            if (globalSettings == null)
            {
                return;
            }

            bool changed = false;

            var presetsMap = globalSettings.ChatCompletionPresetsMap?.Map;
            bool isFirstUpgrade = presetsMap != null && !presetsMap.Any(a => a.Type == ChatCompletionPresetType.CharacterRelationshipUpdate);
            if (isFirstUpgrade)
            {
                var updatedMap = new List<ChatCompletionPresetsMapElement>(presetsMap)
                {
                    new ChatCompletionPresetsMapElement
                    {
                        Type = ChatCompletionPresetType.CharacterRelationshipUpdate,
                        ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_RELATIONSHIP_UPDATE_COMPLETION_PRESET,
                        IsDefault = true,
                    }
                };
                globalSettings.ChatCompletionPresetsMap = new ChatCompletionPresetsMap { Map = updatedMap };
                changed = true;
            }

            if (isFirstUpgrade && globalSettings.LLMProviders != null)
            {
                var providersToUpdate = globalSettings.LLMProviders
                    .Where(w => w.Tags != null && w.Tags.Contains(ChatCompletionPresetType.CharacterStatusUpdate) && !w.Tags.Contains(ChatCompletionPresetType.CharacterRelationshipUpdate))
                    .ToList();

                if (providersToUpdate.Count > 0)
                {
                    foreach (var provider in providersToUpdate)
                    {
                        provider.Tags = [.. provider.Tags, ChatCompletionPresetType.CharacterRelationshipUpdate];
                    }
                    globalSettings.LLMProviders = new List<LLMProviderConfig>(globalSettings.LLMProviders);
                    changed = true;
                }
            }

            if (changed)
            {
                dbContext.SaveChanges();
            }
        }

        // ********************************************************************
        //                            Public
        // ********************************************************************
        public async Task<GlobalSettingsDbModel> GetGlobalSettingsAsync()
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return dbContext.GlobalSettings.FirstOrDefault();// TODO get by UserId eventually
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("218243a4-2b6f-460e-a99c-5375e5c97ad9", $"Error when querying Db on table GlobalSettings.", ex);
                return null;
            }
        }

        public async Task<bool> UpdateGlobalSettingsAsync(GlobalSettingsDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var globalSettings = dbContext.GlobalSettings.FirstOrDefault();

                if (globalSettings == null)
                {
                    LoggingManager.LogToFile("d10b2253-933f-44d2-ae34-e97b0bdd6662", $"GlobalSettings to update wasn't found in storage.");
                    return false;
                }

                // Only handle overridable fields
                globalSettings.LLMProviders = dbModel.LLMProviders;
                globalSettings.ChatCompletionPresetsMap = dbModel.ChatCompletionPresetsMap;
                globalSettings.Summary = dbModel.Summary;

                var result = dbContext.GlobalSettings.Update(globalSettings);
                if (result.State != EntityState.Modified)
                {
                    LoggingManager.LogToFile("7003830b-7053-4cb2-9a7a-0f428a169c93", $"Error when updating GlobalSettings. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(dbModel)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("15ba9469-d33d-4cd8-969e-dd50621f518c", $"Error when querying pending queries on table GlobalSettings.", ex);
                return false;
            }
        }
    }
}
