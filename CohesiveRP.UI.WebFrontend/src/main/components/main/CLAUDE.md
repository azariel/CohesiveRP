# components/main

## `MainCenterComponent` - the module router
A `switch` on `activeModule.moduleName` (set through `navigateTo`, see `src/store/CLAUDE.md`):

| moduleName | Component | Entered from |
|---|---|---|
| `chatSelection` | chatsSelection | header |
| `chat` | chat/ChatComponent | chat selection, character details (existing chat or "new chat") |
| `chatDetails` | chat/chatDetails | edit button on a chat tile |
| `characters` / `characterDetails` | charactersSelection / characters/characterDetails | header / tile |
| `personas` / `personaDetails` | personasSelection / personaDetails | header / tile |
| `lorebooks` / `lorebookDetails` | lorebooksSelection / lorebookDetails | header / tile |
| `chatCompletionPresets`, `settings` | presets editor, settings | header |

Unknown names render nothing (blank screen) - beware typos, and the `"chats"` fallback in the store is one of them.

## `MainLeftComponent` / `MainRightComponent` - the "who is speaking" columns
They read the open chat's messages from `useChatMessages` and display the **avatars attached to the latest message** (`ChatMessage.characterAvatars`, chosen by the backend `MainLLMQueryProcessor` from the scene tracker's outfit + facial expression, see `CohesiveRP.Core/Utils/CLAUDE.md`):
- Left = last player message (`sourceType === 0`): persona avatar.
- Right = last AI message (`sourceType === 1`): first character large, up to 3 more as a small grid.
- Hidden when `hideAvatars === true` or the chat has no message with avatars. Image errors fall back: message avatar -> `chats/<chatId>/avatar.png` -> empty svg. A `null` avatar `name` means "no specific expression image" and uses the chat avatar directly.
They update automatically when the final message replaces the temp reply, and again when `UserInputComponent` patches the player message's avatars after generation.

Editing: do not fetch here; if you need new avatar behaviour change what the backend puts in `characterAvatars` or `utils/avatarUtils`. Visual columns are hidden on narrow screens by CSS.
