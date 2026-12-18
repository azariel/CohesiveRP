using System.Security.Cryptography;
using System.Text;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    /// <summary>
    /// Fingerprint of what a user sees and can edit in a relationship, so a manual edit can tell that a relationship update changed it since it was loaded.
    /// </summary>
    public static class RelationshipMemoryVersion
    {
        private const char FIELD_SEPARATOR = '\u001f';
        private const char ITEM_SEPARATOR = '\u001e';

        public static string Compute(RelationshipMemory memory)
        {
            string interactions = string.Join(ITEM_SEPARATOR, (memory?.RecentInteractions ?? new()).Where(w => w != null).Select(s => s.Summary));
            string moments = string.Join(ITEM_SEPARATOR, (memory?.DefiningMoments ?? new())
                .Where(w => w != null)
                .OrderBy(o => o.DefiningMomentId, StringComparer.Ordinal)
                .Select(s => $"{s.DefiningMomentId}{FIELD_SEPARATOR}{s.Summary}{FIELD_SEPARATOR}{s.Impact}"));

            string text = string.Join(FIELD_SEPARATOR, memory?.LatentMood, memory?.OlderInteractionsSummary, interactions, moments);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
        }
    }
}
