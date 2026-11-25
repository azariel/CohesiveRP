# CohesiveRP.Core/CharacterCards

Import/export of **character cards**: a PNG image whose metadata carries the character definition, the de-facto sharing format of the roleplay community (SillyTavern, JanitorAI, Chub...). This folder only reads/writes the PNG metadata and exposes typed card objects; mapping a card to storage rows is done by the workflows `Core.WebApi/Workflows/Characters/ImportNewCharacterWorkflow`, `ImportCharacterCardWorkflow` and `ExportCharacterCardWorkflow`.

## Business goals
- Users can bring in cards from other tools (no lock-in).
- CohesiveRP-specific data (the **CharacterSheet**: attributes, skills, kinks, status...) must round-trip without loss when the user exports/re-imports a card between CohesiveRP installs.
- Exports stay readable by other tools, so every export also embeds a CCv3 (and legacy `chara`) payload.

## Formats and detection order (`Loaders/CharacterCardLoader.LoadCharacterCard(Image)`)
The image (ImageSharp) is probed in order of information richness, first match wins:
1. **CohesiveRPv1** - PNG text chunk `cohesiverp-v1` (base64 JSON): `{ character, characterSheet }` with CohesiveRP's own `Character` and `CharacterSheet` types. Lossless for our model.
2. **CCv3** (Character Card V3) - chunk `ccv3` (also accepts `chara`): `CCv3CharacterCard { spec, spec_version, data }`, where `data` includes name, description, personality, first message, alternate greetings, creator info, tags, and an optional embedded `character_book` (a lorebook, see `../Lorebooks/CLAUDE.md`), assets.
3. **Chara** - legacy/JanitorAI style: chunk `chara` with the flat V1/V2-ish card. Fields `description` / `personality` are sanitised of XML tags (`StringUtils.RemoveXmlTags`) because those cards often embed prompt-engineering tags that would pollute our own XML-tagged prompts.
Returns `null` when none match (the workflow reports an invalid card).

Writing (`TryWriteFormat`): `CohesiveRPv1CharacterCardLoader.TryWriteFormat(image, crpCard, ccv3Card)` writes `cohesiverp-v1` **plus** the CCv3 card through `CCv3CharacterCardLoader.TryWriteFormat`, which writes both `ccv3` and `chara` (duplicated on purpose: some tools only read `chara`).
Caution: the "remove the existing chunk" guards in the three `TryWriteFormat` methods use `chunk != null || chunk.HasValue || chunk.Value.Value != null`; for an image that has no such chunk yet this appears to throw inside the try and return `null`. If export fails for plain images, start there.

## Files
- `ICharacterCard`: marker interface.
- `Loaders/CCv3|Chara|CohesiveRPv1/BusinessObjects`: JSON DTOs (property names must stay exactly as in the spec; deserialization is case-sensitive for CCv3/Chara). `CCv3CharacterLorebook`/`CCv3CharacterLorebookEntry` model the embedded lorebook.
- `CharacterCardType.cs`: commented-out enum, not used.
- Namespaces are not aligned with folders: all three loaders are in `CohesiveRP.Core.CharacterCards.Loaders.CCv3`.

## How it interacts with the rest
- Import: card -> `Character` (+ `CharacterSheet` when the card is CohesiveRPv1) -> public asset folders created (`CharacterUtils.CreateCharacterAssets`) -> PNG saved as `avatar.png` -> embedded lorebook converted by `DtoConverters/LorebookDtoConverter` and linked as the character's `InherentLorebookIds` (auto-attached to every new chat with that character).
- Export: builds both a CohesiveRPv1 and a CCv3 card from storage and writes them into the character avatar image.
- A TODO exists to queue post-import LLM cleanup of description/first message (tags `characterCardDescriptionCleanup`, commented out in the enum).

## Editing guide
- Adding a format: DTOs + a `TryLoadCharacterCard(Image)` that returns `null` (never throws) for non-matching images, and register it in `CharacterCardLoader` in the right priority position (richer formats first).
- Adding a CharacterSheet field: it flows through CohesiveRPv1 automatically (same type), but also update the CCv3 mapping in the export workflow if other tools should see it.
- Please suggest updates to this file when formats change.
