# CLAUDE.md
This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository. See @package.json for available npm commands and project dependencies.

# What this project is
We are working together on a project made using Vite, React, Typescript. This WebApp uses HttpRequest to communicate with a backend made in C#. The application is named 'CohesiveRp', it's an application to allow roleplay between a User and an AI (LLMs).

# Suggestions

Always suggest modifications to this file when the code change in a way that invalidates information from this file.

# Settings
Note that 'erasableSyntaxOnly' is enabled.

# UI
Dark Arcane Editorial theme (Dark cyan)

## Backend
The backend is made using c# 10. It exposes many routes. When we receive a new message from the User (typically from the UI), the backend queue two background tasks.

One to update the sceneTracker(sceneDirector), which tracks the main themes of the scene (such as Romance, Combat, etc), nestedThemes, currentDateTime (in the roleplay), location, characters (name, mood, facialExpression, outfit, underwear, stateOfDress(partially dressed, fully dressed), exposedBodyParts, clothingStateOfDress, hairStyle, posture, semenOnBodyLocation, bodyPosition, relevantKinksInScene, relevantSecretKinksInScene, relevantPersonalityTraits).

The second background task is to update the SkillCheckInitiator, which will analyse the scene and infer what Attributes or Skills may be in play. The backend will then roll dices, using the characterSheets attributes and skills to infer their success or failures in the scene.

The third background task is to give a narrative direction. The role of this step is to find out and guide what should happen next.

After those three tasks, the main task is queued. The main task will query the main LLM with the context, characters in scene, rolls, etc.

After this main task, the backend will queue summarization background tasks to summarize the messages between the User and AI and to summarize the summaries to shrink the space required in the context.

The backend will also queue a prose guardian to enforce the next AI reply prose. It analyzes the last messages and produce concrete, actionable writing directives for the next generation.

### Character Sheet
A character sheet represents the information about a character that helps the AI impersonate it. The information include first name, last name, birthday, age group, age group appearance (when the character looks younger than their age for instance), gender, sexuality (hetero, bisexual, etc), race/species, profession, body type, height, eye color, skin color, hair color, hair style, ear shape, genitals, breasts size, penis size, attractiveness, clothes preference, speech pattern, speedch impairment, mannerisms, social anxiety, behavior(personality), personality traits, likes, dislikes, fears, secrets, skills, weaknesses, reputation, relationships, preferred combat style, weapons proficiency, combat affinity (attack), combat affinity (defense), goals for the next year, long-term goals, kinks, secret kinks, pathfinder attributes (sort of DnD attributes), pathfinder skills (sort of DnD skills).

#### Character Sheet Instance
When a new chat is created, a copy of the Character Sheet of each character linked to that Chat is created. As long as the data within the instance is identical to the parent (Character Sheet), any modification on the character sheet will be reflected to the character sheet instance. Otherwise, it becomes distinct. This allow a character within a specific Chat to change, evolve, grow over the course of the story and roleplay without impacting the initial 'blueprint'.

## Frontend
The frontend gives a way for the user to interact with the AI, by roleplaying (Chat tab), but also to configure what characters are available, how they are setup, the images, the inference servers available, the completion presets, etc.

On the very first message of a chat (an AI message alone, nothing archived), the swipe button is replaced by greeting arrows (`useGreetingSelector`): the first message and the character's alternate greetings are cycled, and each switch PUTs the raw greeting on the message. The current greeting is found by matching the message text (`macrosUtils.ts` mirrors the backend placeholder replacement); no match means index 0.

### Header
The header allows the user of the application to select a View to show on screen. The Header is always anchored at the very top of the screen and takes 100% width, positioning the buttons in a reactive way to adapt to different screen resolutions.

#### Chat
The first tab is a view to select a specific chat. A carrousel of Chats appear for the user to choose. Each chat is represented by the Chat avatar topped by the chat name. They are ordered by last activity first(most recent first). When the User clicks on a specific chat avatar, the specialized Chat Interactive view opens.

#### Characters
The second tab is a view of the characters. There is a button to add a new character, filter available characters, etc. When the User clicks on a character, the CharacterDetails view opens. In this view, the character name, description, personality, scenario, tags, first message, creator, creator notes is shown. Those are editable. The view polls `api/characterCardRefinements?characterId=` while a task is Pending or Processing: fields being refined (status Processing) are locked, and once a task completes its field is reloaded from the character. There is also an option to open any related Chat or to create a new Chat from this character. The sub-tab 'Info' is selected by default. When selecting the sub-tab 'Character Sheet', the User is shown a component with the character sheet of this character. A button to generate the fields from an LLM is available. All fields are editable. When selecting the sub-tab 'Illustration', the User is shown a component with the character illustration fields and settings (UI), such as illustrator tag, outfit and illustrator prompt injection as well as a carousel with the generated images acting as that character avatar.

#### Player (Personas)
The third tab is Personas. It's fairly similar to Characters, but those are reserved for User impersonation. When the user clicks on a Persona, the PersonaDetails view opens. In this view, contrary to the CharacterDetails, there is only the Description field available and thus editable. The sub-tab 'Info' is selected by default. When selecting the sub-tab 'Character Sheet', the User is shown a component with the character sheet of this character. A button to generate the fields from an LLM is available. All fields are editable. The component CharacterSheet is the same as the one for the characters.

#### Lorebooks
The fourth tab is Lorebooks. The view show a list of available Lorebooks as well as a button to add new ones. When the User click on a Lorebook, a view opens to allow the User to edit the lorebook title and every fields within that lorebook.

#### Completion Presets
The fifth tab is the CompletionPresets tab. It allows the User to customize the prompt and context that is used by the background on the various backgroundTasks, such as when summarizing the story, generating a scene tracker, defining the skill checks initiator, dynamic creation of characters, dynamic creation of character sheets, dynamic generation of character avatars for illustration(with comfyui) or for the main chat.

#### Settings
The sixth and last tab shows the settings related to the LLM Apis, completion presets to use (the fifth tab is the one to customize them), summaries handling.

### Sub Header
The sub header allows the user of the application to select a specialized View, that are *tied to a specific Chat* to show on screen. The SubHeader is always anchored right below the Header (at the top of the screen) and takes 100% width, positioning the buttons in a reactive way to adapt to different screen resolutions.

#### Chat Interactive
That view shows the latest messages (called Hot messages), the avatars of the characters currently in the scene, the input to allow the user to send new message, the scene tracker and some other buttons (to edit message, delete message, etc).

##### Messages
The component shows the Hot messages, which is a list of messages kept in the backend database. That list is dynamically reduced to remove the oldest message and store it as Cold message in the database to always keep a lean Hot messages array ready. the three latest messages are editable by double clicking on the message. Each messages show an embedded button 'Thinking' to show the AI thinking process when available. The header of the message also shows the character name (or the player persona's name), the date at which the message was generated. On the left side of each message, we show an avatar representing the main focus at that moment(inferred from the sceneTracker module), followed by the message index (iteration number) and finally how much time it took to generate the message. Right before the most recent AI message, we insert the mobileAvatarBanner, which is a module that shows the avatars of the characters tracked by the sceneTracker in the scene. Below, we show the sceneTracker and finally, the latest AI message. The latest message offers some unique buttons: ViewPrompt(show a modal box with text to show what the backend sends to the 'main' request), delete(to delete that message as well as all PRE operations such as the current sceneTracker, skillChecks, etc) and the Swipe button(Regenerate the main query, but keep all PRE-operations intact).

##### Scene Rolls
The component sits below the latest message from the AI and shows the latest Pathfinder rolls of each characters in the scene. It's collapsible.

##### Input
This component allow the user to write a message and send it, which will trigger the PRE-operations to generate and following that, the 'main' query to trigger so that the AI reply is also generated with the whole context. The whole context is built from the story context, characters, persona, memories as well as the PRE-operations results and a few other components. To the absolute right of this component, we show either a spinner to show that the AI is currently in the process of replying or we show an arrow to allow the user to send its message to the backend.

---

# Architecture & conventions (summary of the sub-folder CLAUDE.md files)

## Where this fits
The frontend is a pure **view + edit layer** over `CohesiveRP.Core.WebApi` (HTTP on port 7081, same hostname as the page; see `src/utils/CLAUDE.md`). It owns no business logic: the LLM pipeline (scene tracker, skill checks, summaries, prose guardian...) runs in the backend as `BackgroundQuery` rows. The UI's job is to (1) trigger turns, (2) **follow progress by polling**, (3) edit the data the pipeline consumes (characters, sheets, personas, lorebooks, presets, settings) and (4) show the result.
Images are not served by the API: Core writes them into this project's `public/` folder (`characters/`, `personas/`, `lorebooks/`, `chats/`) and the UI links them by relative URL (see `src/utils/avatarUtils.tsx`; layout owned by `CohesiveRP.Core/Utils/CLAUDE.md`).

## Source map
| Path | Role | Doc |
|---|---|---|
| `src/App.tsx`, `main.tsx` | Providers + 3-column shell (left avatar / center module / right avatars) under a header | `src/main/components/CLAUDE.md` |
| `src/store/` | Two React-Context stores: navigation/UI state (`AppSharedStoreContext`) and per-chat messages (`MessagesStoreContext`) | `src/store/CLAUDE.md` |
| `src/utils/` | HTTP helper, avatar URL builders, formatting, quote highlighter | `src/utils/CLAUDE.md` |
| `src/main/components/header` | Module switcher | `.../header/CLAUDE.md` |
| `src/main/components/main` | Center router + side avatar columns | `.../main/CLAUDE.md` |
| `src/main/components/modules` | Every screen ("module"), by feature | `.../modules/CLAUDE.md` (most detailed) |
| `src/main/components/shared` | Modal, pagination, generic item picker, character picker | `src/main/components/CLAUDE.md` |
| `src/main/hooks/useBackgroundQueriesPoller.ts`, `src/main/hooks/useCharactersList.ts`, `src/main/Constants.ts` | Chat progress polling; the temp AI message id; the characters list fetch | see modules/chat docs |
| `src/RequestDto`, `src/ResponsesDto` | Hand-written mirrors of the backend DTOs (`code` + payload; errors carry `message`) | keep in sync with `CohesiveRP.Core.WebApi` `RequestDtos`/`ResponseDtos` |

## Cross-cutting rules
- **No router**: a "module" is `activeModule.moduleName`; navigation = `navigateTo(...)` which pushes browser history and persists to localStorage. Adding a screen = component + `switch` case in `MainCenterComponent` + a way to `navigateTo` it.
- **Shared mutable UI state lives in `activeModule`** (typed by `SharedContext*Type`). Always update with the functional form `setActiveModule(prev => ...)` since several async handlers write to it concurrently (past race-condition bugs).
- **Server is the source of truth**; the UI keeps optimistic copies only for the hot messages of the open chat and the scene tracker. Cross-component refetch uses an integer **refresh token** in `activeModule` (`sceneTrackerRefreshToken`, `interactiveInputRefreshToken`): bump it, the consumer's effect refetches.
- Every API call goes through `HttpRequestHelper` and is checked the same way: `!response || response.code != 200 || exception?.message` -> log and bail (user-facing error toasts are still a TODO everywhere).
- Display text comes from the backend with macros already replaced; the frontend only decorates it (`HighlightedText`).
- Styling: one CSS Module per component (`X.module.css`), global theme in `index.css`/`App.css`. Known recurring layout fix: flex/grid parents need `min-height: 0` for inner scrolling.
- Business enums (outfits, expressions, tags, statuses, Pathfinder keys) are duplicated as TS constants; when the backend enum changes grep the frontend for the string/number (see modules doc).
- Minimal targeted diffs are preferred over rewrites of the big components.

## Editing checklist (new backend feature that needs UI)
1. DTO mirror in `RequestDto`/`ResponsesDto`. 2. Call through `HttpRequestHelper`. 3. Component under `modules/<feature>/`. 4. Navigation entry (header button or from a selection screen) + `MainCenterComponent` case. 5. If it depends on a background step, add its tag label in `BackgroundQueriesStatusComponent.getTagsLabel` (and `GENERATION_TAGS` in `UserInputComponent` if the step can rewrite the AI reply). 6. Update the relevant CLAUDE.md.

