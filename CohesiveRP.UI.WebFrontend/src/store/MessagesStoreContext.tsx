import { createContext, useContext, useRef, useState } from "react";
import type { ReactNode } from "react";
import type { ChatMessage } from "../ResponsesDto/chat/BusinessObjects/ChatMessage";
import { reanchorDiceRolls, rollDie } from "../utils/diceUtils";
import type { DiceRoll } from "../utils/diceUtils";

type MessagesMap = Record<string, ChatMessage[]>;

// One state object: a message update and the roll re-anchoring it causes apply together.
type StoreState = {
  messages: MessagesMap;
  diceRolls: Record<string, DiceRoll[]>;
};

type MessagesStoreType = {
  getMessages: (chatId: string) => ChatMessage[];
  setMessages: (chatId: string, updater: (prev: ChatMessage[]) => ChatMessage[]) => void;
  getDiceRolls: (chatId: string) => DiceRoll[];
  addDiceRoll: (chatId: string, sides: number) => void;
};

const MessagesStoreContext = createContext<MessagesStoreType | null>(null);

export const MessagesStoreProvider = ({ children }: { children: ReactNode }) => {
  const [store, setStore] = useState<StoreState>({ messages: {}, diceRolls: {} });
  const nextDiceRollId = useRef(0);

  const getMessages = (chatId: string): ChatMessage[] =>
    store.messages[chatId] ?? [];

  const setMessages = (chatId: string, updater: (prev: ChatMessage[]) => ChatMessage[]) =>
    setStore((prev) => {
      const previousMessages = prev.messages[chatId] ?? [];
      const nextMessages = updater(previousMessages);
      return {
        messages: { ...prev.messages, [chatId]: nextMessages },
        diceRolls: { ...prev.diceRolls, [chatId]: reanchorDiceRolls(prev.diceRolls[chatId] ?? [], previousMessages, nextMessages) },
      };
    });

  const getDiceRolls = (chatId: string): DiceRoll[] =>
    store.diceRolls[chatId] ?? [];

  // Rolls after the last message of the chat.
  const addDiceRoll = (chatId: string, sides: number) => {
    // Generated outside the state updater, which React may run twice.
    const id = ++nextDiceRollId.current;
    const value = rollDie(sides);

    setStore((prev) => {
      const messages = prev.messages[chatId] ?? [];
      const roll: DiceRoll = { id, sides, value, afterMessageId: messages[messages.length - 1]?.messageId ?? null };
      return { ...prev, diceRolls: { ...prev.diceRolls, [chatId]: [...(prev.diceRolls[chatId] ?? []), roll] } };
    });
  };

  return (
    <MessagesStoreContext.Provider value={{ getMessages, setMessages, getDiceRolls, addDiceRoll }}>
      {children}
    </MessagesStoreContext.Provider>
  );
};

export function useMessagesStore() {
  const ctx = useContext(MessagesStoreContext);
  if (!ctx) throw new Error("useMessagesStore must be used within MessagesStoreProvider");
  return ctx;
}

// Convenience hook for a single chat — only re-renders when that chat's messages change
export function useChatMessages(chatId: string | undefined) {
  const { getMessages, setMessages } = useMessagesStore();
  const messages = chatId ? getMessages(chatId) : [];
  const update = (updater: (prev: ChatMessage[]) => ChatMessage[]) => {
    if (chatId) setMessages(chatId, updater);
  };
  return [messages, update] as const;
}

// Dice rolls of a single chat
export function useChatDiceRolls(chatId: string | undefined) {
  const { getDiceRolls, addDiceRoll } = useMessagesStore();
  const diceRolls = chatId ? getDiceRolls(chatId) : [];
  const roll = (sides: number) => {
    if (chatId) addDiceRoll(chatId, sides);
  };
  return [diceRolls, roll] as const;
}