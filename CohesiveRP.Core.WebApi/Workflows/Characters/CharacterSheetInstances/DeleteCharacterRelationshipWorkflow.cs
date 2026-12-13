using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets;

public class DeleteCharacterRelationshipWorkflow : IDeleteCharacterRelationshipWorkflow
{
    private IStorageService storageService;
    private IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow;

    public DeleteCharacterRelationshipWorkflow(IStorageService storageService, IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow)
    {
        this.storageService = storageService;
        this.getCharacterRelationshipsWorkflow = getCharacterRelationshipsWorkflow;
    }

    /// <summary>
    /// Clears one relationship memory. It starts again from the next relationship update of the character.
    /// </summary>
    public async Task<IWebApiResponseDto> DeleteCharacterRelationshipAsync(string chatId, string characterId, string targetCharacterId, string targetPersonaId)
    {
        bool hasCharacterTarget = !string.IsNullOrWhiteSpace(targetCharacterId);
        bool hasPersonaTarget = !string.IsNullOrWhiteSpace(targetPersonaId);
        if (string.IsNullOrWhiteSpace(chatId) || string.IsNullOrWhiteSpace(characterId) || hasCharacterTarget == hasPersonaTarget)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                Message = "Request to delete a relationship was malformed: chatId, characterId and exactly one target id are required."
            };
        }

        bool found = false;
        bool saved = await storageService.MutateCharacterSheetInstancesAsync(chatId, freshCharacterSheetInstances =>
        {
            CharacterSheetInstance owner = freshCharacterSheetInstances.CharacterSheetInstances?.FirstOrDefault(f => f.CharacterId == characterId);
            RelationshipMemory memory = RelationshipMemoryFinder.Find(freshCharacterSheetInstances, characterId, targetCharacterId, targetPersonaId);
            if (owner == null || memory == null)
            {
                return Task.FromResult(false);
            }

            found = true;
            owner.RelationshipMemories.Remove(memory);
            return Task.FromResult(true);
        });

        if (!found)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.NotFound,
                Message = $"Relationship of characterId [{characterId}] in chatId [{chatId}] was not found."
            };
        }

        if (!saved)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Request to delete a relationship failed to process against the storage."
            };
        }

        return await getCharacterRelationshipsWorkflow.GetCharacterRelationshipsAsync(chatId, characterId);
    }
}
