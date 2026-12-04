import { useEffect, useMemo, useState } from "react";
import { getFromServerApiAsync, putToServerApiAsync } from "../../utils/http/HttpRequestHelper";
import { normalizeForComparison, resolveMacros } from "../../utils/macrosUtils";
import type { ChatMessage } from "../../ResponsesDto/chat/BusinessObjects/ChatMessage";
import type { ChatMessageResponseDto } from "../../ResponsesDto/chat/ChatMessageResponseDto";
import type { CharacterResponse } from "../../ResponsesDto/characters/CharacterResponse";
import type { CharacterResponseDto } from "../../ResponsesDto/characters/CharacterResponseDto";

interface GreetingSelector {
  messageId: string | undefined;
  index: number;
  count: number;
  isSwitching: boolean;
  // Moves to the previous (-1) or next (1) greeting, wrapping around.
  switchGreeting: (offset: number) => Promise<void>;
}

/**
 * Lets the user cycle the very first message of a chat (an AI message alone, nothing archived) through the
 * character's greetings: the first message, then the alternate greetings (blank and duplicated ones are skipped).
 * Each switch PUTs the raw greeting on the message. The current index is the greeting matching the message text,
 * or 0 when none does (the message was edited).
 */
export function useGreetingSelector(
  chatId: string | undefined,
  messages: ChatMessage[],
  updateMessages: (updater: (prev: ChatMessage[]) => ChatMessage[]) => void,
  nbColdMessages: number
): GreetingSelector {
  const message = messages.length === 1 && messages[0].sourceType !== 0 && nbColdMessages === 0 ? messages[0] : undefined;
  const characterId = message?.characterId;
  const [character, setCharacter] = useState<CharacterResponse | null>(null);
  const [isSwitching, setIsSwitching] = useState(false);

  useEffect(() => {
    if (!characterId) {
      setCharacter(null);
      return;
    }

    let isCancelled = false;
    const fetchCharacter = async () => {
      const response = await getFromServerApiAsync<CharacterResponseDto>(`api/characters/${characterId}`);
      if (isCancelled || !response || response.code !== 200) return;
      setCharacter(response.character ?? null);
    };

    fetchCharacter();
    return () => { isCancelled = true; };
  }, [characterId]);

  const characterName = message?.characterName ?? character?.name ?? "";
  const userName = message?.personaName ?? "User";
  const greetings = useMemo(() => {
    const seen = new Set<string>();
    const list: { raw: string; key: string }[] = [];
    for (const raw of [character?.firstMessage, ...(character?.alternateGreetings ?? [])]) {
      if (!raw || !raw.trim()) continue;

      const key = normalizeForComparison(resolveMacros(raw, characterName, userName));
      if (seen.has(key)) continue;

      seen.add(key);
      list.push({ raw, key });
    }
    return list;
  }, [character, characterName, userName]);

  const matchedIndex = greetings.findIndex((g) => g.key === normalizeForComparison(message?.content ?? ""));
  const index = matchedIndex >= 0 ? matchedIndex : 0;

  const switchGreeting = async (offset: number) => {
    if (!message || isSwitching || greetings.length < 2) return;

    const raw = greetings[(index + offset + greetings.length) % greetings.length].raw;
    setIsSwitching(true);
    try {
      // The raw greeting is stored: the backend resolves its macros whenever it serves the message
      const response = await putToServerApiAsync<ChatMessageResponseDto>(`api/chat/${chatId}/messages/${message.messageId}`, { ...message, content: raw });
      if (!response?.messageObj) {
        console.error(`Switching greeting failed. [${JSON.stringify(response)}]`);
        return;
      }

      updateMessages((prev) => prev.map((m) => m.messageId === message.messageId ? { ...m, content: response.messageObj.content } : m));
    } finally {
      setIsSwitching(false);
    }
  };

  return { messageId: message?.messageId, index, count: greetings.length, isSwitching, switchGreeting };
}

export type { GreetingSelector };
