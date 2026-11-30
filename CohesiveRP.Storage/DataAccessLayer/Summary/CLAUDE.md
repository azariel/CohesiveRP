# Storage / Summary (storage side of the summary pyramid)

One `Summaries` row per chat holding the whole pyramid as JSON lists. **Behaviour** (when summaries are made, merged, overridden, and the known bugs) lives in `../../../CohesiveRP.Core/LLMProviderProcessors/Summary/CLAUDE.md`; this file is only what the persistence layer guarantees. Parent: `../CLAUDE.md`.

## Shape
- `SummaryDbModel`: `ChatId`, five lists `ShortTermSummaries`, `MediumTermSummaries`, `LongTermSummaries`, `ExtraTermSummaries`, `OverflowTermSummaries` (JSON), plus `RelevantSummaryInformationFromMostRecentStoryContext` (the "relevant summaries" override blob that replaces tier text in prompts when present).
- `SummaryEntryDbModel`: `SummaryEntryId`, `MessageIdTracker` (anchor message the entry was made up to; may dangle once the message goes cold, see `../Messages/CLAUDE.md`), `Content`, `CreatedAtUtc`.

## DAL contract
- `Add{Short,Medium,Long,Extra,Overflow}TermSummaryAsync` all route to one private add that appends to the right list (creating the row if needed).
- `Delete*TermSummariesEntriesAsync(chatId, ids[])` removes entries by id from **one tier**, selected by a `BackgroundQuerySystemTags` switch (the tags double as tier names; an unsupported tag returns false).
- `UpdateSummaryAsync(dbModel)` rewrites the row (used for the relevant-summaries blob and wholesale edits). `DeleteSummaryFromChatIdAsync` removes the row with the chat.
- Fail-soft: null/false plus a logged GUID.

## Invariants / gotchas
1. **Merging tiers is add-then-delete across two calls**, not a transaction. A crash between them leaves both the new merged entry and its sources; processors must tolerate duplicates (see behaviour doc).
2. Whole-row JSON rewrite: concurrent summary processors for different tiers on the same chat can overwrite each other. Dependency tags serialize them in practice; do not remove those dependencies.
3. Deleting by id only touches the named tier; ids are unique GUIDs so a wrong-tier call silently deletes nothing.
4. The tier is chosen by tag enum: adding a tier means a new list, a new tag, new switch cases here, a builder, and chat-deletion coverage.
5. Anything keyed by `ChatId` must be removed on chat deletion (Core.WebApi workflows).
