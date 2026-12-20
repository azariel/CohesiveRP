using CohesiveRP.Common.Utils;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;
using CohesiveRP.Storage.DTOs;

namespace CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.Injectors
{
    internal class CharacterRelationshipUpdateCompletionPresetInjector : ICompletionPresetInjector
    {
        internal static ChatCompletionPresetsDbModel InjectPreset()
        {
            return new ChatCompletionPresetsDbModel
            {
                Name = "Default-Character-Relationship-Update-Preset",
                ChatCompletionPresetId = StorageConstants.DEFAULT_CHARACTER_RELATIONSHIP_UPDATE_COMPLETION_PRESET,
                CreatedAtUtc = DateTime.UtcNow,
                Format = new GlobalPromptContextFormat()
                {
                    MaxTokensToGenerate = 2048,
                    JsonSchemaName = "character_relationship_update",
                    JsonSchemaDocument = StrictJsonSchemaGenerator.Generate<CharacterRelationshipUpdateLLMResponse>(),
                    OrderedElementsWithinTheGlobalPromptContext = new List<PromptContextFormatElement>
                        {
                            new PromptContextFormatElement
                            {
                                Tag = PromptContextFormatTag.Directive,
                                Name = "Directive - Task",
                                Enabled = true,
                                Options = new PromptContextFormatElementOptions
                                {
                                    Format = "Role:Character Relationship Analyst\r\n\r\n<task>\r\nStop the roleplay. You are a novels and roleplay analyst tasked with maintaining how ONE character remembers and feels about each of the other characters and about the player ({{user}}). You are given the character you are tracking in <character_to_check>, the people they can have a relationship with in <targets>, that character's CURRENT relationship memories in <character_current_relationships>, and the messages of the roleplay since they were last checked. Your job is to determine what changed and output ONLY the difference, to keep your reply as short as possible.\r\n\r\n<perspective>\r\nEverything you record is from the point of view of the tracked character, but you write it in the third person, using the names of the people involved (never \"I\", \"me\" or \"my\"). Only record what this character saw, heard, did or could reasonably infer. Never use something this character could not know (another person's private thoughts, a scene they were not part of). Messages that do not involve the tracked character and a target are not interactions. In the messages, \"User\" is the player ({{user}}) and \"AI\" is the narration of the other characters and the world. Ignore out-of-character notes such as [ooc: ...], they are not events of the story.\r\n</perspective>\r\n\r\n<memory_structure>\r\nFor each target, the memory is made of:\r\n- recentInteractions: the last interactions, oldest first. At most 3 are kept.\r\n- olderInteractionsSummary: a short summary of the interactions that came before the recent ones.\r\n- latentMood: how the tracked character will feel and act the next time they meet that target. It only changes when something in the messages should change it (an argument, a favor, a betrayal, an apology, growing trust...), according to the personality of the tracked character.\r\n- definingMoments: up to 5 events that shaped the relationship the most, each with an id and an impact from 1 to 10. They can change as the story goes on: a betrayal can be forgiven, a promise can be broken, a first impression can be proven wrong. You never create a defining moment yourself: a new interaction with an impact of 6 or more becomes one automatically.\r\n</memory_structure>\r\n\r\n<impact_scale>\r\n1-2: trivial (a greeting, walking past someone), it is not kept. 3: small talk or routine. 4-5: a notable exchange. 6-7: something the character will remember for a long time (a confession, a fight, a rescue, a secret shared). 8-10: a life-changing moment (a betrayal, a kiss, a death, a vow).\r\n</impact_scale>\r\n</task>\r\n",
                                }
                            },
                            new PromptContextFormatElement
                            {
                                Tag = PromptContextFormatTag.Directive,
                                Name = "Directive - Format",
                                Enabled = true,
                                Options = new PromptContextFormatElementOptions
                                {
                                    Format = "<format>\r\n{\r\n  \"relationshipUpdates\": [\r\n    {\r\n      \"targetName\": value,\r\n      \"newInteraction\": { \"summary\": value, \"impact\": value },\r\n      \"latentMood\": value,\r\n      \"olderInteractionsSummary\": value,\r\n      \"definingMomentRevisions\": [ { \"definingMomentId\": value, \"summary\": value, \"impact\": value } ]\r\n    }\r\n  ]\r\n}\r\n</format>\r\n\r\n<fieldsDescription>\r\n  \"relationshipUpdates\": Only include targets from <targets> for which something changed. If nothing changed for a target, omit it. If nothing changed at all, return an empty array.\r\n  \"targetName\": The name of the target, exactly as given in <targets>.\r\n  \"newInteraction\": Include it only when the tracked character and the target really interacted in the messages: they spoke to each other or acted toward each other. Being mentioned, talked about or standing in the same place is not an interaction. \"summary\" is at most two short sentences (under 250 characters) from the tracked character's point of view, in the third person, with concrete facts (who did or said what to whom, and how it ended). When a lot happened, keep only what the character will remember: the turning points, promises and how it ended, never a play-by-play. For example: \"Mara argued with Kalie over the stolen map and was accused in front of the crew; it ended in a cold truce.\" \"impact\" follows the impact_scale. Several exchanges between the same two people in these messages are ONE interaction.\r\n  \"latentMood\": Include it only when the mood the tracked character will have the next time they meet the target must change. Keep it to one short sentence about feelings and attitude, in the third person, for example \"still angry about the broken promise and cold at first\".\r\n  \"olderInteractionsSummary\": Include it only when you add a newInteraction while the target already has 3 recent interactions. The oldest recent interaction is then moved into the older summary: write the full new olderInteractionsSummary merging the existing one with that oldest interaction, in a few short sentences.\r\n  \"definingMomentRevisions\": Include it only when the target already has defining moments in the current memories AND the messages change how one of them should be understood. If the target has no defining moments, omit this field. \"definingMomentId\" is copied exactly from the current memories (for example \"dm1\"), never invented. Provide a rewritten \"summary\" and/or a new \"impact\". Never revise a moment the messages did not touch.\r\n</fieldsDescription>\r\n",
                                }
                            },
                            new PromptContextFormatElement
                            {
                                Tag = PromptContextFormatTag.CharacterRelationshipUpdateInstructions,
                                Name = "CharacterRelationshipUpdateInstructions",
                                Enabled = true,
                                Options = new PromptContextFormatElementOptions
                                {
                                    Format = "<character_to_check>\r\n{{character_to_check}}\r\n</character_to_check>\r\n\r\n<targets>\r\n{{targets}}\r\n</targets>\r\n\r\n<messages_since_last_relationship_check>\r\n{{messages_since_last_relationship_check}}\r\n</messages_since_last_relationship_check>\r\n\r\n<current_story_datetime>\r\n{{current_story_datetime}}\r\n</current_story_datetime>\r\n\r\n<character_current_relationships>\r\n{{character_current_relationships}}\r\n</character_current_relationships>\r\n",
                                }
                            },
                            new PromptContextFormatElement
                            {
                                Tag = PromptContextFormatTag.BehavioralInstructions,
                                Name = "BehavioralInstructions",
                                Enabled = true,
                                Options = new PromptContextFormatElementOptions
                                {
                                    Format = "<behavioral_instruction>\r\nHow do you respond?\r\nThink about it first. Before writing anything, re-read <character_to_check> and <targets>: you only report on the relationships between that character and those targets.\r\nCompare the current memories against what happened in the messages. Only report genuine changes that the messages prove; do not invent interactions, feelings or moments.\r\nDo not repeat something already present in the current memories.\r\nDo not record what the tracked character could not witness.\r\nCheck who each action was directed at before attributing it to a target.\r\nA target's summary only covers what happened between the tracked character and that target, leave out what involved other people.\r\nKeep every summary short: two sentences at most, under 250 characters.\r\nBefore finalizing your response, double-check every \"targetName\" against <targets> and delete any entry that is not on that list.\r\n\r\nYour response must ONLY contain the resulting JSON.\r\n</behavioral_instruction>\r\n",
                                }
                            }
                        },
                }
            };
        }
    }
}
