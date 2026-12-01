# LLMProviderProcessors/Cohesion

The **post-generation quality pipeline**: validate and repair the last AI message after it is generated, so it matches prose rules and character personalities. All edits are surgical (sentence-level) with hard guard rails; nothing is ever freely rewritten. Related: `../../PromptContext/Builders/Cohesion/CLAUDE.md`, `docs/TURN-LIFECYCLE.md` (where this sits in a turn).

## Pipeline (enabled vs dormant)
```
Enabled:       main ─▶ proseValidator ─(applies safe fixes directly)
Dormant:                 └─▶ proseEditor ─▶ styleValidator ─▶ styleEditor
```
- **`ProseValidatorLLMQueryProcessor`** (`proseValidator`): strict-schema output `ProseValidationResult { recommendations: string[] }`, one instruction per sentence, referencing stable sentence IDs (`S1`, `S2`, ...) that the prompt builder assigns. The validator's recommendations are **applied directly** (not sent to a separate editor) through `BusinessObjects/ProseMutationApplier`. No recommendations = the prose is accepted as is. A `ProseCohesion` row per chat stores the latest validation result (for inspection and future chaining).
- **`ProseEditionLLMQueryProcessor`** (`proseEdition`): applies a `FindReplaceResultDto` (find/replace pairs) to the last AI message. Queue method exists in `Queue/AfterMainGeneration/LLMProviderProcessorQueuerAfterMainGeneration` but is not called from `QueueAll` (dormant).
- **`StyleValidatorLLMQueryProcessor`** (`styleValidator`): validates writing style, stores recommendations in a `StyleCohesion` row per chat, queues `styleEdition`. Queue method exists but is not called (dormant).
- **`StyleEditionLLMQueryProcessor`** (`styleEdition`): applies a `FindReplaceResultDto` for style fixes. Queue method exists but is not called (dormant).
- **`CharactersCohesionEnforcementLLMQueryProcessor`** (`charactersCohesionEnforcement`): validates the last AI message against character personalities, stores a JSON report in a `CharactersCohesionEnforcement` row per chat that `PromptContext/.../CharactersCohesionEnforcerBuilder` injects into the next main prompt so characters keep acting in character.

## Sentence ids and locking (shared by prose validators)
Messages are split into sentences with stable IDs by `Common/Utils/SentenceSplitter` (`SplitIntoIdSentences`). The validator prompt contains the sentences with these IDs so the model can reference them. `IsLocked` sentences (dialogue, `IsLockedDialogue = true` in settings) are never edited. The sentence ids in the validator's output must match those in the prompt.

## The safe-edit guard rails (`ProseMutationApplier`)
Only `DELETE`, `TRIM` and `REPLACE` instructions are accepted. Each instruction must reference a valid sentence id. Locked sentences are skipped. A sentence can be edited only once. The applier rejects a whole batch if any rule is broken:
- At most `MAX_NON_PLANNING_LEAK_EDITS` (8) non-"planning-leak" edits (planning sentences, those starting with "I need to..." or "I'll...", get looser rules).
- A `REPLACE` cannot add words, introduce quotes/line breaks, or make the sentence longer.
- A `DELETE` cannot orphan a paragraph-initial sentence that starts with a pronoun (e.g. "She nodded.").
- A `TRIM` cannot reduce a sentence to fewer than 3 words.
- The applier detects repeat sentences (a deleted sentence's text reappears later) and rejects.
- The result must be at least `MIN_EDITED_LENGTH_RATIO` (50%) of the original length; otherwise the whole edit is dropped.
All edits are logged.

## Queuing and dependencies
Queued from `Queue/AfterMainGeneration/LLMProviderProcessorQueuerAfterMainGeneration.QueueAll`: `proseValidator` (Highest priority, depends on `main`), then `proseGuardian` (High, depends on main + all validators/editors, so it blocks the next `main`, not the current one). The dormant editors/validators depend on main + validators + editors. `proseGuardian` is the last pipeline step before the turn is considered done; it queues `narrativeArchitecture` via `QueueProcessorsOnAfterPostGeneration`.

## Storage rows
Each validator/editor stores its latest result in a per-chat row (`ProseCohesion`, `StyleCohesion`, `CharactersCohesionEnforcement`). These rows are updated, not appended. The `CharactersCohesionEnforcement` row is read by the main prompt builder; the other rows are for inspection and future chaining.

## Known issues
1. `ProseValidator` stores its recommendations in `ProseCohesion` but does not actually chain to `ProseEditor` (`ProseEditor` is dormant). The apply-directly approach works but the dormant chain suggests the original design intended a separate editor step.
2. A dormant chain (proseValidator -> proseEditor -> styleValidator -> styleEditor) exists but is wired only through proseValidator; proseValidator does not chain to the others.
3. `CharactersAdherenceEnforcement` was a dead processor (never queued, identical to `CharactersCohesionEnforcement`); it has been removed.
4. The dormant editors and validators use their own queue methods in `Queue/AfterMainGeneration`, not the queuer's `QueueAll`, so re-enabling them requires wiring through `QueueAll` or the proseValidator.
5. The safe-edit rules are duplicated in `ProseEdition`, `StyleEdition` and `ProseMutationApplier` (slightly different logic); changing one requires changing the others.