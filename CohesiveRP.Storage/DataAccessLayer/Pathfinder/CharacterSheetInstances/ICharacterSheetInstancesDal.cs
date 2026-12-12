using CohesiveRP.Storage.DataAccessLayer.Chats;

namespace CohesiveRP.Storage.DataAccessLayer.Users
{
    public interface ICharacterSheetInstancesDal
    {
        Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesAsync();
        Task<CharacterSheetInstancesDbModel> GetCharacterSheetsInstanceByChatIdAsync(string chatId);
        Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesByFuncAsync(Func<CharacterSheetInstancesDbModel, bool> func);
        Task<CharacterSheetInstancesDbModel> AddCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> UpdateCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> MutateCharacterSheetInstancesAsync(string chatId, Func<CharacterSheetInstancesDbModel, Task<bool>> mutator);
        Task<bool> DeleteCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel);
        Task<bool> DeleteCharacterSheetsInstanceAsync(Func<CharacterSheetInstancesDbModel, bool> func);
        Task<bool> DeleteCharacterSheetInstancesFromCharacterSheetAsync(CharacterSheetDbModel dbModel);
    }
}
