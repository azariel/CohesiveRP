namespace CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement
{
    public enum CharacterCardRefinementResult
    {
        Completed = 0,
        Retry = 1,// The provider was unavailable. The task goes back to Pending.
        Failed = 2,
    }
}
