# src/store

Two React Context providers mounted in `App.tsx` (`AppSharedStoreProvider` > `MessagesStoreProvider`). No Redux/Zustand/router: these stores **are** the app's navigation and its cache of the open conversation.

## 1. `AppSharedStoreContext` - navigation + shared UI state
`activeModule` is a single object: `{ moduleName, ...module-specific fields }`. `MainCenterComponent` renders the screen whose name matches `moduleName`; every component reads/writes the rest of the object through `sharedContext<SharedContextXType>()` (the generic only narrows the TypeScript type, there is one store).

| Type file | Extra fields | Used by |
|---|---|---|
| `SharedContextType` | `moduleName`, optional `saveState` | base of all |
| `SharedContextChatType` | `chatId`, `mainQueryId` (the running AI reply), `lastPlayerMessageId`, `currentUserInputValue`, `nbColdMessages`, `hotMessagesLoaded`, scene-tracker/rolls open flags, `sceneTrackerRefreshToken`/`Refreshing`, `interactiveInputRefreshToken`, `hideAvatars`, `chatSubView` (`chat` \| `characterSheetInstances`), `latestPlayerDescription` | chat module, header, side avatar columns |
| `SharedContextCharacterType` / `...PersonaType` / `...LorebookType` | `selectedCharacterId` / `selectedPersonaId` / `selectedLorebookId` | selection -> details navigation |
| `SharedContextSettings` | placeholder (`LLMProviders`) | settings |

### Navigation contract
- `navigateTo(module)` = push a history entry (`/<moduleName>`, state = the full merged object) + set state. **Use it to change screen; use `setActiveModule` only to patch fields of the current screen.**
- Persistence: the whole `activeModule` goes to `localStorage["activeModule"]` on every change; on load the initial state comes from `history.state` (survives F5), merged with a few *transient UI* fields from localStorage (`currentUserInputValue`, scene tracker / rolls open flags, `latestPlayerDescription`), else from the URL path, else `{moduleName:"chats"}` (note: the real list module is named `chatSelection`; the fallback `"chats"` renders nothing - historical).
- `navigateTo` carries over the "panel open" flags and `hideAvatars` between modules so the layout does not jump; the draft text is only carried when re-entering the *same* module name. Chat drafts are also stored per chat under `chatInput_<chatId>` and re-injected by the screens that open a chat.
- Browser back/forward: `popstate` restores `event.state` as the active module.

### Rules / gotchas
- Always `setActiveModule(prev => prev ? {...prev, x} : prev)`. Many async handlers (message fetch, polling, send, refresh tokens) write here; the object-spread-from-closure form loses updates (this was a repeated bug source).
- `mainQueryId` non-null = "an AI reply is being generated": it blocks the input, and survives F5 because `UserInputComponent` re-derives it from the polled queries (the `main`-tagged query).
- Refresh tokens are monotonically increasing integers; consumers refetch when the value changes (never compare to 0/undefined meaning "no refresh").
- `hideAvatars` is a debug/privacy switch (currently forced to `false` on reload).
- Adding a new module: add its type file here if it needs shared fields, add the `moduleName` case in `MainCenterComponent`.

## 2. `MessagesStoreContext` - hot messages per chat
`Record<chatId, ChatMessage[]>` with `useChatMessages(chatId)` returning `[messages, update(updater)]`. It exists so the center chat view, the side avatar columns (they read the latest persona/AI message's `characterAvatars`) and the input box share one list. Only the **hot** (recent, un-summarized) messages are held; cold messages stay server-side (`nbColdMessages` in the chat context is used to compute `messageIndex`).

The temporary reply: while the AI is generating, the list ends with a fake message whose id is `TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY` (`main/Constants.ts`); its content is replaced by streamed query content, then the whole object by the real stored message once the query is terminal. Never persist or send this message; treat it specially in any new message UI (edit/delete/swipe are disabled for it).

Dice rolls: the same provider keeps the manual rolls of each chat (`useChatDiceRolls(chatId)`), in memory only. Each roll holds `afterMessageId`. Every message update re-anchors the rolls (`utils/diceUtils.ts`), because a temporary reply or a swipe replaces the message id. Updaters must therefore not mutate `messageId` in place.

Please suggest updates to this file when the context shape or navigation behaviour changes.
