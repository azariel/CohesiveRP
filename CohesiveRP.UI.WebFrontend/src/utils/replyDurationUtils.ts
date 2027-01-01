import type { ChatMessage } from "../ResponsesDto/chat/BusinessObjects/ChatMessage";
import { TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY } from "../main/Constants";
import { ParseFocusedGenerationDate } from "./DateUtils";

const USER_SOURCE_TYPE = 0;
const AI_SOURCE_TYPE = 1;
// TODO: expose in the settings.
const MAX_SAMPLES = 10;
// Greetings and hand-written messages are saved with no generation time.
const MIN_GENERATION_MS = 1000;
// A send queues the reply right after saving the player message. A swipe comes after a whole reply.
const MAX_SEND_DELAY_MS = 10000;

/** A swipe re-runs 'main' and the steps after it, not the steps before it. */
function isSwipeTurn(turnStartUtc: string | undefined, previousMessage: ChatMessage | undefined) {
  if (previousMessage?.sourceType !== USER_SOURCE_TYPE)
    return false;

  const turnStart = ParseFocusedGenerationDate(turnStartUtc);
  const sentAt = ParseFocusedGenerationDate(previousMessage.endFocusedGenerationDateTimeUtc);
  return turnStart !== null && sentAt !== null && turnStart - sentAt > MAX_SEND_DELAY_MS;
}

function getDuration(startUtc: string | undefined, endUtc: string | undefined) {
  const start = ParseFocusedGenerationDate(startUtc);
  const end = ParseFocusedGenerationDate(endUtc);
  return start !== null && end !== null && end >= start ? end - start : null;
}

function getMedian(durations: (number | null)[]) {
  const samples = durations
    .filter((duration) => duration !== null)
    .slice(-MAX_SAMPLES)
    .sort((a, b) => a - b);

  if (samples.length === 0)
    return null;

  return { durationMs: samples[Math.floor(samples.length / 2)], sampleCount: samples.length };
}

/**
 * Usual duration of a reply turn: the sum of the median of each phase (before 'main', 'main', after 'main')
 * over the latest AI replies. A swipe skips the first phase. Null without any reply.
 */
function getUsualReplyDuration(messages: ChatMessage[], isSwipe: boolean) {
  const replies = messages
    .map((message, index) => ({ message: message, previousMessage: messages[index - 1] }))
    .filter(({ message }) => message.sourceType === AI_SOURCE_TYPE
      && message.messageId !== TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY
      && (getDuration(message.startFocusedGenerationDateTimeUtc, message.endFocusedGenerationDateTimeUtc) ?? 0) >= MIN_GENERATION_MS);

  const main = getMedian(replies.map(({ message }) => getDuration(message.startFocusedGenerationDateTimeUtc, message.endFocusedGenerationDateTimeUtc)));
  if (!main)
    return null;

  const after = getMedian(replies.map(({ message }) => getDuration(message.endFocusedGenerationDateTimeUtc, message.endPostGenerationDateTimeUtc)));
  let durationMs = main.durationMs + (after?.durationMs ?? 0);

  if (!isSwipe) {
    // Only replies to a send ran the steps before 'main'.
    const before = getMedian(replies
      .filter(({ message, previousMessage }) => previousMessage?.sourceType === USER_SOURCE_TYPE && !isSwipeTurn(message.startGenerationDateTimeUtc, previousMessage))
      .map(({ message }) => getDuration(message.startGenerationDateTimeUtc, message.startFocusedGenerationDateTimeUtc)));
    durationMs += before?.durationMs ?? 0;
  }

  return { durationMs: durationMs, sampleCount: main.sampleCount };
}

export { getUsualReplyDuration, isSwipeTurn };
