using CohesiveRP.Core.LLMProviderManager.Main;
using CohesiveRP.Core.LLMProviderProcessors.ChatAdditions;
using CohesiveRP.Core.LLMProviderProcessors.Cohesion;
using CohesiveRP.Core.LLMProviderProcessors.DynamicCharacterCreator;
using CohesiveRP.Core.LLMProviderProcessors.Illustrator.MainCharacterAvatar;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.SkillChecksInitiator;
using CohesiveRP.Core.LLMProviderProcessors.Queue;
using CohesiveRP.Core.LLMProviderProcessors.Reflection;
using CohesiveRP.Core.LLMProviderProcessors.SceneTracker;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderManager
{
    public class LLMProviderQueryerFactory : ILLMProviderQueryerFactory
    {
        private IPromptContextBuilderFactory promptContextBuilderFactory;
        private IPromptContextElementBuilderFactory promptContextElementBuilderFactory;
        private IStorageService storageService;
        private IHttpLLMApiProviderService httpLLMApiProviderService;
        ILLMProviderProcessorQueuer LLMProviderProcessorQueuer;
        private ISummaryService summaryService;
        private ISceneTrackerPostProcess sceneTrackerPostProcess;

        private static readonly BackgroundQuerySystemTags[] RunningTagPriority = Enum.GetValues<BackgroundQuerySystemTags>()
            .Where(tag => tag != BackgroundQuerySystemTags.custom)
            .ToArray();

        public LLMProviderQueryerFactory(
            IPromptContextBuilderFactory promptContextBuilderFactory,
            IPromptContextElementBuilderFactory promptContextElementBuilderFactory,
            IStorageService storageService,
            IHttpLLMApiProviderService httpLLMApiProviderService,
            ILLMProviderProcessorQueuer LLMProviderProcessorQueuer,
            ISummaryService summaryService,
            ISceneTrackerPostProcess sceneTrackerPostProcess)
        {
            this.promptContextBuilderFactory = promptContextBuilderFactory;
            this.promptContextElementBuilderFactory = promptContextElementBuilderFactory;
            this.storageService = storageService;
            this.LLMProviderProcessorQueuer = LLMProviderProcessorQueuer;
            this.httpLLMApiProviderService = httpLLMApiProviderService;
            this.summaryService = summaryService;
            this.sceneTrackerPostProcess = sceneTrackerPostProcess;
        }

        private BackgroundQuerySystemTags GetRunningTagFromTags(List<string> tags)
        {
            var tagSet = new HashSet<string>(tags);

            foreach (var candidate in RunningTagPriority)
            {
                if (tagSet.Contains(candidate.ToString()))
                    return candidate;
            }

            return BackgroundQuerySystemTags.custom;
        }

        public async Task<ILLMQueryProcessor> GenerateAsync(BackgroundQueryDbModel queryModel)
        {
            if (queryModel == null)
            {
                return null;
            }

            var runningTag = GetRunningTagFromTags(queryModel.Tags);

            ILLMQueryProcessor processor = runningTag switch
            {
                BackgroundQuerySystemTags.main =>
                    new MainLLMQueryProcessor(ChatCompletionPresetType.Main, BackgroundQuerySystemTags.main, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, LLMProviderProcessorQueuer, summaryService),
                BackgroundQuerySystemTags.sceneTracker =>
                    new SceneTrackerLLMQueryProcessor(ChatCompletionPresetType.SceneTracker, BackgroundQuerySystemTags.sceneTracker, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                //BackgroundQuerySystemTags.sceneAnalyze =>
                //    new SceneAnalyzerLLMQueryProcessor(ChatCompletionPresetType.SceneAnalyze, BackgroundQuerySystemTags.sceneAnalyze, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.shortSummary =>
                    new ShortSummaryLLMQueryProcessor(ChatCompletionPresetType.Summarize, BackgroundQuerySystemTags.shortSummary, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.mediumSummary =>
                    new SummaryMergerLLMQueryProcessor(ChatCompletionPresetType.SummariesMerge, BackgroundQuerySystemTags.mediumSummary, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.longSummary =>
                    new SummaryMergerLLMQueryProcessor(ChatCompletionPresetType.SummariesMerge, BackgroundQuerySystemTags.longSummary, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.extraSummary =>
                    new SummaryMergerLLMQueryProcessor(ChatCompletionPresetType.SummariesMerge, BackgroundQuerySystemTags.extraSummary, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.overflowSummary =>
                    new SummaryMergerLLMQueryProcessor(ChatCompletionPresetType.SummariesMerge, BackgroundQuerySystemTags.overflowSummary, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.relevantSummaries =>
                new RelevantSummariesLLMQueryProcessor(ChatCompletionPresetType.RelevantSummaries, BackgroundQuerySystemTags.relevantSummaries, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.skillChecksInitiator =>
                    new SkillChecksInitiatorLLMQueryProcessor(ChatCompletionPresetType.SkillChecksInitiator, BackgroundQuerySystemTags.skillChecksInitiator, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.dynamicCharacterCreation =>
                    new DynamicCharacterCreatorLLMQueryProcessor(ChatCompletionPresetType.DynamicCharacterCreation, BackgroundQuerySystemTags.dynamicCharacterCreation, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.dynamicCharacterSheetCreation =>
                    new DynamicCharacterSheetCreatorLLMQueryProcessor(ChatCompletionPresetType.DynamicCharacterSheetCreation, BackgroundQuerySystemTags.dynamicCharacterSheetCreation, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.illustrationPromptInjectionForCharacterAvatar =>
                    new IllustrationPromptInjectionForCharacterAvatarLLMQueryProcessor(ChatCompletionPresetType.IllustrationPromptInjectionForCharacterAvatar, BackgroundQuerySystemTags.illustrationPromptInjectionForCharacterAvatar, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                // Chat Additions
                BackgroundQuerySystemTags.narrativeArchitecture =>
                    new NarrativeArchitectureLLMQueryProcessor(ChatCompletionPresetType.NarrativeArchitecture, BackgroundQuerySystemTags.narrativeArchitecture, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.narrativeDirection =>
                    new NarrativeDirectionLLMQueryProcessor(ChatCompletionPresetType.NarrativeDirection, BackgroundQuerySystemTags.narrativeDirection, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.proseGuardian =>
                    new ProseGuardianLLMQueryProcessor(ChatCompletionPresetType.ProseGuardian, BackgroundQuerySystemTags.proseGuardian, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, LLMProviderProcessorQueuer, summaryService),
                BackgroundQuerySystemTags.characterStatusUpdate =>
                    new CharacterStatusUpdateLLMQueryProcessor(ChatCompletionPresetType.CharacterStatusUpdate, BackgroundQuerySystemTags.characterStatusUpdate, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.characterRelationshipUpdate =>
                    new CharacterRelationshipUpdateLLMQueryProcessor(ChatCompletionPresetType.CharacterRelationshipUpdate, BackgroundQuerySystemTags.characterRelationshipUpdate, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.skillChecksDescriptor =>
                    new SkillChecksDescriptorLLMQueryProcessor(ChatCompletionPresetType.SkillChecksDescriptor, BackgroundQuerySystemTags.skillChecksDescriptor, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.charactersCohesionEnforcement =>
                    new CharactersCohesionEnforcementLLMQueryProcessor(ChatCompletionPresetType.CharactersCohesionEnforcement, BackgroundQuerySystemTags.charactersCohesionEnforcement, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.reflection =>
                    new ReflectionLLMQueryProcessor(ChatCompletionPresetType.Reflection, BackgroundQuerySystemTags.reflection, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.sceneTrackerValidator =>
                    new SceneTrackerValidatorLLMQueryProcessor(ChatCompletionPresetType.SceneTrackerValidator, BackgroundQuerySystemTags.sceneTrackerValidator, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService, sceneTrackerPostProcess),
                BackgroundQuerySystemTags.sceneTrackerRefiner =>
                    new SceneTrackerRefinerLLMQueryProcessor(ChatCompletionPresetType.SceneTrackerRefiner, BackgroundQuerySystemTags.sceneTrackerRefiner, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService, sceneTrackerPostProcess),
                                BackgroundQuerySystemTags.proseValidator =>
                    new ProseValidatorLLMQueryProcessor(ChatCompletionPresetType.ProseValidator, BackgroundQuerySystemTags.proseValidator, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.proseEdition =>
                    new ProseEditionLLMQueryProcessor(ChatCompletionPresetType.ProseEdition, BackgroundQuerySystemTags.proseEdition, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                 BackgroundQuerySystemTags.styleValidator =>
                    new StyleValidatorLLMQueryProcessor(ChatCompletionPresetType.StyleValidator, BackgroundQuerySystemTags.styleValidator, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                BackgroundQuerySystemTags.styleEdition =>
                    new StyleEditionLLMQueryProcessor(ChatCompletionPresetType.StyleEdition, BackgroundQuerySystemTags.styleEdition, queryModel, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService),
                _ => null
            };

            if (processor == null)
                return null;

            if (!await processor.InitializeAsync())
                return null;

            return processor;
        }

        //public ILLMQueryProcessor GenerateRegenerateCharacterSheetProcessor()
        //{
        //     return new RegenerateCharacterSheetQueryProcessor(ChatCompletionPresetType.RegenerateCharacterSheet, null, null, promptContextBuilderFactory, promptContextElementBuilderFactory, storageService, httpLLMApiProviderService, summaryService);
        //}
    }
}
