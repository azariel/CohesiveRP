import styles from "./CharacterDetailsComponent.module.css";
import { useRef, useEffect, useState } from "react";
import { AiOutlineDisconnect } from "react-icons/ai";

/* Store */
import { sharedContext } from '../../../../../store/AppSharedStoreContext';
import { deleteFromServerApiAsync, getBlobFromServerApiAsync, getFromServerApiAsync, postToServerApiAsync, putToServerApiAsync } from "../../../../../utils/http/HttpRequestHelper";
import type { ServerApiExceptionResponseDto } from "../../../../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import type { CharacterResponseDto } from "../../../../../ResponsesDto/characters/CharacterResponseDto";
import type { SharedContextCharacterType } from "../../../../../store/SharedContextCharacterType";
import { GetAvatarPathFromCharacterName, GetAvatarPathFromChatId, GetFallbackEmpty } from "../../../../../utils/avatarUtils";
import { ImSpinner2 } from "react-icons/im";
import type { SelectableChatsResponseDto } from "../../../../../ResponsesDto/chatSelection/SelectableChatsResponseDto";
import type { SelectableChatResponseDto } from "../../../../../ResponsesDto/chatSelection/SelectableChatResponseDto";
import type { AddChatRequestDto } from "../../../../../RequestDto/chat/AddChatRequestDto";
import { MdAddBox } from "react-icons/md";
import { FormatDateTimeToMinutes } from "../../../../../utils/DateUtils";
import type { SharedContextChatType } from "../../../../../store/SharedContextChatType";
import type { SharedContextType } from "../../../../../store/SharedContextType";
import CharacterSheetComponent from "../characterSheets/CharacterSheetComponent";
import CharacterLinksComponent from "../characterLinks/CharacterLinksComponent";
import IllustrationComponent from "./illustration/IllustrationComponent";
import type { IllustrationOutfitEntry } from "./illustration/IllustrationComponent";
import type { CharacterCardRefinementResponse } from "../../../../../ResponsesDto/characterCardRefinements/CharacterCardRefinementResponse";
import type { CharacterCardRefinementsResponseDto } from "../../../../../ResponsesDto/characterCardRefinements/CharacterCardRefinementsResponseDto";

type DetailsTab = "info" | "links" | "sheet" | "illustration";

const REFINEMENTS_POLL_INTERVAL_MS = 10000;

export default function CharacterDetailsComponent() {
  const { activeModule } = sharedContext<SharedContextCharacterType>();
  const activeChatModule = sharedContext<SharedContextChatType>();
  const { navigateTo } = sharedContext();
  const didComponentMountAlready = useRef(false);
  const chatsContainerRef = useRef<HTMLDivElement>(null);
  const importCharacterCardRef = useRef<HTMLInputElement>(null);
  const [isNetworkDown, setIsNetworkDown] = useState(false);
  const [isLoadingChat, setIsLoadingChat] = useState(false);
  const [isLoadingCharacterDetails, setIsLoadingCharacterDetails] = useState(true);
  const [isLoadingChatsDetails, setIsLoadingChatsDetails] = useState(true);
  const [characterResponse, setCharacterResponse] = useState<CharacterResponseDto | null>(null);
  const [chatsDetailsResponse, setChatsDetailsResponse] = useState<SelectableChatsResponseDto | null>(null);

  // saving state
  const [characterName, setCharacterName] = useState("");
  const [creator, setCreator] = useState("");
  const [creatorNotes, setCreatorNotes] = useState("");
  const [tags, setTags] = useState<string[]>([]);
  const [firstMessage, setFirstMessage] = useState("");
  const [alternateGreetings, setAlternateGreetings] = useState<string[]>([]);
  const [characterDescription, setCharacterDescription] = useState("");
  const [conciseDescription, setConciseDescription] = useState("");
  const [scenario, setScenario] = useState("");
  const [personality, setPersonality] = useState("");
  const [refinements, setRefinements] = useState<CharacterCardRefinementResponse[]>([]);
  const [sheetKey, setSheetKey] = useState(0);
  const [isSaving, setIsSaving] = useState(false);
  const [operationError, setOperationError] = useState(false);
  const [includeDescriptionInPrompt, setIncludeDescriptionInPrompt] = useState(true);

  // illustration state — kept here so handleSave can include them in the PUT payload
  const [illustratorTag, setIllustratorTag] = useState("");
  const [illustrationMapOutfits, setIllustrationMapOutfits] = useState<IllustrationOutfitEntry[]>([]);

  // Refinement tasks of this character. A field is locked while its task (CharacterCardRefinementTaskTag name) is Processing.
  const activeRefinementIdsRef = useRef<string[]>([]);
  const pollRefinementsRef = useRef<() => Promise<void>>(async () => {});
  // `metadata` narrows the task to one alternate greeting (its index).
  const findActiveRefinement = (tag: string, metadata?: string) => {
    return refinements.find((r) => (r.status === "Processing" || r.status === "Pending") && r.tags != null && r.tags[0] === tag && (metadata === undefined || r.metadata === metadata));
  };
  const isRefining = (tag: string, metadata?: string): boolean => findActiveRefinement(tag, metadata) != null;

  // State shown next to a field label while its task is queued or running. Refreshed by the refinements poll.
  const refinementBadge = (tag: string, metadata?: string) => {
    const task = findActiveRefinement(tag, metadata);
    if (!task) return null;
    return (
      <span className={task.status === "Processing" ? styles.refinementBadgeProcessing : styles.refinementBadgeQueued}>
        {task.status === "Processing" ? "Refining…" : "Queued for refinement"}
      </span>
    );
  };

  // Loads the refined fields of the tasks that just completed from the server.
  // A greeting task carries the index of its greeting in `metadata`: only that one is replaced, so unsaved edits to the other greetings stay.
  const refreshRefinedFields = async (completed: { tag: string; metadata: string | null }[]) => {
    const response = await getFromServerApiAsync<CharacterResponseDto>(`api/characters/${activeModule.selectedCharacterId}`);
    const c = response?.character;
    if (!c || response?.code !== 200) return;
    completed.forEach(({ tag, metadata }) => {
      switch (tag) {
        case "Scenario": setScenario(c.scenario ?? ""); break;
        case "Description": setCharacterDescription(c.description ?? ""); break;
        case "Personality": setPersonality(c.personality ?? ""); break;
        case "ConciseDescription": setConciseDescription(c.conciseDescription ?? ""); break;
        case "FirstMessage": setFirstMessage(c.firstMessage ?? ""); break;
        case "Greeting": {
          const index = Number(metadata);
          const refined = c.alternateGreetings?.[index];
          if (Number.isInteger(index) && refined !== undefined) {
            setAlternateGreetings((prev) => prev.map((g, i) => i === index ? refined : g));
          }
          break;
        }
      }
    });
  };

  const pollRefinements = async () => {
    if (!activeModule?.selectedCharacterId) return;
    const response = await getFromServerApiAsync<CharacterCardRefinementsResponseDto>(`api/characterCardRefinements?characterId=${activeModule.selectedCharacterId}`);
    if (!response || response.code !== 200 || !response.refinements) return;

    const completedTasks = response.refinements
      .filter((r) => r.status === "Completed" && (r.tags != null && !!r.tags[0]) && activeRefinementIdsRef.current.includes(r.characterCardRefinementQueryId))
      .map((r) => ({ tag: r.tags !== null ? r.tags[0] : "", metadata: r.metadata }));
    activeRefinementIdsRef.current = response.refinements
      .filter((r) => r.status === "Pending" || r.status === "Processing")
      .map((r) => r.characterCardRefinementQueryId);
    setRefinements(response.refinements);
    if (completedTasks.length > 0) {
      await refreshRefinedFields(completedTasks);
    }
  };
  pollRefinementsRef.current = pollRefinements;

  // One poll when the view opens, then every few seconds for as long as a task is Pending or Processing.
  const hasActiveRefinements = refinements.some((r) => r.status === "Pending" || r.status === "Processing");
  useEffect(() => {
    void pollRefinementsRef.current();
  }, []);
  useEffect(() => {
    if (!hasActiveRefinements) return;
    const intervalId = setInterval(() => { void pollRefinementsRef.current(); }, REFINEMENTS_POLL_INTERVAL_MS);
    return () => clearInterval(intervalId);
  }, [hasActiveRefinements]);

  // tab state
  const [activeTab, setActiveTab] = useState<DetailsTab>("info");

  useEffect(() => {
    const el = chatsContainerRef.current;
    if (!el) return;

    const onWheel = (e: WheelEvent) => {
      const atStart = el.scrollLeft === 0;
      const atEnd = el.scrollLeft + el.clientWidth >= el.scrollWidth - 1;
      const scrollingLeft = e.deltaY < 0;
      const scrollingRight = e.deltaY > 0;
      if ((scrollingLeft && atStart) || (scrollingRight && atEnd)) return;
      e.preventDefault();
      el.scrollLeft += e.deltaY;
    };

    el.addEventListener("wheel", onWheel, { passive: false });
    return () => el.removeEventListener("wheel", onWheel);
  }, [isLoadingChatsDetails]);

  useEffect(() => {
    if (didComponentMountAlready.current) return;
    didComponentMountAlready.current = true;
    setIsLoadingCharacterDetails(true);

    const fetchCharacterDetails = async () => {
      try {
        const response: CharacterResponseDto | null = await getFromServerApiAsync<CharacterResponseDto>(`api/characters/${activeModule.selectedCharacterId}`);
        
        let serverApiException = response as ServerApiExceptionResponseDto | null;
        if (!response || response.code != 200 || serverApiException?.message) {
          console.error(`Call to fetch characters details failed. [${JSON.stringify(serverApiException)}]`);
          setIsNetworkDown(true);
          setCharacterResponse({ code: -1, character: null });
          return;
        }

        console.log(`Characters details fetched successfully.`);
        setCharacterResponse(response);
        setCharacterName(response?.character?.name ?? "");
        setCreator(response?.character?.creator ?? "");
        setCreatorNotes(response?.character?.creatorNotes ?? "");
        setTags(response?.character?.tags ?? []);
        setFirstMessage(response?.character?.firstMessage ?? "");
        setAlternateGreetings(response?.character?.alternateGreetings ?? []);
        setCharacterDescription(response?.character?.description ?? "");
        setConciseDescription(response?.character?.conciseDescription ?? "");
        setScenario(response?.character?.scenario ?? "");
        setPersonality(response?.character?.personality ?? "");
        setIncludeDescriptionInPrompt(response?.character?.includeDescriptionInPrompt ?? true);
        setIllustratorTag(response?.character?.imageGenerationConfiguration?.illustratorTag ?? "");
        setIllustrationMapOutfits(
          (response?.character?.imageGenerationConfiguration?.illustrationMapOutfits ?? []).map((e) => ({
            outfit: (e.outfit ?? "clothed") as IllustrationOutfitEntry["outfit"],
            illustratorPromptInjection: e.illustratorPromptInjection ?? "",
          }))
        );
      } catch (error) {
        console.error("Fetch characters details error:", error);
      } finally {
        setIsLoadingCharacterDetails(false);
      }
    };

    const fetchChatsDetails = async () => {
      try {
        let characterModule = activeModule as SharedContextCharacterType;
        const response: SelectableChatsResponseDto | null = await getFromServerApiAsync<SelectableChatsResponseDto>(`api/chats?characterId=${characterModule.selectedCharacterId}`);
        
        let serverApiException = response as ServerApiExceptionResponseDto | null;
        if (!response || response.code != 200 || serverApiException?.message) {
          console.error(`Call to fetch chats details failed. [${JSON.stringify(serverApiException)}]`);
          setIsNetworkDown(true);
          setChatsDetailsResponse({ code: -1, chats: [] });
          return;
        }

        console.log(`Chats details fetched successfully.`);
        setChatsDetailsResponse(response);
      } catch (error) {
        console.error("Fetch chats details error:", error);
      } finally {
        setIsLoadingChatsDetails(false);
      }
    };

    fetchCharacterDetails();
    fetchChatsDetails();
  }, []);

  const handleSpecificChatClick = async (chat: SelectableChatResponseDto) => {
    if (isLoadingChat) return;
    setIsLoadingChat(true);
    try {
      const savedInput = localStorage.getItem(`chatInput_${chat.chatId}`) ?? "";
      let selectedChat = {
        chatId: chat.chatId,
        moduleName: "chat",
        currentUserInputValue: savedInput,
      } as SharedContextChatType;
      navigateTo(selectedChat);
      console.log(`Chat selected -> Module [${JSON.stringify(selectedChat)}] selected.`);
    } finally {
      setIsLoadingChat(false);
    }
  };

  const handleCreateNewChatClick = async () => {
    if (isLoadingChat) return;
    setIsLoadingChat(true);
    try {
      const payload: AddChatRequestDto = {
        characterId: activeModule.selectedCharacterId,
        lorebookIds: [],
      };
      const response: SelectableChatResponseDto | null = await postToServerApiAsync<SelectableChatResponseDto>("api/chats", payload);
      if (response) {
        setChatsDetailsResponse(previousCollection => {
          if (!previousCollection) return { chats: [response] } as SelectableChatsResponseDto;
          return { ...previousCollection, chats: [...(previousCollection.chats || []), response] };
        });
        console.log(`New chat created. Response: [${JSON.stringify(response)}].`);
      } else {
        console.error(`Failed to create a new chat. Response:[${response}] json: [${JSON.stringify(response)}].`);
      }
    } finally {
      setIsLoadingChat(false);
    }
  };

  const handleSave = async () => {
    if (!activeModule?.selectedCharacterId || isSaving) return;
    setIsSaving(true);
    setOperationError(false);
    try {
      const response = await putToServerApiAsync(`api/characters/${activeModule.selectedCharacterId}`, {
        characterId: activeModule.selectedCharacterId,
        characterDescription,
        conciseDescription,
        scenario,
        personality,
        includeDescriptionInPrompt,
        characterName,
        creator,
        creatorNotes,
        firstMessage,
        alternateGreetings,
        tags,
        imageGenerationConfiguration: {
          illustratorTag: illustratorTag || null,
          illustrationMapOutfits: illustrationMapOutfits.map((e) => ({
            outfit: e.outfit,
            illustratorPromptInjection: e.illustratorPromptInjection || null,
          })),
        },
      });
      const serverApiException = response as ServerApiExceptionResponseDto | null;
      if (!response || serverApiException?.message) {
        console.error(`Save failed. [${JSON.stringify(serverApiException)}]`);
        setOperationError(true);
      }
    } catch (error) {
      console.error("Save character error:", error);
      setOperationError(true);
    } finally {
      setIsSaving(false);
    }
  };

  const handleExportCharacterCard = async () => {
    if (!activeModule?.selectedCharacterId || isSaving) return;
    try {
      const blob = await getBlobFromServerApiAsync(`api/characters/${activeModule.selectedCharacterId}/exportCharacterCard`);
      if (!blob || blob.size === 0) { setOperationError(true); return; }
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = `${characterName || "character"}.png`;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch (error) {
      console.error("CharacterCard export error:", error);
      setOperationError(true);
    }
  };

  const handleImportCharacterCard = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setIsSaving(true);
    setOperationError(false);
    try {
      const formData = new FormData();
      formData.append("file", file);
      const response: CharacterResponseDto | null = await postToServerApiAsync<CharacterResponseDto>(
        `api/characters/${activeModule.selectedCharacterId}/importCharacterCard`,
        formData
      );
      const serverApiException = response as ServerApiExceptionResponseDto | null;
      if (!response || response.code !== 200 || serverApiException?.message) {
        console.error(`CharacterCard import failed. [${JSON.stringify(serverApiException)}]`);
        setOperationError(true);
        return;
      }
      const c = response.character;
      setCharacterResponse(response);
      setCharacterName(c?.name ?? "");
      setCreator(c?.creator ?? "");
      setCreatorNotes(c?.creatorNotes ?? "");
      setTags(c?.tags ?? []);
      setFirstMessage(c?.firstMessage ?? "");
      setAlternateGreetings(c?.alternateGreetings ?? []);
      setCharacterDescription(c?.description ?? "");
      setConciseDescription(c?.conciseDescription ?? "");
      setScenario(c?.scenario ?? "");
      setPersonality(c?.personality ?? "");
      setIllustratorTag(c?.imageGenerationConfiguration?.illustratorTag ?? "");
      setIllustrationMapOutfits(
        (c?.imageGenerationConfiguration?.illustrationMapOutfits ?? []).map((e) => ({
          outfit: (e.outfit ?? "clothed") as IllustrationOutfitEntry["outfit"],
          illustratorPromptInjection: e.illustratorPromptInjection ?? "",
        }))
      );
      setSheetKey(k => k + 1);
    } catch (err) {
      console.error("CharacterCard import error:", err);
      setOperationError(true);
    } finally {
      setIsSaving(false);
      e.target.value = "";
    }
  };

  const handleDelete = async () => {
    if (!activeModule?.selectedCharacterId || isSaving) return;
    setIsSaving(true);
    setOperationError(false);
    try {
      const response = await deleteFromServerApiAsync(`api/characters/${activeModule.selectedCharacterId}`);
      const serverApiException = response as ServerApiExceptionResponseDto | null;
      if (!response || serverApiException?.message) {
        console.error(`Deletion failed. [${JSON.stringify(serverApiException)}]`);
        setOperationError(true);
      } else {
        navigateTo({ moduleName: "characters" } as SharedContextType);
      }
    } catch (error) {
      console.error("Deletion character error:", error);
      setOperationError(true);
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <div className={styles.characterDetailsComponent}>
      {isNetworkDown ? (
        <div className={styles.networkDownContainer}>
          <AiOutlineDisconnect className={styles.networkDownIcon} />
          <label>CohesiveRP backend is unreachable</label>
        </div>
      ) : (
        isLoadingCharacterDetails ? (
          <ImSpinner2 className={styles.loadingCharacterDetailsSpinner} />
        ) : (
          <div className={styles.characterDetailsWrapper}>
            <div className={styles.characterDetailsContainer}>
              <div className={styles.characterHeaderContainer}>
                {activeChatModule?.activeModule?.hideAvatars !== true && (
                  <div className={styles.characterAvatarContainer}>
                    <img src={GetAvatarPathFromCharacterName(characterResponse?.character?.name ?? "")} alt="dev/Placeholder.png" onError={(e) => {
                      e.currentTarget.onerror = null;
                      e.currentTarget.src = GetFallbackEmpty();
                    }} />
                  </div>
                )}
                <div className={styles.characterHeaderRightSideContainer}>
                  <textarea
                    className={styles.characterName}
                    value={characterName}
                    onChange={(e) => setCharacterName(e.target.value)}
                  />
                  <label className={styles.characterId}>{characterResponse?.character?.characterId ?? ""}</label>
                  <div className={styles.characterChatsDetailsContainer}>
                    <label className={styles.characterChatsDetailsChatsLabel}>Chats</label>
                    {isLoadingChatsDetails ? (
                      <ImSpinner2 className={styles.loadingChatsDetailsSpinner} />
                    ) : (
                      <div ref={chatsContainerRef} className={styles.chatsContainer}>
                        <div className={styles.chatAddNewChatContainer} onClick={async () => await handleCreateNewChatClick()}>
                          <MdAddBox className={styles.chatAddNewChatBtn} />
                        </div>
                        {chatsDetailsResponse?.chats?.map((chat, index) => (
                          <div key={index} className={styles.chatItem}>
                            <div className={styles.chatAvatarContainer} onClick={async () => await handleSpecificChatClick(chat)}>
                              <img src={GetAvatarPathFromChatId(chat.chatId, activeChatModule?.activeModule?.hideAvatars ?? false)} alt="Avatar" onError={(e) => {
                                e.currentTarget.onerror = null;
                                e.currentTarget.src = GetFallbackEmpty();
                              }} />
                            </div>
                            <label className={styles.chatFootLabel}>{FormatDateTimeToMinutes(chat.lastActivityDateTime) ?? ""}</label>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                </div>
              </div>

              {/* ── Tab bar ── */}
              <div className={styles.tabBar}>
                <button
                  className={`${styles.tabButton} ${activeTab === "info" ? styles.tabButtonActive : ""}`}
                  onClick={() => setActiveTab("info")}
                >
                  Info
                </button>
                <button
                  className={`${styles.tabButton} ${activeTab === "links" ? styles.tabButtonActive : ""}`}
                  onClick={() => setActiveTab("links")}
                >
                  Links
                </button>
                <button
                  className={`${styles.tabButton} ${activeTab === "sheet" ? styles.tabButtonActive : ""}`}
                  onClick={() => setActiveTab("sheet")}
                >
                  Character Sheet
                </button>
                {activeChatModule?.activeModule?.hideAvatars !== true && (
                  <button
                    className={`${styles.tabButton} ${activeTab === "illustration" ? styles.tabButtonActive : ""}`}
                    onClick={() => setActiveTab("illustration")}
                  >
                    Illustration
                  </button>
                )}
              </div>

              {/* ── Tab content ── */}
              <div className={styles.characterDetailsBody}>
                {activeTab === "info" && (
                  <>
                    {/* ── JSON export / import ── */}
                    <div className={styles.jsonActionsContainer}>
                      <button className={styles.jsonActionButton} onClick={handleExportCharacterCard} disabled={isSaving} title="Export CharacterCard">
                        Export CharacterCard
                      </button>
                      <button className={styles.jsonActionButton} onClick={() => importCharacterCardRef.current?.click()} disabled={isSaving} title="Import CharacterCard (PNG)">
                        Import CharacterCard
                      </button>
                      <input ref={importCharacterCardRef} type="file" accept="image/png,.png" className={styles.hiddenFileInput} onChange={handleImportCharacterCard} />
                    </div>

                    <div className={styles.characterDescriptionContainer}>
                      <div className={styles.descriptionLabelRow}>
                        <div className={styles.labelWithBadge}>
                          <label className={styles.characterDescriptionLabel}>Description</label>
                          {refinementBadge("Description")}
                        </div>
                        <label className={styles.checkboxLabel}>
                          <input
                            type="checkbox"
                            className={styles.arcaneCheckbox}
                            checked={includeDescriptionInPrompt}
                            onChange={(e) => setIncludeDescriptionInPrompt(e.target.checked)}
                          />
                          <span className={styles.checkboxCustom} />
                          <span className={styles.checkboxText}>Include in prompt (description, personality, scenario)</span>
                        </label>
                      </div>
                      <textarea
                        className={styles.characterDescription}
                        disabled={isRefining("Description")}
                        value={characterDescription}
                        onChange={(e) => setCharacterDescription(e.target.value)}
                      />
                    </div>

                    <div className={styles.characterPersonalityContainer}>
                      <div className={styles.labelWithBadge}>
                        <label className={styles.characterPersonalityLabel}>Personality (injected in main prompt with the description)</label>
                        {refinementBadge("Personality")}
                      </div>
                      <textarea
                        className={styles.characterPersonality}
                        disabled={isRefining("Personality")}
                        value={personality}
                        onChange={(e) => setPersonality(e.target.value)}
                      />
                    </div>

                    <div className={styles.characterScenarioContainer}>
                      <div className={styles.labelWithBadge}>
                        <label className={styles.characterScenarioLabel}>Scenario (injected in main prompt with the description)</label>
                        {refinementBadge("Scenario")}
                      </div>
                      <textarea
                        className={styles.characterScenario}
                        disabled={isRefining("Scenario")}
                        value={scenario}
                        onChange={(e) => setScenario(e.target.value)}
                      />
                    </div>

                    <div className={styles.characterConciseDescriptionContainer}>
                      <div className={styles.labelWithBadge}>
                        <label className={styles.characterConciseDescriptionLabel}>Concise Description (always injected in main prompt as this character's description)</label>
                        {refinementBadge("ConciseDescription")}
                      </div>
                      <textarea
                        className={styles.characterConciseDescription}
                        disabled={isRefining("ConciseDescription")}
                        value={conciseDescription}
                        onChange={(e) => setConciseDescription(e.target.value)}
                      />
                    </div>

                    <div className={styles.characterTagsContainer}>
                      <label className={styles.characterTagsLabel}>Tags</label>
                      <textarea className={styles.characterTags} value={tags?.join(",")} onChange={(e) => setTags(e.target.value?.split(",")?.map(t => t.trim()))} />
                    </div>

                    <div className={styles.characterFirstMessageContainer}>
                      <div className={styles.labelWithBadge}>
                        <label className={styles.characterFirstMessageLabel}>First Message</label>
                        {refinementBadge("FirstMessage")}
                      </div>
                      <textarea className={styles.characterFirstMessage} disabled={isRefining("FirstMessage")} value={firstMessage} onChange={(e) => setFirstMessage(e.target.value)} />
                    </div>

                    {alternateGreetings.map((greeting, index) => (
                      <div className={styles.characterFirstMessageContainer} key={index}>
                        <div className={styles.descriptionLabelRow}>
                          <div className={styles.labelWithBadge}>
                            <label className={styles.characterFirstMessageLabel}>Greeting {index + 1}</label>
                            {refinementBadge("Greeting", index.toString())}
                          </div>
                          <button
                            type="button"
                            className={styles.jsonActionButton}
                            disabled={isRefining("Greeting")}
                            onClick={() => setAlternateGreetings((prev) => prev.filter((_, i) => i !== index))}
                          >
                            Remove
                          </button>
                        </div>
                        <textarea
                          className={styles.characterFirstMessage}
                          disabled={isRefining("Greeting", index.toString())}
                          value={greeting}
                          onChange={(e) => setAlternateGreetings((prev) => prev.map((g, i) => i === index ? e.target.value : g))}
                        />
                      </div>
                    ))}
                    <button type="button" className={styles.jsonActionButton} onClick={() => setAlternateGreetings((prev) => [...prev, ""])}>
                      Add greeting
                    </button>

                    <div className={styles.characterCreatorContainer}>
                      <label className={styles.characterCreatorLabel}>Creator</label>
                      <textarea className={styles.characterCreator} value={creator} onChange={(e) => setCreator(e.target.value)} />
                    </div>

                    <div className={styles.characterCreatorNotesContainer}>
                      <label className={styles.customLabel}>Creator Notes</label>
                      <textarea className={styles.characterCreatorNotes} value={creatorNotes} onChange={(e) => setCreatorNotes(e.target.value)} />
                    </div>
                  </>
                )}

                {activeTab === "links" && (
                  <CharacterLinksComponent key={activeModule.selectedCharacterId} characterId={activeModule.selectedCharacterId} />
                )}

                {activeTab === "sheet" && (
                  <CharacterSheetComponent key={sheetKey} characterId={activeModule.selectedCharacterId} personaId={null} />
                )}

                {activeTab === "illustration" && activeChatModule?.activeModule?.hideAvatars !== true && (
                  <IllustrationComponent
                    characterId={activeModule.selectedCharacterId}
                    characterResponse={characterResponse}
                    setCharacterResponse={setCharacterResponse}
                    illustratorTag={illustratorTag}
                    setIllustratorTag={setIllustratorTag}
                    illustrationMapOutfits={illustrationMapOutfits}
                    setIllustrationMapOutfits={setIllustrationMapOutfits}
                    setOperationError={setOperationError}
                  />
                )}
              </div>
            </div>

            {/* Save / Delete shown on info and illustration tabs */}
            {(activeTab === "info" || activeTab === "illustration") && (
              <>
                <div className={styles.operationsButtons}>
                  {activeTab === "info" && (
                    <button className={styles.deleteButton} onClick={handleDelete} disabled={isSaving}>
                      {isSaving ? <ImSpinner2 className={styles.saveSpinner} /> : "Delete"}
                    </button>
                  )}
                  <button className={styles.saveButton} onClick={handleSave} disabled={isSaving}>
                    {isSaving ? <ImSpinner2 className={styles.saveSpinner} /> : "Save"}
                  </button>
                </div>
                {operationError && (
                  <label className={styles.saveErrorLabel}>Failed to save/delete. Please try again.</label>
                )}
              </>
            )}
          </div>
        )
      )}
    </div>
  );
}
