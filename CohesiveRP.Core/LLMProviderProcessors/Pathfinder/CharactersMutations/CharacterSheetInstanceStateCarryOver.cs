using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    public static class CharacterSheetInstanceStateCarryOver
    {
        /// <summary>
        /// Copies what the story built up on an instance (relationship memories, scene presence, check checkpoints) onto the instance that replaces it,
        /// so replacing a placeholder sheet by a generated or blueprint one does not wipe it.
        /// </summary>
        public static void Copy(CharacterSheetInstance replaced, CharacterSheetInstance replacement)
        {
            if (replaced == null || replacement == null)
            {
                return;
            }

            replacement.RelationshipMemories = replaced.RelationshipMemories ?? new();
            replacement.LastRelationshipCheckMessageId = replaced.LastRelationshipCheckMessageId;
            replacement.LastStatusCheckMessageId = replaced.LastStatusCheckMessageId;
            replacement.IsPresentInScene = replaced.IsPresentInScene;
            replacement.LastSeenInSceneMessageId = replaced.LastSeenInSceneMessageId;
            replacement.EnteredSceneAtMessageId = replaced.EnteredSceneAtMessageId;
            replacement.ConsecutiveMessagesInScene = replaced.ConsecutiveMessagesInScene;
            replacement.ConsecutiveMessagesAbsentFromScene = replaced.ConsecutiveMessagesAbsentFromScene;
            replacement.LastConfirmedAbsentMessageId = replaced.LastConfirmedAbsentMessageId;
        }
    }
}
