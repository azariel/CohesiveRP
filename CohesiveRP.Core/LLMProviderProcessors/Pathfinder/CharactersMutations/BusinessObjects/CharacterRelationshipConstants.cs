namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects
{
    public static class CharacterRelationshipConstants
    {
        /// <summary>
        /// Number of messages after the last one a character appeared in before they are considered to have left the scene.
        /// Counted on real messages (not tracker cycles) so the result is the same however many times the post-process runs for a message.
        /// </summary>
        public const int PRESENCE_EXIT_MESSAGE_DISTANCE = 5;// TODO: make configurable

        /// <summary>
        /// Minimum number of new stable messages a present character must accumulate since their relationship window start before a relationship update is queued.
        /// The window start must still be among the hot messages when the query runs: after a cold transfer the hot messages hold 24 of the 30 allowed,
        /// minus the 5 unstable ones and a few messages of queue delay, which leaves about 15. Keep it under that.
        /// </summary>
        public const int RELATIONSHIP_UPDATE_MESSAGE_THRESHOLD = 15;// TODO: make configurable

        public const int MAX_RECENT_INTERACTIONS = 3;// TODO: make configurable
        public const int MAX_DEFINING_MOMENTS = 5;// TODO: make configurable

        /// <summary>
        /// Times a window is analyzed again when the model answered with no readable relationshipUpdates list. After that the window is kept as checked, since old messages cannot be read again.
        /// </summary>
        public const int MAX_UNREADABLE_ANSWER_RETRIES = 3;// TODO: make configurable

        /// <summary>
        /// Minimum impact (1 to 10) an interaction needs to become a defining moment.
        /// </summary>
        public const int DEFINING_MOMENT_MIN_IMPACT = 6;// TODO: make configurable

        /// <summary>
        /// A defining moment loses one point of score every time this many relationship updates of its pair went by without it being added or revised.
        /// </summary>
        public const int DEFINING_MOMENT_UPDATES_PER_SCORE_POINT = 3;// TODO: make configurable

        /// <summary>
        /// Minimum impact (1 to 10) an interaction needs to be recorded. Trivial ones would only push the real interactions out of the few recent slots.
        /// </summary>
        public const int INTERACTION_MIN_IMPACT = 3;// TODO: make configurable

        public const int MAX_INTERACTION_SUMMARY_CHARACTERS = 300;// TODO: make configurable
        public const int MAX_DEFINING_MOMENT_SUMMARY_CHARACTERS = 300;// TODO: make configurable
        public const int MAX_LATENT_MOOD_CHARACTERS = 200;// TODO: make configurable
        public const int MAX_OLDER_INTERACTIONS_SUMMARY_CHARACTERS = 800;// TODO: make configurable
    }
}
