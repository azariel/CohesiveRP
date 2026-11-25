# components/header

`MainHeaderComponent` - the always-visible icon bar. It owns no data; each button is a navigation.

- Left group (browsing): **Chat selection** (`chatSelection`), **Characters** (`characters`), **Player/Personas** (`personas`), **Lorebooks** (`lorebooks`).
- Right group (configuration): **Completion presets** (`chatCompletionPresets`), **Settings** (`settings`).
- Contextual button, only when `activeModule.moduleName === "chat"` with a `chatId`: toggles `chatSubView` between `chat` and `characterSheetInstances` (the chat-specific living character sheets, see `modules/chat`). It patches the active module with `setActiveModule` (no history entry, state stays inside the chat); the icon becomes a back arrow while in the sub-view.
- Clicking a module icon calls `navigateTo({moduleName})`, which adds a browser history entry; opening a chat itself is done from the chat selection screen, not here.

Editing: a new top-level screen = icon button here + `case` in `../main/MainCenterComponent` (module names must match exactly). Keep the header free of fetching. Header layout (left/right groups, separator) is styled in the module CSS; the `iconBtnSmaller` / `iconBtnCompletionPresets` variants exist only to equalise icon visual weight.
