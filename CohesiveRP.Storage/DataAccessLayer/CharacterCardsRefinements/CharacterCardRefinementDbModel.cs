using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;
using CohesiveRP.Storage.JsonConverters;
using CohesiveRP.Storage.Sqlite;

namespace CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements
{
    /// <summary>
    /// Represents the structure of queries made to refine an existing character card.
    /// </summary>
    [Table("CharacterCardRefinementQueries")]
    public class CharacterCardRefinementDbModel : CohesiveRPSqliteBaseTable
    {
        // ********************************************************************
        //                            Properties
        // ********************************************************************
        [Required]
        [MaxLength(32)]
        [Key]
        public string CharacterCardRefinementQueryId { get; set; }

        [Required]
        [MaxLength(32)]// FK
        public string CharacterId { get; set; }

        [Required]
        [MaxLength(64)]
        public CharacterCardRefinementStatus Status { get; set; }

        [MaxLength(512)]
        [JsonValueConverter]
        public List<string> Tags { get; set; }

        [MaxLength(512)]
        [JsonValueConverter]
        public List<string> DependenciesTags { get; set; }

        [MaxLength(4096)]
        public string Metadata { get; set; }
    }
}
