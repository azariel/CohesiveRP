using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.PromptContext.Summary;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Settings;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.PromptContext
{
    public class PromptContextBuilderFactory : IPromptContextBuilderFactory
    {
        public async Task<IPromptContextBuilder> GenerateAsync(BackgroundQuerySystemTags generationTag, IPromptContextElementBuilderFactory promptContextElementBuilderFactory, IStorageService storageService, BackgroundQueryDbModel backgroundQuery)
        {
            GlobalSettingsDbModel globalSettings = await storageService.GetGlobalSettingsAsync();
            switch (generationTag)
            {
                case BackgroundQuerySystemTags.main:
                    return new PromptContextBuilder(ChatCompletionPresetType.Main, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.sceneTracker:
                    return new PromptContextBuilder(ChatCompletionPresetType.SceneTracker, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                //case BackgroundQuerySystemTags.sceneAnalyze:
                //    return new PromptContextBuilder(ChatCompletionPresetType.SceneAnalyze, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.shortSummary:
                    return new PromptContextBuilder(ChatCompletionPresetType.Summarize, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.mediumSummary:
                    return new PromptContextBuilder(ChatCompletionPresetType.SummariesMerge, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.longSummary:
                    return new PromptContextBuilder(ChatCompletionPresetType.SummariesMerge, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.extraSummary:
                    return new PromptContextBuilder(ChatCompletionPresetType.SummariesMerge, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.overflowSummary:
                    return new PromptContextBuilder(ChatCompletionPresetType.SummariesMerge, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.relevantSummaries:
                    return new PromptContextBuilder(ChatCompletionPresetType.RelevantSummaries, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.skillChecksInitiator:
                    return new PromptContextBuilder(ChatCompletionPresetType.SkillChecksInitiator, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.dynamicCharacterCreation:
                    return new PromptContextBuilder(ChatCompletionPresetType.DynamicCharacterCreation, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.dynamicCharacterSheetCreation:
                    return new PromptContextBuilder(ChatCompletionPresetType.DynamicCharacterSheetCreation, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.illustrationPromptInjectionForCharacterAvatar:
                    return new PromptContextBuilder(ChatCompletionPresetType.IllustrationPromptInjectionForCharacterAvatar, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.narrativeArchitecture:
                    return new PromptContextBuilder(ChatCompletionPresetType.NarrativeArchitecture, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.narrativeDirection:
                    return new PromptContextBuilder(ChatCompletionPresetType.NarrativeDirection, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.proseGuardian:
                    return new PromptContextBuilder(ChatCompletionPresetType.ProseGuardian, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.characterStatusUpdate:
                    return new PromptContextBuilder(ChatCompletionPresetType.CharacterStatusUpdate, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.characterRelationshipUpdate:
                    return new PromptContextBuilder(ChatCompletionPresetType.CharacterRelationshipUpdate, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.skillChecksDescriptor:
                    return new PromptContextBuilder(ChatCompletionPresetType.SkillChecksDescriptor, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.charactersCohesionEnforcement:
                    return new PromptContextBuilder(ChatCompletionPresetType.CharactersCohesionEnforcement, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.reflection:
                    return new PromptContextBuilder(ChatCompletionPresetType.Reflection, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.sceneTrackerValidator:
                    return new PromptContextBuilder(ChatCompletionPresetType.SceneTrackerValidator, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.sceneTrackerRefiner:
                    return new PromptContextBuilder(ChatCompletionPresetType.SceneTrackerRefiner, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.proseValidator:
                    return new PromptContextBuilder(ChatCompletionPresetType.ProseValidator, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.proseEdition:
                    return new PromptContextBuilder(ChatCompletionPresetType.ProseEdition, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.styleValidator:
                    return new PromptContextBuilder(ChatCompletionPresetType.StyleValidator, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.styleEdition:
                    return new PromptContextBuilder(ChatCompletionPresetType.StyleEdition, promptContextElementBuilderFactory, storageService, globalSettings, backgroundQuery, generationTag);
                case BackgroundQuerySystemTags.custom:
                    return null;
                default:
                    return null;
            }
        }
    }
}
