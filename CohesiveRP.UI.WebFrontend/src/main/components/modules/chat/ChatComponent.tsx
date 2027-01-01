import styles from "./ChatComponent.module.css";
import { Fragment, useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import ChatMessageComponent from "./message/ChatMessageComponent";
import UserInputComponent from "./userInput/UserInputComponent";
import { deleteFromServerApiAsync, getFromServerApiAsync, postToServerApiAsync, putToServerApiAsync } from "../../../../utils/http/HttpRequestHelper";
import type { ChatMessagesResponseDto } from "../../../../ResponsesDto/chat/ChatMessagesResponseDto";
import type { ServerApiExceptionResponseDto } from "../../../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import BackgroundQueriesStatusComponent from "./backgroundQueriesStatus/BackgroundQueriesStatusComponent";
import { useBackgroundQueriesPoller } from "../../../hooks/useBackgroundQueriesPoller";
import { useGreetingSelector } from "../../../hooks/useGreetingSelector";
import { useReplyTurn } from "../../../hooks/useReplyTurn";

/* Store */
import { sharedContext } from '../../../../store/AppSharedStoreContext';
import type { SharedContextChatType } from "../../../../store/SharedContextChatType";
import { useChatDiceRolls, useChatMessages } from "../../../../store/MessagesStoreContext";
import DiceRollsComponent from "./diceRoll/DiceRollsComponent";
import ReplyEtaComponent from "./replyEta/ReplyEtaComponent";
import SceneTrackerComponent from "./sceneTracker/SceneTrackerComponent";
import ChatRollsComponent from "./chatRolls/ChatRollsComponent";
import InteractiveUserInputComponent from "./interactiveUserInput/InteractiveUserInputComponent";
import MobileAvatarBannerComponent from "./mobileAvatarBanner/MobileAvatarBannerComponent";
import CharacterSheetInstancesSelectionComponent from "./characterSheetInstancesSelection/CharacterSheetInstancesSelectionComponent";
import CharacterSheetInstanceComponent from "./characterSheetInstances/CharacterSheetInstanceComponent";

import type { ChatMessageResponseDto } from "../../../../ResponsesDto/chat/ChatMessageResponseDto";
import { TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY } from "../../../Constants";

export default function ChatComponent() {
  const messagesRef = useRef<HTMLDivElement>(null);
  const { activeModule, setActiveModule } = sharedContext<SharedContextChatType>();
  const [messages, setMessages] = useChatMessages(activeModule?.chatId);
  const didComponentMountAlready = useRef(false);
  const [diceRolls] = useChatDiceRolls(activeModule?.chatId);

const {
    queries: backgroundQueries,
    isLoadingInitial: backgroundQueriesLoadingInitial,
    networkError: backgroundQueriesNetworkError,
    triggerPoll: triggerBackgroundQueriesPoll,
  } = useBackgroundQueriesPoller(activeModule?.chatId, !!activeModule?.hotMessagesLoaded);

  /* Which character's instance is open, when the header has switched us into
     the character-sheets sub-view. Local state: doesn't need to survive
     leaving the chat, and resets whenever the sub-view itself changes. */
  const [selectedInstanceCharacter, setSelectedInstanceCharacter] = useState<{ characterId: string; characterName: string } | null>(null);

  useEffect(() => {
    if (activeModule?.chatSubView !== "characterSheetInstances") {
      setSelectedInstanceCharacter(null);
    }
  }, [activeModule?.chatSubView]);

  useEffect(() => {
    if (didComponentMountAlready.current)
        return;

    didComponentMountAlready.current = true;

    setActiveModule((prev) => prev ? { ...prev, latestPlayerDescription: undefined } : prev);

    const fetchData = async () => {
      try {
        if(!activeModule?.chatId) {
          console.error(`Couldn't load chat. ChatId was undefined.`);
          return;
        }

        const response: ChatMessagesResponseDto | null = await getFromServerApiAsync<ChatMessagesResponseDto>(`api/chat/${activeModule.chatId}/messages/hot`);
        
        let serverApiException = response as ServerApiExceptionResponseDto | null;
        if (!response || response.code != 200 || serverApiException?.message) {
          console.error(`Call to fetch specific chat messages failed. [${JSON.stringify(serverApiException)}]`);
          return;
        }

        setMessages(() => response.messages ?? []);
        setActiveModule((prev) => prev ? { ...prev, nbColdMessages: response.nbColdMessages, hotMessagesLoaded: true } : prev);

        console.log(`Specific chat messages fetched successfully.`);
        setTimeout(() => {
          if (messagesRef?.current)
            messagesRef.current.scrollTop = messagesRef.current.scrollHeight;
        }, 200);
      } catch (error) {
        console.error("Fetch messages error:", error);
      }
    };

    fetchData();
    
  }, []);

  useEffect(() => {
    if (messagesRef?.current)
    {
      messagesRef.current.scrollTop = messagesRef.current.scrollHeight;
    }
  }, []);

  const greetingSelector = useGreetingSelector(activeModule?.chatId, messages, setMessages, activeModule?.nbColdMessages ?? 0);

  const handleSaveMessage = async (messageId: string, newContent: string) => {
    const updatedMessage = messages.find((m) => m.messageId === messageId);
    if (!updatedMessage)
      return;
  
    const payload = { ...updatedMessage, content: newContent };

    setMessages((prev) => prev.map((m) => m.messageId === messageId ? payload : m));

    updatedMessage.content = newContent;
    const response = await putToServerApiAsync(`api/chat/${activeModule.chatId}/messages/${messageId}`, updatedMessage);
    const serverApiException = response as ServerApiExceptionResponseDto | null;
    if (!response || serverApiException?.message) {
      console.error(`Updating message failed. [${JSON.stringify(serverApiException)}]`);
    }
  };

  const handleSwipeMessage = async (chatId: string, messageId: string) => {
  const targetMessage = messages.find((m) => m.messageId === messageId);
  if (!targetMessage)
    return;

  const payload = { chatId, messageId };
  const response = await postToServerApiAsync<ChatMessageResponseDto>(`api/chat/${activeModule.chatId}/messages/${messageId}/swipe`, payload);

  const serverApiException = response as ServerApiExceptionResponseDto | null;
  if (!response || response.code !== 200 || serverApiException?.message) {
    console.error(`Swiping message failed. [${JSON.stringify(serverApiException)}]`);
    return;
  }

  setMessages((prev) =>
    prev.map((m) =>
      m.messageId === messageId
        ? {
            messageId: TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY,
            content: "...",
            thinkingContent: "",
            createdAtUtc: null,
            sourceType: 1,
            messageIndex: targetMessage.messageIndex,
            summarized: false,
            characterAvatars: [],
            characterId: null,
            characterName: "",
            personaId: null,
            personaName: "",
          }
        : m
    )
  );

  setActiveModule((prev) =>
    prev ? { ...prev, mainQueryId: response.mainQueryId, latestPlayerDescription: undefined } : prev
  );

  // The poller stops when idle: restart it to follow the regeneration.
  triggerBackgroundQueriesPoll();
};

  const handleDeleteMessage = async (messageId: string) => {
    const response = await deleteFromServerApiAsync(`api/chat/${activeModule.chatId}/messages/${messageId}`);
    const serverApiException = response as ServerApiExceptionResponseDto | null;
    if (!response || serverApiException?.message) {
      console.error(`Deleting message failed. [${JSON.stringify(serverApiException)}]`);
    } else {
      setMessages((prev) => prev.filter((m) => m.messageId !== messageId));
    }
  };

  const replyTurn = useReplyTurn(backgroundQueries, activeModule?.mainQueryId);

  return (
    <main className={styles.chatComponent}>
      {/* Portal: the compact view must also cover the modals, which render in document.body. */}
      {createPortal(
        <div className={styles.compactView}>
          <BackgroundQueriesStatusComponent queries={backgroundQueries} />
        </div>,
        document.body
      )}
      {activeModule?.chatSubView === "characterSheetInstances" && activeModule?.chatId ? (
        <div className={styles.chatSubViewContainer}>
          {selectedInstanceCharacter ? (
            <CharacterSheetInstanceComponent
              characterId={selectedInstanceCharacter.characterId}
              chatId={activeModule.chatId}
              characterName={selectedInstanceCharacter.characterName}
              onBack={() => setSelectedInstanceCharacter(null)}
            />
          ) : (
            <CharacterSheetInstancesSelectionComponent
              chatId={activeModule.chatId}
              onSelectCharacter={(characterId, characterName) =>
                setSelectedInstanceCharacter({ characterId, characterName })
              }
            />
          )}
        </div>
      ) : (
        <div className={styles.messagesContainer} ref={messagesRef}>
          <DiceRollsComponent rolls={diceRolls} afterMessageId={null} />
          {messages.length > 0 ? (
            messages.map((message, index) => {
              const isLastMessage = index === messages.length - 1;

              return (
                <Fragment key={message.messageId}>
                  {messages.length > 1 && isLastMessage && (
                    <>
                      <MobileAvatarBannerComponent />
                      <SceneTrackerComponent />
                    </>
                  )}

                  <ChatMessageComponent
                    message={message}
                    chatId={activeModule?.chatId}
                    isLastMessage={isLastMessage}
                    enableDeleteBtn={isLastMessage && message.messageId !== TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY}
                    enableSwipeBtn={isLastMessage && messages.length > 1 && message.messageId !== TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY}
                    greetingSelector={message.messageId === greetingSelector.messageId ? greetingSelector : undefined}
                    isEditable={!message.summarized && index >= messages.length - 3}
                    onSave={handleSaveMessage}
                    onSwipe={handleSwipeMessage}
                    onDelete={handleDeleteMessage}
                    avatarFooter={
                      message.messageId === TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY && replyTurn
                        ? <ReplyEtaComponent messages={messages} turn={replyTurn} />
                        : undefined
                    }
                  />
                  <DiceRollsComponent rolls={diceRolls} afterMessageId={message.messageId} />
                </Fragment>
              );
            })
          ) : (
            <p />
          )}
          {activeModule?.chatId ? (
          <div className={styles.userInputContainer}>
            <InteractiveUserInputComponent
              chatId={activeModule.chatId}
              refreshToken={activeModule?.interactiveInputRefreshToken}
            />
            <ChatRollsComponent sceneTrackerRefreshToken={activeModule?.sceneTrackerRefreshToken} />
            <BackgroundQueriesStatusComponent queries={backgroundQueries} />
            <UserInputComponent
              messagesRef={messagesRef}
              backgroundQueries={backgroundQueries}
              backgroundQueriesLoadingInitial={backgroundQueriesLoadingInitial}
              backgroundQueriesNetworkError={backgroundQueriesNetworkError}
              triggerBackgroundQueriesPoll={triggerBackgroundQueriesPoll}
            />
          </div>
          ):(
            <p>Chat not found.</p>
          )}
        </div>
      )}
    </main>
  );
}