using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;

namespace CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement
{
    public interface ICharacterCardRefinementLLMQueryProcessor
    {
        Task<CharacterCardRefinementResult> ProcessAsync(CharacterCardRefinementDbModel query);
    }
}
