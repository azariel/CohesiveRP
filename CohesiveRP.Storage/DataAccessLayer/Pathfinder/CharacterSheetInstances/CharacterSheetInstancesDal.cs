using System.Collections.Concurrent;
using System.Text.Json;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Storage.Common;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using Microsoft.EntityFrameworkCore;

namespace CohesiveRP.Storage.DataAccessLayer.Users
{
    /// <summary>
    /// DataAccessLayer around CharacterSheetInstances.
    /// </summary>
    public class CharacterSheetInstancesDal : StorageDal, ICharacterSheetInstancesDal
    {
        private readonly IDbContextFactory<StorageDbContext> contextFactory;
        private readonly ConcurrentDictionary<string, SemaphoreSlim> chatLocks = new();// one lock per chat, serializes every write of that chat's instances row

        public CharacterSheetInstancesDal(JsonSerializerOptions jsonSerializerOptions, IDbContextFactory<StorageDbContext> contextFactory) : base(jsonSerializerOptions)
        {
            this.contextFactory = contextFactory;

            using var dbContext = contextFactory.CreateDbContext();
            dbContext.Database.EnsureCreated();
        }

        // ********************************************************************
        //                            Public
        // ********************************************************************
        public async Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesAsync()
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return dbContext.CharacterSheetInstances.ToArray();
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("975a683e-452f-4c08-a804-a9d7abcddfd0", $"Error when querying Db on table CharacterSheetInstances.", ex);
                return null;
            }
        }

        public async Task<CharacterSheetInstancesDbModel[]> GetCharacterSheetInstancesByFuncAsync(Func<CharacterSheetInstancesDbModel, bool> func)
        {
            if (func == null)
            {
                return null;
            }

            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var result = await dbContext.CharacterSheetInstances.AsAsyncEnumerable().Where(func.Invoke).ToArrayAsync();
                return result;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("e7490b8e-4933-4cba-ba8c-1d31b527d246", $"Error when querying Db on table CharacterSheetInstances.", ex);
                return null;
            }
        }

        public async Task<CharacterSheetInstancesDbModel> GetCharacterSheetsInstanceByChatIdAsync(string chatId)
        {
            try
            {
                // Filtered by the database, the whole table is not loaded for one chat
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return await dbContext.CharacterSheetInstances.AsNoTracking().FirstOrDefaultAsync(f => f.ChatId == chatId);
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("2c9e5b71-d4a8-4f36-b07c-8e1a3d6f9b05", $"Error when querying Db on table CharacterSheetInstances by chatId.", ex);
                return null;
            }
        }

        public async Task<CharacterSheetInstancesDbModel> AddCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();

                // Override system fields
                dbModel.CreatedAtUtc = DateTime.UtcNow;
                dbModel.LastActivityAtUtc = DateTime.UtcNow;

                var result = await dbContext.CharacterSheetInstances.AddAsync(dbModel);

                if (result.State != EntityState.Added)
                {
                    LoggingManager.LogToFile("76b81edf-df4b-4356-a760-e4e55e5f7787", $"Error when querying Db on table CharacterSheetInstances. State was [{result.State}]. dbModel: [{JsonCommonSerializer.SerializeToString(dbModel)}].");
                    return null;
                }

                await dbContext.SaveChangesAsync();
                return result.Entity;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("05e20f72-2096-490a-b7a4-6a998cc8ac18", $"Error when querying Db on table CharacterSheetInstances.", ex);
                return null;
            }
        }

        public async Task<bool> UpdateCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel)
        {
            if (dbModel == null || string.IsNullOrWhiteSpace(dbModel.ChatId))
            {
                return false;
            }

            var chatLock = GetChatLock(dbModel.ChatId);
            await chatLock.WaitAsync();
            try
            {
                return await SaveCharacterSheetsInstanceAsync(dbModel);
            } finally
            {
                chatLock.Release();
            }
        }

        /// <summary>
        /// Reads the chat's instances row, lets the mutator change it, then saves it, all under the chat's lock so concurrent writers cannot overwrite each other.
        /// The mutator returns true to save, false to skip the save. Returns true only when the row was saved.
        /// The mutator must not call another write method of this DAL for the same chat (the lock is not re-entrant), and should not wait on slow work.
        /// </summary>
        public async Task<bool> MutateCharacterSheetInstancesAsync(string chatId, Func<CharacterSheetInstancesDbModel, Task<bool>> mutator)
        {
            if (string.IsNullOrWhiteSpace(chatId) || mutator == null)
            {
                return false;
            }

            var chatLock = GetChatLock(chatId);
            await chatLock.WaitAsync();
            try
            {
                var dbModel = await GetCharacterSheetsInstanceByChatIdAsync(chatId);
                if (dbModel == null)
                {
                    LoggingManager.LogToFile("c2f6a1d4-5b7e-4e39-9a08-3d1b6f7e4c52", $"CharacterSheetInstances tethered to chatId [{chatId}] to mutate wasn't found in storage.");
                    return false;
                }

                if (!await mutator(dbModel))
                {
                    return false;
                }

                return await SaveCharacterSheetsInstanceAsync(dbModel);
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("8e3b7c10-2f4a-4d65-b1c9-6a0e5d9f3b27", $"Error when mutating CharacterSheetInstances of chatId [{chatId}].", ex);
                return false;
            } finally
            {
                chatLock.Release();
            }
        }

        private SemaphoreSlim GetChatLock(string chatId) => chatLocks.GetOrAdd(chatId, _ => new SemaphoreSlim(1, 1));

        // Saves the whole instances row. Callers must already hold the chat's lock.
        private async Task<bool> SaveCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var character = dbContext.CharacterSheetInstances.FirstOrDefault(w => w.ChatId == dbModel.ChatId);

                if (character == null)
                {
                    LoggingManager.LogToFile("71ef043b-e042-4685-86ad-f9f126d47380", $"CharacterSheetInstances tethered to chatId [{dbModel.ChatId}] to update wasn't found in storage.");
                    return false;
                }

                // System fields
                character.LastActivityAtUtc = DateTime.UtcNow;

                // Update only the overridable fields
                character.CharacterSheetInstances.Clear();
                character.CharacterSheetInstances.AddRange(dbModel.CharacterSheetInstances);

                var result = dbContext.CharacterSheetInstances.Update(character);
                if (result.State != EntityState.Modified)
                {
                    LoggingManager.LogToFile("3206db23-41d4-4556-ae1b-ce869d04d434", $"Error when updating a CharacterSheetInstances. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(dbModel)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("5f9f529b-c4a0-49a2-b9e3-59ab94e8e1ed", $"Error when querying pending queries on table CharacterSheetInstances.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterSheetsInstanceAsync(CharacterSheetInstancesDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var character = dbContext.CharacterSheetInstances.AsNoTracking().FirstOrDefault(w => w.ChatId == dbModel.ChatId);

                if (character == null)
                {
                    LoggingManager.LogToFile("183dd80c-7157-4c7f-a0bc-ef41d3817fb4", $"CharacterSheetsInstance tethered to chatId [{dbModel.ChatId}] to delete wasn't found in storage.");
                    return false;
                }

                var result = dbContext.CharacterSheetInstances.Remove(dbModel);
                if (result.State != EntityState.Deleted)
                {
                    LoggingManager.LogToFile("957607e6-3e08-4414-a162-5df2958561bd", $"Error when deleting a specific CharacterSheetsInstance. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(dbModel)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("ab52efe9-cb42-4bdd-8373-130ad789a125", $"Error when querying pending queries on table CharacterSheetInstances.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterSheetsInstanceAsync(Func<CharacterSheetInstancesDbModel, bool> func)
        {
            if (func == null)
            {
                return true;
            }

            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var characterSheetInstances = await dbContext.CharacterSheetInstances.AsAsyncEnumerable().Where(func.Invoke).ToArrayAsync();

                if (characterSheetInstances == null || characterSheetInstances.Length <= 0)
                {
                    LoggingManager.LogToFile("9406fb67-34d4-4e9a-83cd-b172d3141639", $"CharacterSheetsInstance using Func [{func}] to delete weren't found in storage.");
                    return false;
                }

                foreach (var characterSheetInstance in characterSheetInstances)
                {
                    var result = dbContext.CharacterSheetInstances.Remove(characterSheetInstance);
                    if (result.State != EntityState.Deleted)
                    {
                        // Delete what we can
                        LoggingManager.LogToFile("69a7183e-4cf3-4046-960d-9c6fc1c47e1a", $"Error when deleting specific CharacterSheetsInstances. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(characterSheetInstance)}].");
                    }
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("376c254a-4f88-4324-99ff-6e24a83eff2c", $"Error when querying pending queries on table CharacterSheetInstances.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterSheetInstancesFromCharacterSheetAsync(CharacterSheetDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                string chatId = dbContext.CharacterSheetInstances.AsNoTracking().AsEnumerable()
                    .Where(w => w.CharacterSheetInstances.Any(c => c != null && c.CharacterSheetId == dbModel.CharacterSheetId))
                    .Select(s => s.ChatId)
                    .FirstOrDefault();

                if (chatId == null)
                {
                    return false;
                }

                // TODO: only the first matching chat is cleaned (kept as it was), the instances of the other chats are left behind.
                // The row is re-read and saved inside the chat's lock so a concurrent writer cannot be overwritten.
                return await MutateCharacterSheetInstancesAsync(chatId, characterSheetInstancesDbModel =>
                {
                    characterSheetInstancesDbModel.CharacterSheetInstances.RemoveAll(c => c == null || c.CharacterSheetId == dbModel.CharacterSheetId);
                    return Task.FromResult(true);
                });
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("b18d171b-f3bd-4514-a2a2-7ef2db8322f1", $"Error when querying pending queries on table CharacterSheetInstances.", ex);
                return false;
            }
        }
    }
}
