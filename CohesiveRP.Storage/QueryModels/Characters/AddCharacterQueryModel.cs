using CohesiveRP.Storage.DataAccessLayer.Characters.BusinessObjects;

namespace CohesiveRP.Storage.QueryModels.Chat
{
    public record AddCharacterQueryModel
    {
        public string Name { get; set; }
        public string Creator { get; set; }
        public string CreatorNotes { get; set; }
        public string Description { get; set; }
        public bool IncludeDescriptionInPrompt { get; set; }
        public string ConciseDescription { get; set; }
        public List<string> Tags { get; set; }
        public string FirstMessage { get; set; }
        public string Scenario { get; set; }
        public string Personality { get; set; }
        public List<string> AlternateGreetings { get; set; }
        public List<string> InherentLorebookIds { get; set; }
        public CharacterImageGenerationConfiguration ImageGenerationConfiguration { get; set; }
    }
}
