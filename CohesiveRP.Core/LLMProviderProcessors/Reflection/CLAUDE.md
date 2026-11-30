# Reflection (dormant feature)

An optional pre-reply "think about the scene" step. `ReflectionLLMQueryProcessor` stores the model's free-text reflection in `ReflectionDbModel` (one row per chat, replaced each run); `PromptContext/Builders/Reflections/ReflectionsBuilder` injects it where a preset lists the `Reflections` element; preset type `Reflection` and tag `reflection` are wired in `LLMProviderQueryerFactory` and `PromptContextBuilderFactory`.

## Current status
- **Not queued**: `AddReflectionBackgroundQueryAsync` exists in `Queue/BeforeMainGeneration` but its call in `QueueAll` is commented out. Nothing creates `reflection` queries.
- The *dependencies* around it are already prepared: `main`'s dependency list includes `reflection` ("before, if configured"), `narrativeArchitecture`, summaries and dynamic-character steps list it too. If it is ever re-enabled the ordering is correct as long as the queued row depends on `skillChecksInitiator`, `narrativeDirection`, `sceneTracker` and `relevantSummaries` (as the unused method does) so the reflection sees their output.
- Storage cleanup on chat delete exists via the shared per-chat cascade; DAL: `Storage/DataAccessLayer/Reflections`.

## If you revive it
1. Re-enable the queue call and add a gate (settings toggle like `EnableRelevantSummariesFeature`).
2. Add `Reflections` to the main preset(s) and a default reflection preset injector if missing.
3. Decide freshness: today a stored reflection is never expired, so a stale one would be injected if later runs fail.
4. Add the swipe behaviour (swipe does not re-queue before-main steps).
