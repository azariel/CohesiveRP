using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Utils;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Messages;
using CohesiveRP.Storage.DataAccessLayer.Messages.Hot;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheets.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.SceneTracker.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Settings;

namespace CohesiveRP.Core.PromptContext.Builders.Pathfinder.CharactersMutations
{
    /// <summary>
    /// Builds the prompt of the relationship update of ONE character: its current memories of each target and the messages since its last check.
    /// </summary>
    public class PromptContextCharacterRelationshipUpdateBuilder : IPromptContextElementBuilder
    {
        private IStorageService storageService;
        private PromptContextFormatElement promptContextFormatElement;
        private ChatDbModel chatDbModel;
        private string linkedId;
        private PersonaDbModel personaLinkedToChat;
        private CharacterDbModel[] charactersLinkedToChat;

        public PromptContextCharacterRelationshipUpdateBuilder(IStorageService storageService, PromptContextFormatElement promptContextFormatElement, ChatDbModel chatDbModel, string linkedId, PersonaDbModel personaLinkedToChat, CharacterDbModel[] charactersLinkedToChat)
        {
            this.storageService = storageService;
            this.promptContextFormatElement = promptContextFormatElement;
            this.chatDbModel = chatDbModel;
            this.linkedId = linkedId;
            this.personaLinkedToChat = personaLinkedToChat;
            this.charactersLinkedToChat = charactersLinkedToChat;
        }

        private class TargetMemorySnapshot
        {
            public string TargetName { get; set; }
            public List<InteractionSnapshot> RecentInteractions { get; set; }
            public string OlderInteractionsSummary { get; set; }
            public string LatentMood { get; set; }
            public List<DefiningMomentSnapshot> DefiningMoments { get; set; }
        }

        private class InteractionSnapshot
        {
            public string Summary { get; set; }
            public string InRoleplayDateTime { get; set; }
        }

        private class DefiningMomentSnapshot
        {
            public string DefiningMomentId { get; set; }
            public string Summary { get; set; }
            public int Impact { get; set; }
        }

        public async Task<(string, IShareableContextLink)> BuildAsync()
        {
            if (chatDbModel == null || string.IsNullOrWhiteSpace(linkedId))
            {
                return (null, new ShareableContextLink { LinkedBuilder = this });
            }

            CharacterRelationshipUpdateLinks links = JsonCommonSerializer.DeserializeFromString<CharacterRelationshipUpdateLinks>(linkedId);
            if (string.IsNullOrWhiteSpace(links?.CharacterSheetInstanceId))
            {
                return (null, new ShareableContextLink { LinkedBuilder = this });
            }

            var characterSheetInstancesObj = await storageService.GetCharacterSheetsInstanceByChatIdAsync(chatDbModel.ChatId);
            List<CharacterSheetInstance> instances = characterSheetInstancesObj?.CharacterSheetInstances;
            CharacterSheetInstance owner = instances?.FirstOrDefault(f => f.CharacterSheetInstanceId == links.CharacterSheetInstanceId && f.CharacterSheet != null && !string.IsNullOrWhiteSpace(f.CharacterId));
            if (owner == null)
            {
                return (null, new ShareableContextLink { LinkedBuilder = this });
            }

            // Candidate targets, filtered once the window is known
            List<CharacterSheetInstance> otherInstances = instances
                .Where(w => w.CharacterSheetInstanceId != owner.CharacterSheetInstanceId && w.CharacterSheet != null && !string.IsNullOrWhiteSpace(w.CharacterId))
                .ToList();

            HotMessagesDbModel hotMessagesDbModel = await storageService.GetAllHotMessagesAsync(chatDbModel.ChatId);
            List<IMessageDbModel> orderedMessages = hotMessagesDbModel?.Messages?
                .Cast<IMessageDbModel>()
                .OrderBy(o => o.CreatedAtUtc)
                .ToList() ?? new();

            int ResolveIndex(string messageId) => string.IsNullOrWhiteSpace(messageId) ? -1 : orderedMessages.FindIndex(f => f.MessageId == messageId);

            GlobalSettingsDbModel globalSettings = await storageService.GetGlobalSettingsAsync();
            int maxWindowMessages = CharacterRelationshipWindow.GetMaxWindowMessages(globalSettings?.Summary?.HotMessagesAmountLimit ?? 30);

            int startIndex;
            int windowCount;

            if (!string.IsNullOrWhiteSpace(links.WindowStartMessageId) && !string.IsNullOrWhiteSpace(links.WindowEndMessageId))
            {
                // Window fixed when the query was queued
                int endIndex = ResolveIndex(links.WindowEndMessageId);
                int fixedStartIndex = ResolveIndex(links.WindowStartMessageId);
                if (fixedStartIndex < 0)
                {
                    LoggingManager.LogToFile("a41c7e95-3d02-4b68-9f1a-e6d85b2c0734", $"Relationship update of character instance [{owner.CharacterSheetInstanceId}]: the first message of its window [{links.WindowStartMessageId}] is no longer among the hot messages. Messages in between were skipped.");
                }

                // An end that is gone (deleted message, or moved to the cold messages) leaves nothing to analyze, the next cycle derives a new window
                startIndex = Math.Max(0, fixedStartIndex);
                windowCount = endIndex < 0 ? 0 : Math.Clamp(endIndex + 1 - startIndex, 0, maxWindowMessages);
            }
            else
            {
                // Queued without a fixed window
                if (!string.IsNullOrWhiteSpace(owner.LastRelationshipCheckMessageId) && ResolveIndex(owner.LastRelationshipCheckMessageId) < 0 && ResolveIndex(owner.EnteredSceneAtMessageId) < 0)
                {
                    LoggingManager.LogToFile("a41c7e95-3d02-4b68-9f1a-e6d85b2c0734", $"Relationship update of character instance [{owner.CharacterSheetInstanceId}]: the last checked message [{owner.LastRelationshipCheckMessageId}] is no longer among the hot messages. Messages in between were skipped.");
                }

                startIndex = CharacterRelationshipWindow.GetStartIndex(owner, ResolveIndex);
                windowCount = Math.Clamp(CharacterRelationshipWindow.GetEndIndexExclusive(owner, orderedMessages.Count, ResolveIndex) - startIndex, 0, maxWindowMessages);
            }

            List<IMessageDbModel> messagesInWindow = orderedMessages.Skip(startIndex).Take(windowCount).ToList();
            if (messagesInWindow.Count <= 0)
            {
                return (null, new ShareableContextLink { LinkedBuilder = this });
            }

            // Targets: the player, the characters in the scene, and those who left it during the window (they left together with the owner, for example)
            List<CharacterRelationshipUpdateTargetValue> targets = otherInstances
                .Where(w => w.IsPresentInScene || ResolveIndex(w.LastSeenInSceneMessageId) >= startIndex)
                .Select(s => new CharacterRelationshipUpdateTargetValue { Name = GetCharacterFullName(s.CharacterSheet.FirstName, s.CharacterSheet.LastName), TargetCharacterId = s.CharacterId })
                .Where(w => !string.IsNullOrWhiteSpace(w.Name))
                .ToList();

            if (!string.IsNullOrWhiteSpace(personaLinkedToChat?.Name) && !string.IsNullOrWhiteSpace(chatDbModel.PersonaId))
            {
                targets.Add(new CharacterRelationshipUpdateTargetValue { Name = personaLinkedToChat.Name, TargetPersonaId = chatDbModel.PersonaId });
            }

            if (targets.Count <= 0)
            {
                return (null, new ShareableContextLink { LinkedBuilder = this });
            }

            string messagesContent = "";
            foreach (var message in messagesInWindow)
            {
                messagesContent += $"<message_from_{message.SourceType}>{message.Content}</message>{Environment.NewLine}";
            }
            messagesContent = messagesContent.Trim().TrimEnd(Environment.NewLine.ToCharArray());

            var sceneTracker = await storageService.GetSceneTrackerAsync(chatDbModel.ChatId);
            string currentStoryDateTime = null;
            if (sceneTracker != null && !string.IsNullOrWhiteSpace(sceneTracker.Content))
            {
                var basicInfo = JsonCommonSerializer.DeserializeFromString<BasicInformationSceneTracker>(sceneTracker.Content);
                if (!string.IsNullOrWhiteSpace(basicInfo?.CurrentDateTime))
                {
                    currentStoryDateTime = basicInfo.CurrentDateTime;
                }
            }

            // Date stored with what this run records: the story date of the last message analyzed, not the current one (the story may have moved on since,
            // and a character who came back days later has an older stay analyzed now)
            DateTime? lastMessageStoryDate = messagesInWindow.Last().InRoleplayDateTime;
            string interactionDateTime = lastMessageStoryDate.HasValue ? lastMessageStoryDate.Value.ToString("d MMMM yyyy HH:mm", CultureInfo.InvariantCulture) : currentStoryDateTime;

            // Snapshot of the memories of the owner, with the ids the model needs to revise a defining moment.
            // The ids are short (dm1, dm2...) because small models copy long GUIDs badly, the processor maps them back.
            Dictionary<string, string> definingMomentIds = new(StringComparer.OrdinalIgnoreCase);
            var snapshots = targets.Select(target =>
            {
                RelationshipMemory memory = owner.RelationshipMemories?.FirstOrDefault(f =>
                    (!string.IsNullOrWhiteSpace(target.TargetCharacterId) && f.TargetCharacterId == target.TargetCharacterId) ||
                    (!string.IsNullOrWhiteSpace(target.TargetPersonaId) && f.TargetPersonaId == target.TargetPersonaId));

                return new TargetMemorySnapshot
                {
                    TargetName = target.Name,
                    RecentInteractions = memory?.RecentInteractions?.Select(s => new InteractionSnapshot { Summary = s.Summary, InRoleplayDateTime = s.InRoleplayDateTime }).ToList() ?? new(),
                    OlderInteractionsSummary = memory?.OlderInteractionsSummary,
                    LatentMood = memory?.LatentMood,
                    DefiningMoments = memory?.DefiningMoments?.Select(s =>
                    {
                        string shortId = $"dm{definingMomentIds.Count + 1}";
                        definingMomentIds[shortId] = s.DefiningMomentId;
                        return new DefiningMomentSnapshot { DefiningMomentId = shortId, Summary = s.Summary, Impact = s.Impact };
                    }).ToList() ?? new(),
                };
            }).ToArray();

            string currentRelationshipsJson = JsonSerializer.Serialize(snapshots, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
            string targetsList = string.Join(Environment.NewLine, targets.Select(s => $"- {s.Name}"));
            string ownerName = GetCharacterFullName(owner.CharacterSheet.FirstName, owner.CharacterSheet.LastName);

            string formatted = promptContextFormatElement?.Options?.Format?
                .Replace("{{character_to_check}}", ownerName)
                .Replace("{{targets}}", targetsList)
                .Replace("{{messages_since_last_relationship_check}}", messagesContent)
                .Replace("{{current_story_datetime}}", currentStoryDateTime ?? "Unknown")
                .Replace("{{character_current_relationships}}", currentRelationshipsJson);

            return ($"{formatted?.InjectMacros(personaLinkedToChat?.Name, charactersLinkedToChat?.FirstOrDefault()?.Name)}{Environment.NewLine}{Environment.NewLine}",
                new ShareableContextLink
                {
                    LinkedBuilder = this,
                    Value = new CharacterRelationshipUpdateShareableLinkValue
                    {
                        CharacterSheetInstanceId = owner.CharacterSheetInstanceId,
                        LastIncludedMessageId = messagesInWindow.Last().MessageId,
                        InRoleplayDateTime = interactionDateTime,
                        Targets = targets,
                        DefiningMomentIds = definingMomentIds,
                    }
                });
        }

        private static string GetCharacterFullName(string firstName, string lastName)
        {
            string name = firstName?.Trim();
            if (!string.IsNullOrWhiteSpace(lastName))
            {
                name = $"{firstName} {lastName}".Trim();
            }
            return name;
        }
    }
}
