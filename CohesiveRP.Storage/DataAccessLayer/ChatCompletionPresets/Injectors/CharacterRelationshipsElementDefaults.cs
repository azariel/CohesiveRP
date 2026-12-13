using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;

namespace CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.Injectors
{
    /// <summary>
    /// Default <see cref="PromptContextFormatTag.CharacterRelationships"/> element, shared by the main preset seed and the startup insert into existing presets.
    /// </summary>
    public static class CharacterRelationshipsElementDefaults
    {
        public const string ELEMENT_NAME = "CharacterRelationships";

        public static PromptContextFormatElement Create()
        {
            return new PromptContextFormatElement
            {
                Tag = PromptContextFormatTag.CharacterRelationships,
                Name = ELEMENT_NAME,
                Enabled = true,
                Options = new PromptContextFormatElementOptions
                {
                    Format = "<character_relationships>\r\nPrivate feelings and memories of the characters, from their own point of view. They shape how each character acts and speaks toward the others. A character does not know what another character feels or remembers unless it was said or shown in the story. Let it color behavior and tone naturally, do not recite it.\r\n{{relationships}}\r\n</character_relationships>"
                }
            };
        }
    }
}
