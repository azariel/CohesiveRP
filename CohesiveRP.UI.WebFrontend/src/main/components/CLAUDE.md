# src/main/components

All UI components, in three layers matching the screen layout drawn by `App.tsx`:

```
+--------------------------- header/ (module switcher) ---------------------------+
| main/MainLeft        |        main/MainCenter  -> modules/<feature>      | main/MainRight |
| (player avatar)      |        (one module at a time)                     | (AI avatars)   |
+-----------------------------------------------------------------------------------------+
```

| Folder | What it does | Doc |
|---|---|---|
| `header/` | Icon bar that sets the active module (chats, characters, personas, lorebooks, presets, settings) and, inside a chat, toggles the character-sheet sub-view | `header/CLAUDE.md` |
| `main/` | `MainCenterComponent` = the "router" (`activeModule.moduleName` -> module). Left/Right = big avatar columns that follow the conversation | `main/CLAUDE.md` |
| `modules/` | Every functional screen, grouped by feature | `modules/CLAUDE.md` |
| `shared/` | Reusable building blocks any screen may open or embed (modal box, pagination, item picker, character picker); no backend knowledge except the character picker's list fetch | below |

Data flow in one sentence: header/selection screens call `navigateTo`, `MainCenter` renders the module, modules talk to the backend through `utils/http`, and share only `activeModule` + the chat's messages through `src/store`. Modules never import each other except parent->child composition (e.g. chat composes message, input, scene tracker...).

Conventions: default-exported function component per file, `<Name>Component.tsx` + `<Name>Component.module.css`, `react-icons` for icons, props only for parent->child wiring; anything several screens must see goes in the store. Layout is desktop 3-column with mobile fallbacks (side columns hidden, `MobileAvatarBannerComponent` shown in the chat instead).

## shared/
- `modal/ModalComponent`: portal-based modal (overlay, title, footer slot, closes on Escape / overlay click).
- `characterChip/CharacterChipComponent`: avatar + name pill with an optional actions slot and remove button (chat details characters, character links).
- `pagination/usePagination` + `PaginationBarComponent`: client-side paging of an in-memory list; the page returns to 1 when `resetKey` changes.
- `itemPicker/ItemPickerModalComponent<T>`: generic search + paging + single/multiple selection. The caller owns the data and supplies `getId`, `getSearchText`, `renderItem`, plus optional `isItemVisible` (filter predicate) and `toolbar` (filter controls). `onConfirm(ids, items)` is called with the final selection (single: on row click; multiple: on Confirm, the draft is discarded on Cancel). Content mounts only while open, so state starts fresh each time.
- `characterPicker/CharacterPickerModalComponent`: the character flavour (rows with avatar, name, tags, short description; A-Z; "Include auto-generated" toggle off by default, a "Hide linked characters" toggle (characters with `hasLinkedParent`) and a tags filter; a selected character stays listed whatever the filters). Uses the `characters` prop when given, otherwise fetches through `main/hooks/useCharactersList` when opened. `selectedIds`, `disabledIds` and `excludeIds` (e.g. the character being edited) are props. A lorebook picker is another thin wrapper around `ItemPickerModalComponent`.

Please suggest updates to this file when the layout or module routing changes.
