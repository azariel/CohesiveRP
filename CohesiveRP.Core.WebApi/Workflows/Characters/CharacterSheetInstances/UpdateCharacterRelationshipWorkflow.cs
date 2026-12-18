using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.WebApi.RequestDtos.Characters.CharacterSheetInstances;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets;

public class UpdateCharacterRelationshipWorkflow : IUpdateCharacterRelationshipWorkflow
{
    private IStorageService storageService;
    private IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow;

    public UpdateCharacterRelationshipWorkflow(IStorageService storageService, IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow)
    {
        this.storageService = storageService;
        this.getCharacterRelationshipsWorkflow = getCharacterRelationshipsWorkflow;
    }

    public async Task<IWebApiResponseDto> UpdateCharacterRelationshipAsync(UpdateCharacterRelationshipRequestDto requestDto)
    {
        bool hasCharacterTarget = !string.IsNullOrWhiteSpace(requestDto?.TargetCharacterId);
        bool hasPersonaTarget = !string.IsNullOrWhiteSpace(requestDto?.TargetPersonaId);
        if (requestDto == null || string.IsNullOrWhiteSpace(requestDto.ChatId) || string.IsNullOrWhiteSpace(requestDto.CharacterId) || hasCharacterTarget == hasPersonaTarget)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                Message = "Request to update a relationship was malformed: chatId, characterId and exactly one target id are required."
            };
        }

        bool found = false;
        bool hasChangedSinceLoaded = false;

        // Edit on a fresh read of the row, inside the chat's lock, so a running relationship update cannot be overwritten
        bool saved = await storageService.MutateCharacterSheetInstancesAsync(requestDto.ChatId, freshCharacterSheetInstances =>
        {
            RelationshipMemory memory = RelationshipMemoryFinder.Find(freshCharacterSheetInstances, requestDto.CharacterId, requestDto.TargetCharacterId, requestDto.TargetPersonaId);
            if (memory == null)
            {
                return Task.FromResult(false);
            }

            found = true;

            // A relationship update may have run since the edit started: saving the lists as they were loaded would drop its result
            if (!string.IsNullOrWhiteSpace(requestDto.ExpectedVersion) && requestDto.ExpectedVersion != RelationshipMemoryVersion.Compute(memory))
            {
                hasChangedSinceLoaded = true;
                return Task.FromResult(false);
            }

            CharacterRelationshipEditor.Apply(memory, requestDto.LatentMood, requestDto.OlderInteractionsSummary, requestDto.RecentInteractions, requestDto.DefiningMoments);
            return Task.FromResult(true);
        });

        if (!found)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.NotFound,
                Message = $"Relationship of characterId [{requestDto.CharacterId}] in chatId [{requestDto.ChatId}] was not found."
            };
        }

        if (hasChangedSinceLoaded)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.Conflict,
                Message = "This relationship changed since it was loaded, most likely through a relationship update. Nothing was saved."
            };
        }

        if (!saved)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Request to update a relationship failed to process against the storage."
            };
        }

        return await getCharacterRelationshipsWorkflow.GetCharacterRelationshipsAsync(requestDto.ChatId, requestDto.CharacterId);
    }
}
