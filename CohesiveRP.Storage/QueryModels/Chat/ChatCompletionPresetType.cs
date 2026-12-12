namespace CohesiveRP.Storage.QueryModels.Chat
{
    public enum ChatCompletionPresetType
    {
        Main = 0,
        Summarize = 1,
        SummariesMerge = 2,
        SceneTracker = 3,
        SkillChecksInitiator = 4,
        SPECIAL_CharacterSheetGeneration = 5,
        //SceneAnalyze = 6,
        DynamicCharacterCreation = 7,
        DynamicCharacterSheetCreation = 8,
        IllustrationPromptInjectionForCharacterAvatar = 9,
        // ChatAdditions
        //CohesionEnforcement = 10,
        NarrativeArchitecture = 11,
        NarrativeDirection = 12,
        ProseGuardian = 13,
        CharacterStatusUpdate = 14,
        SkillChecksDescriptor = 15,
        CharactersCohesionEnforcement = 16,
        Reflection = 17,
        RelevantSummaries = 18,
        SceneTrackerValidator = 19,
        CharactersAdherenceEnforcement = 20,
        ProseEdition = 21,
        ProseValidator = 22,
        StyleEdition = 23,
        StyleValidator = 24,
        SceneTrackerRefiner = 25,
        CharacterCardScenarioRefinement = 26,
        CharacterCardDescriptionRefinement = 27,
        CharacterCardPersonalityRefinement = 28,
        CharacterCardConciseDescriptionRefinement = 29,
        CharacterCardGreetingRefinement = 30,// first message and alternate greetings
        CharacterRelationshipUpdate = 31,
    }
}
