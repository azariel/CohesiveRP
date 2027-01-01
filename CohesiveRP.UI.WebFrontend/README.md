# Project folders architecture

```
├── scripts/
│   └── update-readme-architecture.js
├── src/
│   ├── main/
│   │   ├── components/
│   │   │   ├── header/
│   │   │   │   ├── CLAUDE.md
│   │   │   │   ├── MainHeaderComponent.module.css
│   │   │   │   └── MainHeaderComponent.tsx
│   │   │   ├── main/
│   │   │   │   ├── CLAUDE.md
│   │   │   │   ├── MainCenterComponent.module.css
│   │   │   │   ├── MainCenterComponent.tsx
│   │   │   │   ├── MainLeftComponent.module.css
│   │   │   │   ├── MainLeftComponent.tsx
│   │   │   │   ├── MainRightComponent.module.css
│   │   │   │   └── MainRightComponent.tsx
│   │   │   ├── modules/
│   │   │   │   ├── characters/
│   │   │   │   │   ├── characterDetails/
│   │   │   │   │   │   ├── illustration/
│   │   │   │   │   │   │   ├── ExpressionAvatarsComponent.module.css
│   │   │   │   │   │   │   ├── ExpressionAvatarsComponent.tsx
│   │   │   │   │   │   │   ├── IllustrationComponent.module.css
│   │   │   │   │   │   │   └── IllustrationComponent.tsx
│   │   │   │   │   │   ├── CharacterDetailsComponent.module.css
│   │   │   │   │   │   └── CharacterDetailsComponent.tsx
│   │   │   │   │   ├── characterLinks/
│   │   │   │   │   │   ├── CharacterLinksComponent.module.css
│   │   │   │   │   │   └── CharacterLinksComponent.tsx
│   │   │   │   │   └── characterSheets/
│   │   │   │   │       ├── shared/
│   │   │   │   │       │   ├── CharacterSheetForm.module.css
│   │   │   │   │       │   ├── CharacterSheetFormBody.tsx
│   │   │   │   │       │   ├── CharacterSheetFormPrimitives.tsx
│   │   │   │   │       │   └── UseCharacterSheetFields.ts
│   │   │   │   │       └── CharacterSheetComponent.tsx
│   │   │   │   ├── charactersSelection/
│   │   │   │   │   ├── CharactersSelectionComponent.module.css
│   │   │   │   │   └── CharactersSelectionComponent.tsx
│   │   │   │   ├── chat/
│   │   │   │   │   ├── backgroundQueriesStatus/
│   │   │   │   │   │   ├── BackgroundQueriesStatusComponent.module.css
│   │   │   │   │   │   ├── BackgroundQueriesStatusComponent.tsx
│   │   │   │   │   │   ├── QueryStatusDotComponent.module.css
│   │   │   │   │   │   └── QueryStatusDotComponent.tsx
│   │   │   │   │   ├── characterSheetInstances/
│   │   │   │   │   │   ├── CharacterRelationshipsComponent.tsx
│   │   │   │   │   │   └── CharacterSheetInstanceComponent.tsx
│   │   │   │   │   ├── characterSheetInstancesSelection/
│   │   │   │   │   │   ├── CharacterSheetInstancesSelectionComponent.module.css
│   │   │   │   │   │   └── CharacterSheetInstancesSelectionComponent.tsx
│   │   │   │   │   ├── chatDetails/
│   │   │   │   │   │   ├── chatDetailsComponent.module.css
│   │   │   │   │   │   └── chatDetailsComponent.tsx
│   │   │   │   │   ├── chatRolls/
│   │   │   │   │   │   ├── ChatRollsComponent.module.css
│   │   │   │   │   │   └── ChatRollsComponent.tsx
│   │   │   │   │   ├── diceRoll/
│   │   │   │   │   │   ├── DiceRollsComponent.module.css
│   │   │   │   │   │   └── DiceRollsComponent.tsx
│   │   │   │   │   ├── interactiveUserInput/
│   │   │   │   │   │   ├── InteractiveUserInputComponent.module.css
│   │   │   │   │   │   └── InteractiveUserInputComponent.tsx
│   │   │   │   │   ├── message/
│   │   │   │   │   │   ├── ChatMessageComponent.module.css
│   │   │   │   │   │   └── ChatMessageComponent.tsx
│   │   │   │   │   ├── mobileAvatarBanner/
│   │   │   │   │   │   ├── MobileAvatarBannerComponent.module.css
│   │   │   │   │   │   └── MobileAvatarBannerComponent.tsx
│   │   │   │   │   ├── replyEta/
│   │   │   │   │   │   ├── ReplyEtaComponent.module.css
│   │   │   │   │   │   └── ReplyEtaComponent.tsx
│   │   │   │   │   ├── sceneTracker/
│   │   │   │   │   │   ├── SceneTrackerComponent.module.css
│   │   │   │   │   │   └── SceneTrackerComponent.tsx
│   │   │   │   │   ├── userInput/
│   │   │   │   │   │   ├── InputActionsMenuComponent.module.css
│   │   │   │   │   │   ├── InputActionsMenuComponent.tsx
│   │   │   │   │   │   ├── UserInputComponent.module.css
│   │   │   │   │   │   └── UserInputComponent.tsx
│   │   │   │   │   ├── ChatComponent.module.css
│   │   │   │   │   └── ChatComponent.tsx
│   │   │   │   ├── chatCompletionPresets/
│   │   │   │   │   ├── ChatCompletionPresetsComponent.module.css
│   │   │   │   │   └── ChatCompletionPresetsComponent.tsx
│   │   │   │   ├── chatsSelection/
│   │   │   │   │   ├── ChatSelectionComponent.module.css
│   │   │   │   │   └── ChatSelectionComponent.tsx
│   │   │   │   ├── lorebookDetails/
│   │   │   │   │   ├── lorebookEntry/
│   │   │   │   │   │   ├── LorebookEntryComponent.module.css
│   │   │   │   │   │   └── LorebookEntryComponent.tsx
│   │   │   │   │   ├── LorebookDetailsComponent.module.css
│   │   │   │   │   └── LorebookDetailsComponent.tsx
│   │   │   │   ├── lorebooksSelection/
│   │   │   │   │   ├── LorebookSelectionComponent.module.css
│   │   │   │   │   └── LorebookSelectionComponent.tsx
│   │   │   │   ├── personaDetails/
│   │   │   │   │   ├── PersonaDetailsComponent.module.css
│   │   │   │   │   └── PersonaDetailsComponent.tsx
│   │   │   │   ├── personasSelection/
│   │   │   │   │   ├── PersonasSelectionComponent.module.css
│   │   │   │   │   └── PersonasSelectionComponent.tsx
│   │   │   │   ├── settings/
│   │   │   │   │   ├── SettingsComponent.module.css
│   │   │   │   │   └── SettingsComponent.tsx
│   │   │   │   └── CLAUDE.md
│   │   │   ├── shared/
│   │   │   │   ├── characterChip/
│   │   │   │   │   ├── CharacterChipComponent.module.css
│   │   │   │   │   └── CharacterChipComponent.tsx
│   │   │   │   ├── characterPicker/
│   │   │   │   │   ├── CharacterPickerModalComponent.module.css
│   │   │   │   │   └── CharacterPickerModalComponent.tsx
│   │   │   │   ├── itemPicker/
│   │   │   │   │   ├── ItemPickerModalComponent.module.css
│   │   │   │   │   └── ItemPickerModalComponent.tsx
│   │   │   │   ├── modal/
│   │   │   │   │   ├── ModalComponent.module.css
│   │   │   │   │   └── ModalComponent.tsx
│   │   │   │   └── pagination/
│   │   │   │       ├── PaginationBarComponent.module.css
│   │   │   │       ├── PaginationBarComponent.tsx
│   │   │   │       └── usePagination.ts
│   │   │   └── CLAUDE.md
│   │   ├── hooks/
│   │   │   ├── useBackgroundQueriesPoller.ts
│   │   │   ├── useCharactersList.ts
│   │   │   ├── useGreetingSelector.ts
│   │   │   └── useReplyTurn.ts
│   │   └── Constants.ts
│   ├── RequestDto/
│   │   ├── characters/
│   │   │   ├── characterSheetInstances/
│   │   │   │   ├── CharacterRelationshipRequestDto.ts
│   │   │   │   └── CharacterSheetInstanceRequestDto.ts
│   │   │   ├── characterSheets/
│   │   │   │   └── CharacterSheetRequestDto.ts
│   │   │   └── CharacterMainAvatarIllustrationQueryRequestDto.ts
│   │   ├── chat/
│   │   │   └── AddChatRequestDto.ts
│   │   └── lorebooks/
│   │       └── LorebookUpdateRequestDto.ts
│   ├── ResponsesDto/
│   │   ├── characterCardRefinements/
│   │   │   ├── CharacterCardRefinementResponse.ts
│   │   │   └── CharacterCardRefinementsResponseDto.ts
│   │   ├── characters/
│   │   │   ├── characterSheetInstances/
│   │   │   │   ├── CharacterRelationshipsResponseDto.ts
│   │   │   │   └── CharacterSheetInstanceResponseDto.ts
│   │   │   ├── characterSheets/
│   │   │   │   ├── CharacterSheet.ts
│   │   │   │   ├── CharacterSheetResponseDto.ts
│   │   │   │   └── CharacterStatusEffect.ts
│   │   │   ├── AvatarPath.ts
│   │   │   ├── CharacterLinksResponseDto.ts
│   │   │   ├── CharacterResponse.ts
│   │   │   ├── CharacterResponseDto.ts
│   │   │   ├── CharactersResponseDto.ts
│   │   │   ├── GeneratePromptInjectionForMainCharacterAvatarResponseDto.ts
│   │   │   ├── illustrationMapOutfits.ts
│   │   │   ├── IllustratorGenerationContent.ts
│   │   │   └── ImageGenerationConfiguration.ts
│   │   ├── chat/
│   │   │   ├── BusinessObjects/
│   │   │   │   ├── BackgroundQuery.ts
│   │   │   │   ├── CharacterAvatar.ts
│   │   │   │   ├── ChatMessage.ts
│   │   │   │   └── SceneTracker.ts
│   │   │   ├── interactiveUserInput/
│   │   │   │   └── InteractiveUserInputQueriesResponseDto.ts
│   │   │   ├── BackgroundQueriesResponseDto.ts
│   │   │   ├── BackgroundQueryResponseDto.ts
│   │   │   ├── ChatMessageResponseDto.ts
│   │   │   ├── ChatMessagesResponseDto.ts
│   │   │   ├── ChatResponseDto.ts
│   │   │   ├── PromptResponseDto.ts
│   │   │   └── SceneTrackerResponseDto.ts
│   │   ├── chatCompletionPresets/
│   │   │   ├── ChatCompletionPreset.ts
│   │   │   ├── ChatCompletionPresetsResponseDto.ts
│   │   │   └── ChatCompletionPresetsSettingsResponseDto.ts
│   │   ├── chatSelection/
│   │   │   ├── SelectableChatResponseDto.ts
│   │   │   └── SelectableChatsResponseDto.ts
│   │   ├── Exceptions/
│   │   │   ├── ExceptionResponseDto.ts
│   │   │   └── ServerApiExceptionResponseDto.ts
│   │   ├── lorebooks/
│   │   │   ├── BusinessObjects/
│   │   │   │   ├── Lorebook.ts
│   │   │   │   └── LorebookEntry.ts
│   │   │   ├── LorebookResponseDto.ts
│   │   │   └── LorebooksResponseDto.ts
│   │   ├── personas/
│   │   │   ├── BusinessObjects/
│   │   │   │   └── Persona.ts
│   │   │   ├── PersonaResponseDto.ts
│   │   │   └── PersonasResponseDto.ts
│   │   ├── settings/
│   │   │   ├── BusinessObjects/
│   │   │   │   ├── ChatCompletionPresetsMap.ts
│   │   │   │   ├── LLMProviderSettings.ts
│   │   │   │   ├── SettingsEnums.ts
│   │   │   │   ├── SummarySettings.ts
│   │   │   │   └── TimeoutStrategy.ts
│   │   │   └── SettingsResponseDto.ts
│   │   ├── ChatCharacterRollsResponseDto.ts
│   │   └── ServerApiResponseDto.ts
│   ├── store/
│   │   ├── AppSharedStoreContext.tsx
│   │   ├── CLAUDE.md
│   │   ├── MessagesStoreContext.tsx
│   │   ├── SharedContextCharacterType.ts
│   │   ├── SharedContextChatType.ts
│   │   ├── SharedContextLorebookType.ts
│   │   ├── SharedContextPersonaType.ts
│   │   ├── SharedContextSettings.ts
│   │   └── SharedContextType.ts
│   ├── utils/
│   │   ├── http/
│   │   │   ├── response/
│   │   │   │   └── HttpResponseUtils.ts
│   │   │   └── HttpRequestHelper.ts
│   │   ├── avatarUtils.tsx
│   │   ├── characterUtils.ts
│   │   ├── CLAUDE.md
│   │   ├── DateUtils.ts
│   │   ├── diceUtils.ts
│   │   ├── fontSizeUtils.tsx
│   │   ├── HighlightText.module.css
│   │   ├── HighlightText.tsx
│   │   ├── macrosUtils.ts
│   │   ├── replyDurationUtils.ts
│   │   ├── streamedReplyUtils.ts
│   │   └── uuid.ts
│   ├── App.css
│   ├── App.tsx
│   ├── index.css
│   └── main.tsx
├── CHANGELOG.md
├── CLAUDE.md
├── CohesiveRP.UI.WebFrontend.esproj
├── eslint.config.js
├── index.html
├── package-lock.json
├── package.json
├── README.md
├── tsconfig.app.json
├── tsconfig.json
├── tsconfig.node.json
└── vite.config.ts
```
