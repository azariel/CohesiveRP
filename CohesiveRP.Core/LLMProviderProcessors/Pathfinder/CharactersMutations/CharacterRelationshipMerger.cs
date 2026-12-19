using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DTOs;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    /// <summary>
    /// Applies the changes-only answer of a relationship update to one relationship memory.
    /// Merging the same answer twice for the same window changes nothing the second time.
    /// </summary>
    public static class CharacterRelationshipMerger
    {
        /// <summary>
        /// Returns true when the memory changed.
        /// </summary>
        public static bool Merge(RelationshipMemory memory, CharacterRelationshipUpdateEntry update, string windowLastMessageId, string inRoleplayDateTime)
        {
            if (memory == null || update == null)
            {
                return false;
            }

            bool changed = false;

            if (update.NewInteraction != null && !string.IsNullOrWhiteSpace(update.NewInteraction.Summary) && update.NewInteraction.Impact >= CharacterRelationshipConstants.INTERACTION_MIN_IMPACT)
            {
                changed |= AddInteraction(memory, update, windowLastMessageId, inRoleplayDateTime);
            }

            if (!string.IsNullOrWhiteSpace(update.LatentMood))
            {
                string mood = Truncate(update.LatentMood, CharacterRelationshipConstants.MAX_LATENT_MOOD_CHARACTERS);
                if (!string.Equals(memory.LatentMood, mood, StringComparison.Ordinal))
                {
                    memory.LatentMood = mood;
                    changed = true;
                }
            }

            changed |= ReviseDefiningMoments(memory, update.DefiningMomentRevisions);

            return changed;
        }

        private static bool AddInteraction(RelationshipMemory memory, CharacterRelationshipUpdateEntry update, string windowLastMessageId, string inRoleplayDateTime)
        {
            string summary = Truncate(update.NewInteraction.Summary, CharacterRelationshipConstants.MAX_INTERACTION_SUMMARY_CHARACTERS);
            memory.RecentInteractions ??= new();

            // Same window and same text as the newest interaction: this answer was already applied
            RelationshipInteraction newest = memory.RecentInteractions.LastOrDefault();
            if (newest != null && newest.LastMessageId == windowLastMessageId && string.Equals(newest.Summary, summary, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            memory.RecentInteractions.Add(new RelationshipInteraction
            {
                Summary = summary,
                LastMessageId = windowLastMessageId,
                InRoleplayDateTime = inRoleplayDateTime,
            });

            // The oldest interactions move into the older summary. The model rewrites it when it was asked to, otherwise they are appended.
            string pendingOlderText = null;
            while (memory.RecentInteractions.Count > CharacterRelationshipConstants.MAX_RECENT_INTERACTIONS)
            {
                pendingOlderText = string.IsNullOrWhiteSpace(pendingOlderText)
                    ? memory.RecentInteractions[0].Summary
                    : $"{pendingOlderText} {memory.RecentInteractions[0].Summary}";
                memory.RecentInteractions.RemoveAt(0);
            }

            if (pendingOlderText != null)
            {
                string older = !string.IsNullOrWhiteSpace(update.OlderInteractionsSummary)
                    ? update.OlderInteractionsSummary
                    : $"{memory.OlderInteractionsSummary} {pendingOlderText}";
                memory.OlderInteractionsSummary = TruncateKeepingEnd(older.Trim(), CharacterRelationshipConstants.MAX_OLDER_INTERACTIONS_SUMMARY_CHARACTERS);
            }

            AddDefiningMomentWhenQualified(memory, summary, update.NewInteraction.Impact, windowLastMessageId, inRoleplayDateTime);
            return true;
        }

        private static void AddDefiningMomentWhenQualified(RelationshipMemory memory, string summary, int impact, string windowLastMessageId, string inRoleplayDateTime)
        {
            impact = Math.Clamp(impact, 1, 10);
            if (impact < CharacterRelationshipConstants.DEFINING_MOMENT_MIN_IMPACT)
            {
                return;
            }

            memory.DefiningMoments ??= new();
            if (memory.DefiningMoments.Any(a => string.Equals(a.Summary, summary, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            if (memory.DefiningMoments.Count >= CharacterRelationshipConstants.MAX_DEFINING_MOMENTS)
            {
                // The lowest score is the last one (the list is ordered by score, then most recent first). A new moment has no age, so its score is its impact.
                RelationshipDefiningMoment weakest = memory.DefiningMoments.Last();
                if (impact <= GetDefiningMomentScore(weakest))
                {
                    return;
                }

                memory.DefiningMoments.Remove(weakest);
            }

            // Newest first, so that the stable ordering by impact keeps the most recent one first on ties
            memory.DefiningMoments.Insert(0, new RelationshipDefiningMoment
            {
                DefiningMomentId = Guid.NewGuid().ToString(),
                Summary = summary,
                Impact = impact,
                LastMessageId = windowLastMessageId,
                InRoleplayDateTime = inRoleplayDateTime,
            });

            OrderDefiningMoments(memory);
        }

        private static bool ReviseDefiningMoments(RelationshipMemory memory, List<CharacterRelationshipDefiningMomentRevision> revisions)
        {
            if (revisions == null || revisions.Count <= 0 || memory.DefiningMoments == null)
            {
                return false;
            }

            bool changed = false;
            foreach (var revision in revisions)
            {
                RelationshipDefiningMoment moment = memory.DefiningMoments.FirstOrDefault(f => f.DefiningMomentId == revision?.DefiningMomentId);
                if (moment == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(revision.Summary))
                {
                    string summary = Truncate(revision.Summary, CharacterRelationshipConstants.MAX_DEFINING_MOMENT_SUMMARY_CHARACTERS);
                    if (!string.Equals(moment.Summary, summary, StringComparison.Ordinal))
                    {
                        moment.Summary = summary;
                        changed = true;
                    }
                }

                if (revision.Impact != null && revision.Impact >= 1 && revision.Impact <= 10 && moment.Impact != revision.Impact.Value)
                {
                    moment.Impact = revision.Impact.Value;
                    changed = true;
                }

                // The story touched this moment again, so it is fresh again
                if (moment.UpdatesSinceTouched != 0)
                {
                    moment.UpdatesSinceTouched = 0;
                    changed = true;
                }
            }

            if (changed)
            {
                OrderDefiningMoments(memory);
            }

            return changed;
        }

        /// <summary>
        /// Impact minus an age penalty, so a fresh moment beats an old one of the same impact. Also what decides which moments reach a prompt.
        /// </summary>
        public static int GetDefiningMomentScore(RelationshipDefiningMoment moment)
        {
            return moment.Impact - moment.UpdatesSinceTouched / CharacterRelationshipConstants.DEFINING_MOMENT_UPDATES_PER_SCORE_POINT;
        }

        /// <summary>
        /// Call once per relationship update in which the pair was analyzed, before merging its answer.
        /// </summary>
        public static void AgeDefiningMoments(RelationshipMemory memory)
        {
            if (memory?.DefiningMoments == null || memory.DefiningMoments.Count <= 0)
            {
                return;
            }

            foreach (var moment in memory.DefiningMoments)
            {
                moment.UpdatesSinceTouched++;
            }

            OrderDefiningMoments(memory);
        }

        /// <summary>
        /// Best score first. The sort is stable and new moments are inserted first, so ties stay most recent first.
        /// </summary>
        private static void OrderDefiningMoments(RelationshipMemory memory)
        {
            memory.DefiningMoments = memory.DefiningMoments.OrderByDescending(GetDefiningMomentScore).ToList();
        }

        /// <summary>
        /// Shortens a model text without leaving a word or a sentence cut in half: stops at the last full sentence when it keeps
        /// at least half of the allowed length, otherwise at the last whole word.
        /// </summary>
        private static string Truncate(string value, int maxCharacters)
        {
            string trimmed = value.Trim();
            if (trimmed.Length <= maxCharacters)
            {
                return trimmed;
            }

            string cut = trimmed.Substring(0, maxCharacters);
            int lastSentenceEnd = cut.LastIndexOfAny(new[] { '.', '!', '?' });
            if (lastSentenceEnd >= maxCharacters / 2)
            {
                return cut.Substring(0, lastSentenceEnd + 1);
            }

            int lastSpace = cut.LastIndexOf(' ');
            return (lastSpace > 0 ? cut.Substring(0, lastSpace) : cut).TrimEnd();
        }

        private static string TruncateKeepingEnd(string value, int maxCharacters)
        {
            if (value.Length <= maxCharacters)
            {
                return value;
            }

            // Keep the newest part and start at a word boundary
            string tail = value.Substring(value.Length - maxCharacters);
            int firstSpace = tail.IndexOf(' ');
            return firstSpace >= 0 ? tail.Substring(firstSpace + 1).TrimStart() : tail;
        }
    }
}
