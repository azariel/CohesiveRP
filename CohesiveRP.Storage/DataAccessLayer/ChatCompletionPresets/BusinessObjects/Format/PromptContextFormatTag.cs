namespace CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format
{
    public enum PromptContextFormatTag
    {
        Directive = 0,
        World = 1,
        LoreByKeywords = 2,
        SummaryExtraTerm = 3,
        SummaryLongTerm = 4,
        SummaryMediumTerm = 5,
        SummaryShortTerm = 6,
        LoreByQuery = 7,
        RelevantCharacters = 8,
        LastXMessages = 9,
        SceneTracker = 10,
        SceneTrackerInstructions = 11,
        CurrentObjective = 12,
        LastUserMessage = 13,
        BehavioralInstructions = 14,
        LastXMessagesToSummarize = 15,
        LastUnsummarizedMessages = 16,
        OverflowingSummariesToSummarize = 17,
        DirectCharactersDescription = 18,
        PathfinderSkillChecksInitiator = 19,
        PathfinderSkillChecksResults = 20,
        SceneAnalyze = 21,
        CharacterCreation = 22,
        CharacterSheetCreation = 23,
        IllustrationPromptInjectionForCharacterAvatar = 24,
        NarrativeArchitecture = 25,
        NarrativeDirection = 26,
        ProseGuardian = 27,
        CharacterStatusUpdateInstructions = 28,
        NarrativeDirectionInstructions = 29,
        ProseGuardianInstructions = 30,
        PathfinderSkillChecksDescriptor = 31,
        CharactersCohesionEnforcer = 32,
        //ReflectionInstructions = 33,// build the reflection prompt that will get injected into the main prompt
        Reflections = 34,// the part to inject into the main prompt
        RelevantComputedSummariesOnly = 35,
        LastAIMessageSentences = 36,
        ProseValidationEdition = 37,
        StyleValidationEdition = 38,
        CharacterCardRefinementInput = 39,
        CharacterRelationshipUpdateInstructions = 40,
        CharacterRelationships = 41,// private feelings and memories of the characters in the scene, injected into the main prompt
        Persona = 42,

    }
}
