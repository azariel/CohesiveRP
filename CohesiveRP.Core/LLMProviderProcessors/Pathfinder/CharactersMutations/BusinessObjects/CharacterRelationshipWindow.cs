using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects
{
    /// <summary>
    /// Shared computation of the messages a relationship update covers, so the trigger and the prompt builder always agree.
    /// Indexes are positions in the hot messages ordered by creation date.
    /// </summary>
    public static class CharacterRelationshipWindow
    {
        /// <summary>
        /// First message to analyze: the one after the last checked message, but never before the message the character entered the scene at.
        /// A message that is no longer among the hot messages resolves to -1, meaning everything still hot is newer.
        /// </summary>
        public static int GetStartIndex(CharacterSheetInstance instance, Func<string, int> resolveIndex)
        {
            int afterCheckpoint = resolveIndex(instance.LastRelationshipCheckMessageId) + 1;
            int enteredAt = Math.Max(0, resolveIndex(instance.EnteredSceneAtMessageId));
            return Math.Max(afterCheckpoint, enteredAt);
        }

        /// <summary>
        /// Exclusive end index: the newest messages are left out because the User can still edit or delete them.
        /// A character who left the scene stops at the last message they were seen in, so the messages without them are not sent.
        /// </summary>
        public static int GetEndIndexExclusive(CharacterSheetInstance instance, int messageCount, Func<string, int> resolveIndex)
        {
            int stableEnd = Math.Max(0, messageCount - CharacterStatusUpdateConstants.RECENT_ACTIVITY_STABILITY_WINDOW);
            if (instance.IsPresentInScene)
            {
                return stableEnd;
            }

            // Not found (no sighting, or no longer among the hot messages) gives an empty window
            return Math.Min(stableEnd, resolveIndex(instance.LastSeenInSceneMessageId) + 1);
        }

        /// <summary>
        /// Window a character is due to have analyzed, or false when there is nothing to do yet.
        /// A character in the scene is due once enough new stable messages piled up since the window start.
        /// A character who left is due as long as it was seen in a stable message after its checkpoint.
        /// Derived from the stored state each time, so it never drifts from the messages.
        /// </summary>
        public static bool TryGetDueWindow(CharacterSheetInstance instance, int messageCount, Func<string, int> resolveIndex, out int startIndex, out int endIndexExclusive)
        {
            startIndex = 0;
            endIndexExclusive = 0;

            // Only characters have relationship memories, the persona instance has no character id
            if (string.IsNullOrWhiteSpace(instance.CharacterId))
            {
                return false;
            }

            startIndex = GetStartIndex(instance, resolveIndex);
            endIndexExclusive = GetEndIndexExclusive(instance, messageCount, resolveIndex);

            int minimumMessages = instance.IsPresentInScene ? CharacterRelationshipConstants.RELATIONSHIP_UPDATE_MESSAGE_THRESHOLD : 1;
            return endIndexExclusive - startIndex >= minimumMessages;
        }

        /// <summary>
        /// Largest window that is guaranteed to be among the hot messages: after a cold transfer (a fifth of the limit moves out) only
        /// the rest remains, and the unstable tail is not sent. Derived from the setting so lowering it cannot silently skip messages.
        /// </summary>
        public static int GetMaxWindowMessages(int hotMessagesAmountLimit)
        {
            return Math.Max(1, hotMessagesAmountLimit - hotMessagesAmountLimit / 5 - CharacterStatusUpdateConstants.RECENT_ACTIVITY_STABILITY_WINDOW);
        }
    }
}
