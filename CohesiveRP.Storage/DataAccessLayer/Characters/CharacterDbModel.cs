using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CohesiveRP.Storage.DataAccessLayer.Characters.BusinessObjects;
using CohesiveRP.Storage.JsonConverters;
using CohesiveRP.Storage.Sqlite;

namespace CohesiveRP.Storage.DataAccessLayer.Chats
{
    /// <summary>
    /// Represents the structure of a character within the storage.
    /// </summary>
    [Table("Characters")]
    public class CharacterDbModel : CohesiveRPSqliteBaseTable
    {
        // ********************************************************************
        //                            Properties
        // ********************************************************************
        [Required]
        [MaxLength(32)]
        [Key]
        public string CharacterId { get; set; }

        [MaxLength(256)]
        public string Name { get; set; }

        [MaxLength(256)]
        public string Creator { get; set; }

        [MaxLength(1024)]
        public string CreatorNotes { get; set; }

        [MaxLength(16384)]
        public string Description { get; set; }

        public bool IncludeDescriptionInPrompt { get; set; }

        [JsonValueConverter]
        public List<string> Tags { get; set; }

        [MaxLength(8196)]
        public string FirstMessage { get; set; }

        [MaxLength(8196)]
        public string Scenario { get; set; }

        [MaxLength(1024)]
        public string Personality { get; set; }

        [JsonValueConverter]
        public List<string> AlternateGreetings { get; set; }

        [MaxLength(512)]
        public string ConciseDescription { get; set; }// MUCH smaller description to inject into the relevant characters section

        public DateTime LastActivityAtUtc { get; set; }

        public List<string> InherentLorebookIds { get; set; }

        // Characters added to every new chat created from this one (in this order). Their own links apply too.
        [JsonValueConverter]
        public List<string> LinkedCharacterIds { get; set; }

        [JsonValueConverter]
        public CharacterImageGenerationConfiguration ImageGenerationConfiguration { get; set; }
    }
}
