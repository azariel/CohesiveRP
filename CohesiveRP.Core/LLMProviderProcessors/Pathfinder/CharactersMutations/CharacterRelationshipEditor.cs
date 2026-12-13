using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    /// <summary>
    /// Applies a manual edit of a relationship memory, with the same caps as the background update so an edit cannot break what the prompt builder expects.
    /// </summary>
    public static class CharacterRelationshipEditor
    {
        /// <summary>
        /// Replaces the editable fields of the memory by the submitted ones. Lists are replaced as a whole, so an item that is not submitted is deleted.
        /// A defining moment keeps its stored metadata when its id is known, and its age restarts when its text or impact changed.
        /// </summary>
        public static void Apply(RelationshipMemory memory, string latentMood, string olderInteractionsSummary, List<RelationshipInteraction> recentInteractions, List<RelationshipDefiningMoment> definingMoments)
        {
            memory.LatentMood = Clean(latentMood, CharacterRelationshipConstants.MAX_LATENT_MOOD_CHARACTERS);
            memory.OlderInteractionsSummary = Clean(olderInteractionsSummary, CharacterRelationshipConstants.MAX_OLDER_INTERACTIONS_SUMMARY_CHARACTERS);

            // Newest last: when too many are submitted, the oldest ones are dropped
            memory.RecentInteractions = (recentInteractions ?? new())
                .Where(w => w != null && !string.IsNullOrWhiteSpace(w.Summary))
                .Select(s => new RelationshipInteraction
                {
                    Summary = Clean(s.Summary, CharacterRelationshipConstants.MAX_INTERACTION_SUMMARY_CHARACTERS),
                    LastMessageId = s.LastMessageId,
                    InRoleplayDateTime = s.InRoleplayDateTime,
                })
                .TakeLast(CharacterRelationshipConstants.MAX_RECENT_INTERACTIONS)
                .ToList();

            List<RelationshipDefiningMoment> storedMoments = memory.DefiningMoments ?? new();
            List<RelationshipDefiningMoment> editedMoments = new();
            foreach (RelationshipDefiningMoment submitted in definingMoments ?? new())
            {
                if (submitted == null || string.IsNullOrWhiteSpace(submitted.Summary))
                {
                    continue;
                }

                string summary = Clean(submitted.Summary, CharacterRelationshipConstants.MAX_DEFINING_MOMENT_SUMMARY_CHARACTERS);
                int impact = Math.Clamp(submitted.Impact, 1, 10);
                RelationshipDefiningMoment stored = string.IsNullOrWhiteSpace(submitted.DefiningMomentId)
                    ? null
                    : storedMoments.FirstOrDefault(f => f.DefiningMomentId == submitted.DefiningMomentId);

                if (stored != null && editedMoments.Any(a => a.DefiningMomentId == stored.DefiningMomentId))
                {
                    continue;
                }

                bool isUnchanged = stored != null && stored.Summary == summary && stored.Impact == impact;
                editedMoments.Add(new RelationshipDefiningMoment
                {
                    DefiningMomentId = stored?.DefiningMomentId ?? Guid.NewGuid().ToString(),
                    Summary = summary,
                    Impact = impact,
                    LastMessageId = stored?.LastMessageId ?? submitted.LastMessageId,
                    InRoleplayDateTime = stored?.InRoleplayDateTime ?? submitted.InRoleplayDateTime,
                    UpdatesSinceTouched = isUnchanged ? stored.UpdatesSinceTouched : 0,
                });
            }

            // Strongest first, the same order the background update keeps, then capped
            memory.DefiningMoments = editedMoments
                .OrderByDescending(CharacterRelationshipMerger.GetDefiningMomentScore)
                .Take(CharacterRelationshipConstants.MAX_DEFINING_MOMENTS)
                .ToList();
        }

        private static string Clean(string value, int maxCharacters)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            string trimmed = value.Trim();
            return trimmed.Length > maxCharacters ? trimmed.Substring(0, maxCharacters).TrimEnd() : trimmed;
        }
    }
}
