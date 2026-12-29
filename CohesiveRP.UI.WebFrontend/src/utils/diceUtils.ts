import type { ChatMessage } from "../ResponsesDto/chat/BusinessObjects/ChatMessage";

// Frontend-only: never sent to the backend and lost on page refresh.
interface DiceRoll {
  id: number;
  sides: number;
  value: number;
  // The message the roll is displayed after. Null: before the first message.
  afterMessageId: string | null;
}

const DICE_SIDES = [20, 12, 10, 8, 6, 4];

const rollDie = (sides: number) => Math.floor(Math.random() * sides) + 1;

/**
 * Keeps each roll at its location when its anchor message leaves the list:
 * a replaced message (temporary reply, swipe) passes the roll to its replacement,
 * a deleted message passes it to the preceding message.
 */
function reanchorDiceRolls(rolls: DiceRoll[], previousMessages: ChatMessage[], nextMessages: ChatMessage[]): DiceRoll[] {
  if (rolls.length === 0)
    return rolls;

  return rolls.map((roll) => {
    if (roll.afterMessageId === null || nextMessages.some((m) => m.messageId === roll.afterMessageId))
      return roll;

    const previousIndex = previousMessages.findIndex((m) => m.messageId === roll.afterMessageId);
    if (previousIndex < 0)
      return roll;

    const precedingId = previousMessages[previousIndex - 1]?.messageId ?? null;
    const precedingIndex = nextMessages.findIndex((m) => m.messageId === precedingId);

    // Both messages left the list (hot messages trim): the roll is no longer visible.
    if (precedingId !== null && precedingIndex < 0)
      return roll;

    const occupant = nextMessages[precedingIndex + 1];
    const isReplacement = !!occupant && !previousMessages.some((m) => m.messageId === occupant.messageId);
    return { ...roll, afterMessageId: isReplacement ? occupant.messageId : precedingId };
  });
}

export { DICE_SIDES, rollDie, reanchorDiceRolls };
export type { DiceRoll };
