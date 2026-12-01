namespace CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements
{
    public interface ICharacterCardRefinementDal
    {
        Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync(Func<CharacterCardRefinementDbModel, bool> func);
        Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync();
        Task<CharacterCardRefinementDbModel> AddCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel);
        Task<bool> UpdateCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel);
        Task<bool> DeleteCharacterCardRefinementQueryAsync(string characterCardRefinementQueryId);
        Task<bool> DeleteCharacterCardRefinementQueryAsync(Func<CharacterCardRefinementDbModel, bool> func);
    }
}
