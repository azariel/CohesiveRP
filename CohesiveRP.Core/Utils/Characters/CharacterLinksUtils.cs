using CohesiveRP.Storage.DataAccessLayer.Chats;

namespace CohesiveRP.Core.Utils.Characters
{
    /// <summary>
    /// Rules around the links between characters (a character lists the characters linked to it, its "sub" characters).
    /// Pure functions over the characters passed in, ids are compared ignoring the case.
    /// </summary>
    public static class CharacterLinksUtils
    {
        /// <summary>
        /// The main character first, then its linked characters, then theirs (breadth-first).
        /// Each character appears once so cycles are harmless, and linked ids that don't exist are skipped.
        /// </summary>
        public static List<string> ExpandLinkedCharacterIds(string mainCharacterId, IEnumerable<CharacterDbModel> characters)
        {
            var charactersById = characters.ToDictionary(k => k.CharacterId, StringComparer.OrdinalIgnoreCase);
            var expandedIds = new List<string> { mainCharacterId };
            var visitedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { mainCharacterId };
            var idsToExpand = new Queue<string>();
            idsToExpand.Enqueue(mainCharacterId);

            while (idsToExpand.Count > 0)
            {
                if (!charactersById.TryGetValue(idsToExpand.Dequeue(), out CharacterDbModel character))
                {
                    continue;
                }

                foreach (string linkedId in character.LinkedCharacterIds ?? [])
                {
                    if (string.IsNullOrWhiteSpace(linkedId)
                        || !charactersById.TryGetValue(linkedId, out CharacterDbModel linkedCharacter)
                        || !visitedIds.Add(linkedCharacter.CharacterId))
                    {
                        continue;
                    }

                    expandedIds.Add(linkedCharacter.CharacterId);
                    idsToExpand.Enqueue(linkedCharacter.CharacterId);
                }
            }

            return expandedIds;
        }

        /// <summary>
        /// The characters that list the given character as one of their linked characters.
        /// </summary>
        public static List<string> GetParentCharacterIds(string characterId, IEnumerable<CharacterDbModel> characters)
        {
            return [.. characters
                .Where(w => !string.Equals(w.CharacterId, characterId, StringComparison.OrdinalIgnoreCase)
                    && (w.LinkedCharacterIds ?? []).Any(a => string.Equals(a, characterId, StringComparison.OrdinalIgnoreCase)))
                .Select(s => s.CharacterId)];
        }

        /// <summary>
        /// The ids of the characters that at least one other character lists as linked (the ones that have a parent),
        /// found in one pass over the characters.
        /// </summary>
        public static HashSet<string> GetCharacterIdsWithParent(IEnumerable<CharacterDbModel> characters)
        {
            var idsWithParent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (CharacterDbModel character in characters)
            {
                foreach (string linkedId in character.LinkedCharacterIds ?? [])
                {
                    if (!string.IsNullOrWhiteSpace(linkedId) && !string.Equals(linkedId, character.CharacterId, StringComparison.OrdinalIgnoreCase))
                    {
                        idsWithParent.Add(linkedId);
                    }
                }
            }

            return idsWithParent;
        }

        /// <summary>
        /// Cleans a requested list of linked ids: unknown ids, duplicates and the character itself are dropped, the order is kept,
        /// and the ids are returned the way they are stored.
        /// </summary>
        public static List<string> NormalizeLinkedCharacterIds(string characterId, IEnumerable<string> requestedIds, IEnumerable<CharacterDbModel> characters)
        {
            var charactersById = characters.ToDictionary(k => k.CharacterId, StringComparer.OrdinalIgnoreCase);
            var normalizedIds = new List<string>();

            foreach (string requestedId in requestedIds ?? [])
            {
                if (string.IsNullOrWhiteSpace(requestedId)
                    || string.Equals(requestedId, characterId, StringComparison.OrdinalIgnoreCase)
                    || !charactersById.TryGetValue(requestedId, out CharacterDbModel linkedCharacter)
                    || normalizedIds.Contains(linkedCharacter.CharacterId))
                {
                    continue;
                }

                normalizedIds.Add(linkedCharacter.CharacterId);
            }

            return normalizedIds;
        }
    }
}
