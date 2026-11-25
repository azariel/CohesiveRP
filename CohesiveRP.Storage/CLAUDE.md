# CohesiveRP.Storage

The persistence layer of CohesiveRP: **one local SQLite database** (`CohesiveRP-Storage.db`, created next to the executable) accessed through EF Core 10, with a Data Access Layer (DAL) per aggregate. Class library (`net10.0`, `Nullable` disabled) that references only `CohesiveRP.Common`. It is consumed by `CohesiveRP.Core` (through `Core/Services/StorageService`, the facade; see `../CohesiveRP.Core/Services/CLAUDE.md`) and by `CohesiveRP.Core.WebApi` (DI registration only). `CohesiveRP.Storage.WebApi` is an unused stub host (controller commented out); it is not part of the solution flow.

```
Core.WebApi (workflows)  ->  Core (StorageService facade, processors, prompt builders)
                                         |
                                  CohesiveRP.Storage  --EF Core/SQLite-->  CohesiveRP-Storage.db
                                         |
                                  CohesiveRP.Common (logging, serialization, shared enums)
```

## What is stored and why (business view)
CohesiveRP keeps a roleplay story coherent over hundreds of messages by running many small LLM steps and **persisting each step's output** so later prompts can reuse it. The tables therefore fall in groups (details in `DataAccessLayer/CLAUDE.md`):

| Group | Tables | Role |
|---|---|---|
| Content the user owns | Characters, Personas, Lorebooks, CharacterSheets, ChatCompletionPresets, GlobalSettings | Imported/edited by the user; survive chat deletion |
| A conversation | Chats, HotMessages, ColdMessages, Summaries, SceneTrackers, LorebookInstances, CharacterSheetInstances, ChatCharactersRolls | Everything keyed by `ChatId`; deleted together with the chat (cascade is done manually in Core.WebApi workflows) |
| Pipeline state | BackgroundQueries, LLMApiQueries, InteractiveUserInputQueries, IllustrationQueries | The work queue and its progress; rehydrated after restart |
| "Chat additions" produced by LLM steps | NarrativeDirections, NarrativeArchitectures, ProseGuardians, Reflections, CharactersCohesionEnforcements, ProseCohesions, StyleCohesions | Latest guidance injected into the next main prompt |

## Technical design (the parts that shape every change)
- **`Common/StorageDbContext`**: the `DbSet`s and model configuration. Adding a table = new `DbSet` here + DbModel + DAL + interface + singleton registration in `CohesiveRP.Core.WebApi/CustomServices.cs` + a method on `Core/Services/StorageService`.
- **`Sqlite/`**: `CohesiveRPSqliteDbContext` opens the file with `Cache=Shared`, WAL journal and a 5 s busy timeout (several hosted workers and HTTP requests write concurrently); `CohesiveRPSqliteBaseTable` gives every table a required `CreatedAtUtc`.
- **No migrations**: `Database.EnsureCreated()` is called by the contexts and by every DAL constructor. It only creates **missing databases/tables**; it never alters existing ones. A changed column on an existing table requires a manual schema change or deleting the DB (see "Schema evolution").
- **JSON columns instead of relations** (`JsonConverters/`): any property decorated `[JsonValueConverter]` is stored as a JSON string (collections, nested settings, character sheets, message lists...). There are **no foreign keys**; relations are plain id strings (`ChatId`, `CharacterIds`, `LorebookIds`, `PersonaId`). Consequences: no cascade, no join, no partial update of a JSON column (the whole value is rewritten), and `[MaxLength]` on a JSON property is not a reliable limit. The converter uses `System.Text.Json` with case-insensitive names; the enums inside JSON are serialised as the DTO attributes dictate (number by default, string where `JsonStringEnumConverter` is declared: keep that when editing).
- **DAL pattern**: singleton DAL + `IDbContextFactory<StorageDbContext>`; every method opens a short-lived context, catches **all** exceptions, writes `LoggingManager.LogToFile(<unique GUID>, ...)` and returns `null`/`false`. Callers (StorageService, workflows) must treat null/false as failure; nothing throws out of this layer except `StorageException` (rare). Each log line has its own GUID (generate a new one for new lines).
- **Constructors seed data**: DAL constructors run `Cleanup()` once at startup: they create default rows (default presets, default global settings) when the table is empty, and `BackgroundQueriesDal` repairs interrupted work (see its section). `StorageConstants` holds the fixed GUIDs of the default presets/providers.
- **Hot/cold messages**: a chat's recent messages live in **one JSON row** (`HotMessages`, one row per chat) for speed; old ones are moved to `ColdMessages` by thresholds from `GlobalSettings.Summary` (`HotMessagesAmountLimit`, `ColdMessagesAmountLimit`). Index of a message in the UI = `NbColdMessages` + position in hot list.
- `QueryModels/` are the *input* objects for creation (`CreateChatQueryModel`, `CreateMessageQueryModel`, `CreateBackgroundQueryQueryModel`...), `DTOs/` are the JSON shapes the LLM must answer with (skill checks, cohesion decisions, relevant summaries, character status update) plus the shared `Character` DTO, `Utils/` holds `CharacterSheetInstanceHelper` (match a sheet to a character name: first name, last name or "first last", case-insensitive).
- Two enums define the whole configuration vocabulary of the pipeline and must stay aligned: `BackgroundQuerySystemTags` (which processor runs) and `QueryModels/Chat/ChatCompletionPresetType` (which preset/provider is used). See `DataAccessLayer/ChatCompletionPresets/CLAUDE.md`.

## Rules of the road
1. **Only `Core/Services/StorageService` talks to DALs.** Do not inject DALs elsewhere.
2. All state is per chat or per user content; do not add process-level caches here (the DB is the source of truth that survives restarts; `// TODO: Cache` exists on `StorageDal`).
3. Never change the meaning of an enum's numeric value: values are persisted (and some are mirrored in the frontend). Add new members with new numbers; commented-out members keep their numbers reserved.
4. Adding a field to a JSON-stored class is safe for old rows (missing property -> default value); renaming/removing one silently drops stored data.
5. Anything that creates a per-chat row must be added to the chat-deletion workflow in `Core.WebApi/Workflows/Chats/DeleteSpecificChatWorkflow`.
6. Keep this project free of prompt/LLM logic: it stores *prompt templates* (presets) but never builds prompts.

## Schema evolution (known limitation)
- New table: automatically created on next start. New column on an existing table: **not** applied (queries then fail and are logged); add it manually or reset the DB.
- Default presets and default settings are only seeded when their table is empty (see the presets doc). Updating a default preset's text in code does not touch existing databases; users must edit the preset in the UI or the row must be replaced.
- The default `GlobalSettings` seed contains a **developer LAN inference URL, a model name and a hard-coded API bearer** (`GlobalSettingsDal`, marked `// TODO: replace this dev option`). Do not copy those into docs/logs, and replace them with a first-run setup before sharing builds.

## Folder map
| Path | Content | Doc |
|---|---|---|
| `DataAccessLayer/` | One folder per aggregate: DbModel + DAL + interface + business objects | `DataAccessLayer/CLAUDE.md` |
| `DataAccessLayer/ChatCompletionPresets/` | Prompt presets and the default preset injectors | `.../ChatCompletionPresets/CLAUDE.md` |
| `Common/` | `StorageDbContext`, `StorageException` | this file |
| `Sqlite/`, `JsonConverters/` | SQLite context setup, JSON column converter | this file |
| `QueryModels/`, `DTOs/`, `Utils/` | creation inputs, LLM answer shapes, helpers | this file |
| `StorageConstants.cs` | GUIDs of seeded presets/providers | presets doc |
| `CohesiveRPDbContext.cs` | root `DbContext` (EnsureCreated) | this file |

Please suggest updates to this file when the storage technology, DAL pattern or schema policy changes.
