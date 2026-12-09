using System.Text.Json;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Storage.Common;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.QueryModels.Chat;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace CohesiveRP.Storage.DataAccessLayer.Users
{
    /// <summary>
    /// DataAccessLayer around Characters.
    /// </summary>
    public class CharactersDal : StorageDal, ICharactersDal
    {
        private readonly IDbContextFactory<StorageDbContext> contextFactory;
        private readonly ICharacterSheetsDal characterSheetsDal;
        private readonly IChatsDal chatsDal;
        private readonly ICharacterCardRefinementDal characterCardRefinementDal;
        private readonly ILorebooksDal lorebooksDal;

        public CharactersDal(JsonSerializerOptions jsonSerializerOptions, IDbContextFactory<StorageDbContext> contextFactory, ICharacterSheetsDal characterSheetsDal, IChatsDal chatsDal, ICharacterCardRefinementDal characterCardRefinementDal, ILorebooksDal lorebooksDal) : base(jsonSerializerOptions)
        {
            this.contextFactory = contextFactory;
            this.characterSheetsDal = characterSheetsDal;
            this.chatsDal = chatsDal;
            this.characterCardRefinementDal = characterCardRefinementDal;
            this.lorebooksDal = lorebooksDal;

            using var dbContext = contextFactory.CreateDbContext();
            dbContext.Database.EnsureCreated();
        }

        // ********************************************************************
        //                            Public
        // ********************************************************************
        public async Task<CharacterDbModel[]> GetCharactersAsync()
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return dbContext.Characters.ToArray();
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("6f649aaf-04e1-4ecb-b9fc-c62325d1a572", $"Error when querying Db on table Characters.", ex);
                return null;
            }
        }

        public async Task<CharacterDbModel> GetCharacterByIdAsync(string id)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return dbContext.Characters.FirstOrDefault(w => w.CharacterId == id);
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("9d978fcb-ff82-4b0d-b9b6-8c73cb81170a", $"Error when querying Db on table Characters.", ex);
                return null;
            }
        }

        public async Task<CharacterDbModel> AddCharacterAsync(AddCharacterQueryModel queryModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();

                // Convert models
                CharacterDbModel CharacterDbModel = new CharacterDbModel
                {
                    CharacterId = Guid.NewGuid().ToString(),
                    CreatedAtUtc = DateTime.UtcNow,
                    Name = queryModel.Name,
                    Creator = queryModel.Creator,
                    CreatorNotes = queryModel.CreatorNotes,
                    Description = queryModel.Description,
                    IncludeDescriptionInPrompt = queryModel.IncludeDescriptionInPrompt,
                    Tags = queryModel.Tags,
                    ConciseDescription = queryModel.ConciseDescription,
                    FirstMessage = ChatMessageParserUtils.ParseMessage(queryModel.FirstMessage),
                    AlternateGreetings = queryModel.AlternateGreetings,
                    LastActivityAtUtc = DateTime.UtcNow,
                    InherentLorebookIds = queryModel.InherentLorebookIds,
                    ImageGenerationConfiguration = queryModel.ImageGenerationConfiguration,
                    Scenario = queryModel.Scenario,
                    Personality = queryModel.Personality,
                };

                EntityEntry<CharacterDbModel> result = await dbContext.Characters.AddAsync(CharacterDbModel);

                if (result.State != EntityState.Added)
                {
                    LoggingManager.LogToFile("dd691091-bdea-4b7b-9356-bea3c20a424b", $"Error when querying Db on table Characters. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}].");
                    return null;
                }

                await dbContext.SaveChangesAsync();
                return result.Entity;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("a2075ff5-1f27-4a80-82dd-615f2e454e41", $"Error when querying Db on table Characters.", ex);
                return null;
            }
        }

        public async Task<bool> UpdateCharacterAsync(CharacterDbModel characterDbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var character = dbContext.Characters.FirstOrDefault(w => w.CharacterId == characterDbModel.CharacterId);

                if (character == null)
                {
                    LoggingManager.LogToFile("20737745-2e05-4620-959c-92df2e03312c", $"Character [{characterDbModel.CharacterId}] to update wasn't found in storage.");
                    return false;
                }

                // Update only the overridable fields
                character.Description = characterDbModel.Description;
                character.IncludeDescriptionInPrompt = characterDbModel.IncludeDescriptionInPrompt;
                character.Creator = characterDbModel.Creator;
                character.CreatorNotes = characterDbModel.CreatorNotes;
                character.AlternateGreetings = characterDbModel.AlternateGreetings;
                character.FirstMessage = ChatMessageParserUtils.ParseMessage(characterDbModel.FirstMessage);
                character.Name = characterDbModel.Name;
                character.Tags = characterDbModel.Tags;
                character.ConciseDescription = characterDbModel.ConciseDescription;
                character.InherentLorebookIds = characterDbModel.InherentLorebookIds;
                character.ImageGenerationConfiguration = characterDbModel.ImageGenerationConfiguration;
                character.Scenario = characterDbModel.Scenario;
                character.Personality = characterDbModel.Personality;

                EntityEntry<CharacterDbModel> result = dbContext.Characters.Update(character);

                // Update() flags every column: the links have their own writer (SetLinkedCharacterIdsAsync), a whole-row update must never write them back
                dbContext.Entry(character).Property(p => p.LinkedCharacterIds).IsModified = false;

                if (result.State != EntityState.Modified)
                {
                    LoggingManager.LogToFile("b3cd56a6-f7b7-4bd5-be9f-a30748fec1d8", $"Error when updating a Character. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(characterDbModel)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("1bdebfc9-b832-49ea-be6d-eff2027d83e6", $"Error when querying pending queries on table Characters.", ex);
                return false;
            }
        }

        public async Task<bool> SetLinkedCharacterIdsAsync(string characterId, List<string> linkedCharacterIds)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var character = dbContext.Characters.FirstOrDefault(w => w.CharacterId == characterId);

                if (character == null)
                {
                    LoggingManager.LogToFile("5b0f7f4e-7a53-4c3b-9d3e-0e5f6a1c2b11", $"Character [{characterId}] to link wasn't found in storage.");
                    return false;
                }

                // Only this column is written, so this can't overwrite a concurrent whole-row update
                character.LinkedCharacterIds = [.. linkedCharacterIds ?? []];
                dbContext.Entry(character).Property(p => p.LinkedCharacterIds).IsModified = true;

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("c8d1b0a2-39b7-4f0e-8a64-2f7d9e3a4c52", $"Error when updating the linked characters on table Characters.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterAsync(CharacterDbModel characterDbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var character = dbContext.Characters.AsNoTracking().FirstOrDefault(w => w.CharacterId == characterDbModel.CharacterId);

                if (character == null)
                {
                    LoggingManager.LogToFile("8aff54b1-92ef-4bc9-b594-6da73992c982", $"Character [{characterDbModel.CharacterId}] to delete wasn't found in storage.");
                    return false;
                }

                EntityEntry<CharacterDbModel> result = dbContext.Characters.Remove(characterDbModel);
                if (result.State != EntityState.Deleted)
                {
                    LoggingManager.LogToFile("9ece8490-e7c5-4f30-93e2-6794953d0afb", $"Error when deleting a specific Character. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(characterDbModel)}].");
                    return false;
                }

                // Delete orphans
                await characterSheetsDal.DeleteCharacterSheetFromCharacterAsync(characterDbModel);

                // Clean the chats that were referencing this CharacterId (remove the characterId from the list and if the Chat characterIds are now empty, delete that chat entirely)
                var chatsToClean = await chatsDal.GetChatsAsync();
                chatsToClean = [..chatsToClean.Where(w => w.CharacterIds != null && w.CharacterIds.Contains(character.CharacterId))];

                foreach (var chatToClean in chatsToClean)
                {
                    chatToClean.CharacterIds = [..chatToClean.CharacterIds.Where(w => w != character.CharacterId)];

                    //  if the Chat characterIds are now empty, delete that chat entirely
                    if(chatToClean.CharacterIds == null || !chatToClean.CharacterIds.Any())
                    {
                        await chatsDal.DeleteChatAsync(chatToClean.ChatId);
                        continue;
                    }

                    await chatsDal.UpdateChatAsync(chatToClean);
                }

                // Also clean any CharacterCardRefinements that is queued or ongoing for this character
                var characterCardRefinementsToClean = await characterCardRefinementDal.GetCharacterCardRefinementQueriesAsync(f => f.CharacterId == character.CharacterId);
                foreach(var characterCardRefinementToClean in characterCardRefinementsToClean)
                {
                    await characterCardRefinementDal.DeleteCharacterCardRefinementQueryAsync(characterCardRefinementToClean.CharacterCardRefinementQueryId);
                }

                // Unlink this character from the characters that were linking to it.
                // The deleted character is excluded from the query: it is already tracked (Remove above) and loading a second instance of the same key would throw.
                var charactersToUnlink = dbContext.Characters
                    .Where(w => w.CharacterId != character.CharacterId)
                    .ToList()
                    .Where(w => w.LinkedCharacterIds != null && w.LinkedCharacterIds.Contains(character.CharacterId))
                    .ToList();

                foreach (var characterToUnlink in charactersToUnlink)
                {
                    // A new list instance is required: EF compares the JSON column by reference
                    characterToUnlink.LinkedCharacterIds = [.. characterToUnlink.LinkedCharacterIds.Where(w => w != character.CharacterId)];
                    dbContext.Entry(characterToUnlink).Property(p => p.LinkedCharacterIds).IsModified = true;
                }

                await dbContext.SaveChangesAsync();

                // The lorebooks owned by this character go with it. Done once the character is gone, so a failure can't leave a character without its lorebooks.
                var lorebooksToDelete = await lorebooksDal.GetLorebooksByFuncAsync(f => f.OwnerCharacterId == character.CharacterId);
                foreach (var lorebookToDelete in lorebooksToDelete ?? [])
                {
                    await lorebooksDal.DeleteLorebookAsync(lorebookToDelete);
                }

                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("2d6e9259-8fe1-4448-8d88-8dfb846dd2d3", $"Error when querying pending queries on table Characters.", ex);
                return false;
            }
        }
    }
}
