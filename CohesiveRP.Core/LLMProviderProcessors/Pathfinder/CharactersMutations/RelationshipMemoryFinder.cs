using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    public static class RelationshipMemoryFinder
    {
        /// <summary>
        /// The memory the owner character keeps about a target, which is a character or the persona. Null when there is none.
        /// </summary>
        public static RelationshipMemory Find(CharacterSheetInstancesDbModel characterSheetInstances, string ownerCharacterId, string targetCharacterId, string targetPersonaId)
        {
            CharacterSheetInstance owner = characterSheetInstances?.CharacterSheetInstances?.FirstOrDefault(f => f.CharacterId == ownerCharacterId);
            return owner?.RelationshipMemories?.FirstOrDefault(f =>
                (!string.IsNullOrWhiteSpace(targetCharacterId) && f.TargetCharacterId == targetCharacterId) ||
                (!string.IsNullOrWhiteSpace(targetPersonaId) && f.TargetPersonaId == targetPersonaId));
        }
    }
}
