namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects
{
    /// <summary>
    /// LinkedId of a relationship update background query. One query tracks the relationships of one character.
    /// </summary>
    public class CharacterRelationshipUpdateLinks
    {
        public string CharacterSheetInstanceId { get; set; }

        /// <summary>
        /// First message of the window, fixed when the query is queued so a later presence change cannot move it.
        /// Empty on queries queued without a fixed window, which then compute it when they run.
        /// </summary>
        public string WindowStartMessageId { get; set; }

        /// <summary>
        /// Last message of the window (included), fixed when the query is queued.
        /// </summary>
        public string WindowEndMessageId { get; set; }
    }
}
