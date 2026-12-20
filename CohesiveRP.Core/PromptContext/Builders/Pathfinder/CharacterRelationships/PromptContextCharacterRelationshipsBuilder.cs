using System.Text;
using CohesiveRP.Common.BusinessObjects;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Utils;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Messages;
using CohesiveRP.Storage.DataAccessLayer.Messages.Hot;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheets.BusinessObjects;

namespace CohesiveRP.Core.PromptContext.Builders.Pathfinder.CharacterRelationships
{
    /// <summary>
    /// Injects what the characters in the scene privately feel and remember about each other and about the player.
    /// The mood only shows during the first narrator replies after a character entered the scene, defining moments show for as long as the pair shares the scene.
    /// </summary>
    public class PromptContextCharacterRelationshipsBuilder : IPromptContextElementBuilder
    {
        /// <summary>
        /// Number of narrator replies after the entry message during which the entry content (mood, latest interaction) is injected.
        /// </summary>
        private const int ENTRY_WINDOW_NARRATOR_REPLIES = 3;// TODO: make configurable
        private const int ENTRY_DEFINING_MOMENTS_PER_PAIR = 3;// TODO: make configurable
        private const int STEADY_DEFINING_MOMENTS_PER_PAIR = 2;// TODO: make configurable

        /// <summary>
        /// Budget of the whole element, in characters (about 4 per token).
        /// </summary>
        private const int MAX_RELATIONSHIPS_CHARACTERS = 2400;// TODO: make configurable

        private IStorageService storageService;
        private PromptContextFormatElement promptContextFormatElement;
        private ChatDbModel chatDbModel;
        private PersonaDbModel personaLinkedToChat;
        private CharacterDbModel[] charactersLinkedToChat;

        public PromptContextCharacterRelationshipsBuilder(IStorageService storageService, PromptContextFormatElement promptContextFormatElement, ChatDbModel chatDbModel, PersonaDbModel personaLinkedToChat, CharacterDbModel[] charactersLinkedToChat)
        {
            this.storageService = storageService;
            this.promptContextFormatElement = promptContextFormatElement;
            this.chatDbModel = chatDbModel;
            this.personaLinkedToChat = personaLinkedToChat;
            this.charactersLinkedToChat = charactersLinkedToChat;
        }

        /// <summary>
        /// How one owner sees one target. A null field is not injected.
        /// </summary>
        private class RelationshipView
        {
            public string OwnerName { get; set; }
            public string TargetName { get; set; }
            public string Mood { get; set; }
            public string OlderSummary { get; set; }
            public string LatestInteraction { get; set; }
            public string LatestInteractionDate { get; set; }
            public List<RelationshipDefiningMoment> DefiningMoments { get; set; } = new();
        }

        public async Task<(string, IShareableContextLink)> BuildAsync()
        {
            var link = new ShareableContextLink { LinkedBuilder = this };
            if (chatDbModel?.CharacterIds == null || chatDbModel.CharacterIds.Count <= 0)
            {
                return (null, link);
            }

            var characterSheetInstancesObj = await storageService.GetCharacterSheetsInstanceByChatIdAsync(chatDbModel.ChatId);
            List<CharacterSheetInstance> instances = characterSheetInstancesObj?.CharacterSheetInstances;
            if (instances == null || instances.Count <= 0)
            {
                return (null, link);
            }

            // Same characters, same order and same limit as the relevant characters element, so no feeling is given for a character without a sheet in the prompt
            CharacterSheetInstance[] charactersAvailableInChat = CharactersInSceneResolver.GetCharactersAvailableInChat(chatDbModel, instances);
            List<CharacterSheetInstance> inScene = await CharactersInSceneResolver.ResolveAsync(storageService, chatDbModel, charactersAvailableInChat);
            if (inScene.Count <= 0)
            {
                LogOutcome("no character is in the scene");
                return (null, link);
            }

            var hotMessages = await storageService.GetAllHotMessagesAsync(chatDbModel.ChatId);
            List<IMessageDbModel> orderedMessages = hotMessages?.Messages?.Cast<IMessageDbModel>().OrderBy(o => o.CreatedAtUtc).ToList() ?? new();
            HashSet<string> enteringInstanceIds = inScene
                .Where(w => IsInEntryWindow(w, orderedMessages))
                .Select(s => s.CharacterSheetInstanceId)
                .ToHashSet();

            List<RelationshipView> views = BuildViews(inScene, enteringInstanceIds);
            string relationships = RenderWithinBudget(views);
            if (string.IsNullOrWhiteSpace(relationships))
            {
                LogOutcome($"nothing to inject: {inScene.Count} character(s) in the scene, {enteringInstanceIds.Count} in their entry window, {inScene.Sum(s => s.RelationshipMemories?.Count ?? 0)} memories held, none eligible (the persona and the characters in the scene are the only targets, and a pair without a defining moment shows only during the entry window)");
                return (null, link);
            }

            LogOutcome($"injected {views.Count} view(s), {relationships.Length} characters: {string.Join(", ", views.Select(s => $"{s.OwnerName} about {s.TargetName}"))}");

            string format = promptContextFormatElement?.Options?.Format;
            string formatted = !string.IsNullOrWhiteSpace(format) && format.Contains("{{relationships}}")
                ? format.Replace("{{relationships}}", relationships)
                : relationships;

            return ($"{formatted.InjectMacros(personaLinkedToChat?.Name, charactersLinkedToChat?.FirstOrDefault()?.Name)}{Environment.NewLine}{Environment.NewLine}", link);
        }

        private void LogOutcome(string outcome)
        {
            LoggingManager.LogToFile("6ed93d3c-f36e-497e-b99e-1dda818f739a", $"Character relationships element for chat [{chatDbModel?.ChatId}]: {outcome}.", logVerbosity: LoggingManager.LogVerbosity.Verbose);
        }

        /// <summary>
        /// Fewer than <see cref="ENTRY_WINDOW_NARRATOR_REPLIES"/> narrator replies since the message the character entered the scene at.
        /// Computed from the hot messages, so a swipe gives the same result and the window ends by itself.
        /// </summary>
        private static bool IsInEntryWindow(CharacterSheetInstance instance, List<IMessageDbModel> orderedMessages)
        {
            if (string.IsNullOrWhiteSpace(instance.EnteredSceneAtMessageId))
            {
                return false;
            }

            int entryIndex = orderedMessages.FindIndex(f => f.MessageId == instance.EnteredSceneAtMessageId);
            if (entryIndex < 0)
            {
                return false;
            }

            return orderedMessages.Skip(entryIndex + 1).Count(c => c.SourceType == MessageSourceType.AI) < ENTRY_WINDOW_NARRATOR_REPLIES;
        }

        /// <summary>
        /// Memories where the owner is in the scene and the target is in the scene or is the persona (always present).
        /// A pair involving a character that just entered gets the entry content, every other pair only its defining moments.
        /// </summary>
        private List<RelationshipView> BuildViews(List<CharacterSheetInstance> inScene, HashSet<string> enteringInstanceIds)
        {
            List<RelationshipView> views = new();
            foreach (CharacterSheetInstance owner in inScene)
            {
                foreach (RelationshipMemory memory in (owner.RelationshipMemories ?? new()).Where(w => w != null))
                {
                    CharacterSheetInstance targetInstance = null;
                    string targetName = null;
                    if (!string.IsNullOrWhiteSpace(memory.TargetPersonaId))
                    {
                        if (memory.TargetPersonaId != chatDbModel.PersonaId || string.IsNullOrWhiteSpace(personaLinkedToChat?.Name))
                        {
                            continue;
                        }

                        targetName = personaLinkedToChat.Name.Trim();
                    } else
                    {
                        targetInstance = inScene.FirstOrDefault(f => f.CharacterId == memory.TargetCharacterId && f.CharacterSheetInstanceId != owner.CharacterSheetInstanceId);
                        if (targetInstance == null)
                        {
                            continue;
                        }

                        targetName = GetFullName(targetInstance);
                    }

                    bool isEntryPair = enteringInstanceIds.Contains(owner.CharacterSheetInstanceId) ||
                        (targetInstance != null && enteringInstanceIds.Contains(targetInstance.CharacterSheetInstanceId));

                    var view = new RelationshipView
                    {
                        OwnerName = GetFullName(owner),
                        TargetName = targetName,
                        Mood = isEntryPair && !string.IsNullOrWhiteSpace(memory.LatentMood) ? memory.LatentMood.Trim() : null,
                        OlderSummary = isEntryPair && !string.IsNullOrWhiteSpace(memory.OlderInteractionsSummary) ? memory.OlderInteractionsSummary.Trim() : null,
                        LatestInteraction = isEntryPair ? memory.RecentInteractions?.LastOrDefault()?.Summary?.Trim() : null,
                        LatestInteractionDate = isEntryPair ? memory.RecentInteractions?.LastOrDefault()?.InRoleplayDateTime : null,
                        DefiningMoments = (memory.DefiningMoments ?? new())
                            .Where(w => w != null && !string.IsNullOrWhiteSpace(w.Summary))
                            .OrderByDescending(CharacterRelationshipMerger.GetDefiningMomentScore)
                            .Take(isEntryPair ? ENTRY_DEFINING_MOMENTS_PER_PAIR : STEADY_DEFINING_MOMENTS_PER_PAIR)
                            .ToList(),
                    };

                    if (!string.IsNullOrWhiteSpace(view.OwnerName) && (view.Mood != null || view.OlderSummary != null || !string.IsNullOrWhiteSpace(view.LatestInteraction) || view.DefiningMoments.Count > 0))
                    {
                        views.Add(view);
                    }
                }
            }

            return views;
        }

        /// <summary>
        /// Trims until the element fits its budget: older summaries first, then moods, then latest interactions, then defining moments from the lowest score up.
        /// </summary>
        private static string RenderWithinBudget(List<RelationshipView> views)
        {
            string rendered = Render(views);
            if (rendered.Length <= MAX_RELATIONSHIPS_CHARACTERS)
            {
                return rendered;
            }

            foreach (var view in views)
            {
                view.OlderSummary = null;
            }

            rendered = Render(views);
            if (rendered.Length <= MAX_RELATIONSHIPS_CHARACTERS)
            {
                return rendered;
            }

            foreach (var view in views)
            {
                view.Mood = null;
            }

            rendered = Render(views);
            if (rendered.Length <= MAX_RELATIONSHIPS_CHARACTERS)
            {
                return rendered;
            }

            foreach (var view in views)
            {
                view.LatestInteraction = null;
            }

            rendered = Render(views);
            while (rendered.Length > MAX_RELATIONSHIPS_CHARACTERS)
            {
                // Each list is ordered by score, so its last moment is its weakest
                var weakestOwner = views
                    .Where(w => w.DefiningMoments.Count > 0)
                    .OrderBy(o => CharacterRelationshipMerger.GetDefiningMomentScore(o.DefiningMoments.Last()))
                    .FirstOrDefault();

                if (weakestOwner == null)
                {
                    break;
                }

                weakestOwner.DefiningMoments.RemoveAt(weakestOwner.DefiningMoments.Count - 1);
                rendered = Render(views);
            }

            return rendered;
        }

        private static string Render(List<RelationshipView> views)
        {
            StringBuilder str = new();
            foreach (var view in views)
            {
                if (view.Mood == null && view.OlderSummary == null && string.IsNullOrWhiteSpace(view.LatestInteraction) && view.DefiningMoments.Count <= 0)
                {
                    continue;
                }

                string tag = $"{view.OwnerName.Replace(' ', '_')}_feelings_about_{view.TargetName.Replace(' ', '_')}";
                str.AppendLine($"  <{tag}>");

                if (view.Mood != null)
                {
                    str.AppendLine($"    <current_mood>{view.Mood}</current_mood>");
                }

                if (view.OlderSummary != null)
                {
                    str.AppendLine($"    <earlier_history>{view.OlderSummary}</earlier_history>");
                }

                // The story date lets the narrator tell how long ago it was, by comparing it with the current story date
                if (!string.IsNullOrWhiteSpace(view.LatestInteraction))
                {
                    string at = string.IsNullOrWhiteSpace(view.LatestInteractionDate) ? "" : $" at=\"{view.LatestInteractionDate.Trim().Replace('"', '\'')}\"";
                    str.AppendLine($"    <latest_interaction{at}>{view.LatestInteraction}</latest_interaction>");
                }

                // A moment that repeats the latest interaction (an impactful interaction becomes a moment with the same text) is shown once
                var momentsToShow = view.DefiningMoments
                    .Where(w => string.IsNullOrWhiteSpace(view.LatestInteraction) || !string.Equals(w.Summary?.Trim(), view.LatestInteraction, StringComparison.Ordinal))
                    .ToList();
                if (momentsToShow.Count > 0)
                {
                    str.AppendLine("    <defining_moments>");
                    foreach (var moment in momentsToShow)
                    {
                        string date = string.IsNullOrWhiteSpace(moment.InRoleplayDateTime) ? "" : $"({moment.InRoleplayDateTime.Trim()}) ";
                        str.AppendLine($"      - {date}{moment.Summary}");
                    }

                    str.AppendLine("    </defining_moments>");
                }

                str.AppendLine($"  </{tag}>");
            }

            return str.ToString().TrimEnd();
        }

        private static string GetFullName(CharacterSheetInstance instance)
        {
            string firstName = instance.CharacterSheet?.FirstName?.Trim();
            string lastName = instance.CharacterSheet?.LastName?.Trim();
            return string.IsNullOrWhiteSpace(lastName) ? firstName : $"{firstName} {lastName}";
        }
    }
}
