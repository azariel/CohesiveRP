# Pathfinder/SkillChecksDescriptor

Small post-roll step: after the dice were rolled for the player's action, the LLM writes a **short, in-fiction description of what the player attempted and how it went** (`PlayerDescription`), shown under the player's last message in the chat UI. It is flavour for the human, not a prompt ingredient for `main`. Dice rules and the rolls themselves: `../SkillChecksInitiator/CLAUDE.md`.

## Flow
- Tag `skillChecksDescriptor` (High priority, "DURING main" queue: `Queue/DuringMainGeneration`, depends on `skillChecksInitiator`). Only queued when the chat has rolls involving the persona.
- Builder: `PromptContextSkillChecksDescriptorBuilder` (`PromptContext/Builders/Pathfinder`). Needs >= 2 hot messages, existing rolls and a persona instance. It splits the history by the last user message: the *request* is the player's latest message(s) (with macros injected), the *general context* is the preceding >= 5 messages. It then lists every roll made by the persona, **plus rolls by others where the persona is a target** (counter-roll situations), as a `<rolls>` block with results. Returns null (element skipped) when any prerequisite is missing.
- Processor (`SkillChecksDescriptorLLMQueryProcessor`): stores the raw reply into `ChatCharactersRollsDbModel.PlayerDescription`, but **only if the chat already has rolls**. No parsing or cleaning.
- Consumers: `GET ChatCharacterRolls/chats/{chatId}` returns it; the frontend `ChatRollsComponent` stores it as `latestPlayerDescription` in the shared store, and `ChatMessageComponent` renders it on the last user message. It is cleared on a new message (`ChatComponent`/`UserInputComponent`) and `SkillChecksInitiatorLLMQueryProcessor` nulls it whenever rolls are regenerated.

## Invariants and gotchas
- The description must never contradict the dice: the builder passes real results; do not let this step re-roll or alter them.
- Swipe re-injects the same rolls (see Initiator doc), so the description stays valid; deleting a message clears rolls and with them the description.
- The step is cosmetic, so failures should stay cheap: the processor re-queues on exceptions, but nothing else waits for it (`main` does not depend on this tag).
- Raw model output is stored: wrapper text or reasoning leaked by the model shows up in the UI.
