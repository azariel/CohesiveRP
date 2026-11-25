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

Data flow in one sentence: header/selection screens call `navigateTo`, `MainCenter` renders the module, modules talk to the backend through `utils/http`, and share only `activeModule` + the chat's messages through `src/store`. Modules never import each other except parent->child composition (e.g. chat composes message, input, scene tracker...).

Conventions: default-exported function component per file, `<Name>Component.tsx` + `<Name>Component.module.css`, `react-icons` for icons, props only for parent->child wiring; anything several screens must see goes in the store. Layout is desktop 3-column with mobile fallbacks (side columns hidden, `MobileAvatarBannerComponent` shown in the chat instead).

Please suggest updates to this file when the layout or module routing changes.
