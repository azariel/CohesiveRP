using System.Text.Json;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Storage.Common;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Users;
using Microsoft.EntityFrameworkCore;

namespace CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements
{
    /// <summary>
    /// DataAccessLayer around character card refinements.
    /// </summary>
    public class CharacterCardRefinementDal : StorageDal, ICharacterCardRefinementDal
    {
        private readonly IDbContextFactory<StorageDbContext> contextFactory;

        public CharacterCardRefinementDal(JsonSerializerOptions jsonSerializerOptions, IDbContextFactory<StorageDbContext> contextFactory) : base(jsonSerializerOptions)
        {
            this.contextFactory = contextFactory;
            Cleanup();
        }

        private void Cleanup()
        {
            using var dbContext = contextFactory.CreateDbContext();
            dbContext.Database.EnsureCreated();

            // Always clear completed rows in this table upon startup
            dbContext.CharacterCardRefinementQueries.Where(w => w.Status == CharacterCardRefinementStatus.Completed).ExecuteDelete();

            // Reset InProgress queries
            var inProgressQueries = dbContext.CharacterCardRefinementQueries.Where(w => w.Status == CharacterCardRefinementStatus.Processing).ToList();
            foreach (var item in inProgressQueries)
            {
                item.Status = CharacterCardRefinementStatus.Pending;
            }

            dbContext.SaveChanges();
        }

        // ********************************************************************
        //                            Public
        // ********************************************************************
        public async Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync(Func<CharacterCardRefinementDbModel, bool> func)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();

                if (func == null)
                    return dbContext.CharacterCardRefinementQueries.ToArray();

                var result = await dbContext.CharacterCardRefinementQueries.AsAsyncEnumerable().Where(func.Invoke).ToArrayAsync();
                return result;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("55998cfb-1aa6-4974-a2ee-a57c8903ec7e", $"Error when querying Db on table CharacterCardRefinementQueries.", ex);
                return null;
            }
        }

        public async Task<CharacterCardRefinementDbModel[]> GetCharacterCardRefinementQueriesAsync()
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                return await dbContext.CharacterCardRefinementQueries.ToArrayAsync();
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("4872e835-f957-4a16-bc85-da789a4367a0", $"Error when querying Db on table CharacterCardRefinementQueries.", ex);
                return null;
            }
        }

        public async Task<CharacterCardRefinementDbModel> AddCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();

                // Force those fields
                dbModel.CharacterCardRefinementQueryId = Guid.NewGuid().ToString();
                dbModel.CreatedAtUtc = DateTime.UtcNow;

                var result = await dbContext.CharacterCardRefinementQueries.AddAsync(dbModel);

                if (result.State != EntityState.Added)
                {
                    LoggingManager.LogToFile("29945ce8-4a9a-4c58-a1e0-9162b5f7b0dd", $"Error when querying Db on table CharacterCardRefinementQueries. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}].");
                    return null;
                }

                await dbContext.SaveChangesAsync();
                return result.Entity;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("0ffc2bec-e45f-4a3a-b16a-1d0b96c7fb09", $"Error when querying Db on table CharacterCardRefinementQueries.", ex);
                return null;
            }
        }

        // TODO: return the resulting instance instead so that we can keep track of umodified fields (system)
        public async Task<bool> UpdateCharacterCardRefinementQueryAsync(CharacterCardRefinementDbModel dbModel)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var item = dbContext.CharacterCardRefinementQueries.AsNoTracking().FirstOrDefault(w => w.CharacterCardRefinementQueryId == dbModel.CharacterCardRefinementQueryId);

                if (item == null)
                {
                    LoggingManager.LogToFile("8fa05eeb-a16f-45dc-a815-7a11475ee032", $"CharacterCardRefinementQuery [{dbModel.CharacterCardRefinementQueryId}] to update wasn't found in storage.");
                    return false;
                }

                // Force set the system, unmodifiable fields to avoid any unwanted changes
                dbModel.CreatedAtUtc = item.CreatedAtUtc;

                var result = dbContext.CharacterCardRefinementQueries.Update(dbModel);
                if (result.State != EntityState.Modified)
                {
                    LoggingManager.LogToFile("2601b368-4e48-4f48-86bb-ebd2a6c804ce", $"Error when updating CharacterCardRefinementQuery. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]. dbModel: [{JsonCommonSerializer.SerializeToString(dbModel)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("ddbf4fbb-c302-47ec-93fd-050b0251ef54", $"Error when querying pending queries on table CharacterCardRefinementQueries.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterCardRefinementQueryAsync(string CharacterCardRefinementId)
        {
            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var item = dbContext.CharacterCardRefinementQueries.AsNoTracking().FirstOrDefault(w => w.CharacterCardRefinementQueryId == CharacterCardRefinementId);

                if (item == null)
                {
                    LoggingManager.LogToFile("0f8d70e0-3ee3-494e-90ad-fa7cd8d324d2", $"CharacterCardRefinementQuery [{CharacterCardRefinementId}] to delete wasn't found in storage.");
                    return false;
                }

                var result = dbContext.CharacterCardRefinementQueries.Remove(item);
                if (result.State != EntityState.Deleted)
                {
                    LoggingManager.LogToFile("a5cab569-322b-4b20-b294-8d61b11ba8d9", $"Error when deleting a specific CharacterCardRefinementQuery [{CharacterCardRefinementId}]. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}].");
                    return false;
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("0ba571d2-5aba-4d47-baff-1190ce7db20b", $"Error when querying pending queries on table CharacterCardRefinementQueries.", ex);
                return false;
            }
        }

        public async Task<bool> DeleteCharacterCardRefinementQueryAsync(Func<CharacterCardRefinementDbModel, bool> func)
        {
            if (func == null)
            {
                return true;
            }

            try
            {
                using var dbContext = await contextFactory.CreateDbContextAsync();
                var items = await dbContext.CharacterCardRefinementQueries.AsAsyncEnumerable().Where(func.Invoke).ToArrayAsync();

                if (items == null || items.Length <= 0)
                {
                    LoggingManager.LogToFile("46d5d991-bbf3-49ac-8f75-30fb47dead52", $"CharacterCardRefinementQueries tied to Func [{func}] to delete weren't found in storage.");
                    return false;
                }

                foreach (var item in items)
                {
                    var result = dbContext.CharacterCardRefinementQueries.Remove(item);
                    if (result.State != EntityState.Deleted)
                    {
                        LoggingManager.LogToFile("4b39a915-d7b4-432d-9f3f-3d20c4c664a8", $"Error when deleting a specific CharacterCardRefinementQuery [{item}]. State was [{result.State}]. Result: [{JsonCommonSerializer.SerializeToString(result)}]..");
                    }
                }

                await dbContext.SaveChangesAsync();
                return true;
            } catch (Exception ex)
            {
                LoggingManager.LogToFile("1bd05157-384d-401e-838c-2c246a94d86f", $"Error when querying queries on table CharacterCardRefinementQueries.", ex);
                return false;
            }
        }
    }
}
