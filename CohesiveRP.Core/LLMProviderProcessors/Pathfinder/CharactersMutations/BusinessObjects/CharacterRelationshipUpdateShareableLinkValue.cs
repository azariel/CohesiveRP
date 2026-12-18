namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects
{
    /// <summary>
    /// What the relationship update builder exposed to its processor, so the answer is applied against the exact prompt that was sent.
    /// </summary>
    public class CharacterRelationshipUpdateShareableLinkValue
    {
        public string CharacterSheetInstanceId { get; set; }
        public string LastIncludedMessageId { get; set; }
        public string InRoleplayDateTime { get; set; }
        public List<CharacterRelationshipUpdateTargetValue> Targets { get; set; } = new();

        /// <summary>
        /// Short ids shown to the model in the prompt (dm1, dm2...) mapped to the real defining moment ids.
        /// </summary>
        public Dictionary<string, string> DefiningMomentIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public class CharacterRelationshipUpdateTargetValue
    {
        public string Name { get; set; }
        public string TargetCharacterId { get; set; }
        public string TargetPersonaId { get; set; }
    }
}
