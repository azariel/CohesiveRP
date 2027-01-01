import styles from "./ReplyEtaComponent.module.css";
import { useEffect, useState } from "react";
import type { ChatMessage } from "../../../../../ResponsesDto/chat/BusinessObjects/ChatMessage";
import type { ReplyTurn } from "../../../../hooks/useReplyTurn";
import { TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY } from "../../../../Constants";
import { FormatDateTimeDurationMinutesAndSeconds } from "../../../../../utils/DateUtils";
import { getUsualReplyDuration, isSwipeTurn } from "../../../../../utils/replyDurationUtils";

const TICK_MS = 500;

interface Props {
  messages: ChatMessage[];
  turn: ReplyTurn;
}

/** Time-based progress of the whole reply turn, compared with the previous AI replies. */
export default function ReplyEtaComponent({ messages, turn }: Props) {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const interval = setInterval(() => setNow(Date.now()), TICK_MS);
    return () => clearInterval(interval);
  }, []);

  const replyIndex = messages.findIndex((m) => m.messageId === TEMP_AI_REPLY_MESSAGE_ID_WHEN_GENERATING_MAIN_QUERY);
  const usual = getUsualReplyDuration(messages, isSwipeTurn(turn.createdAtUtc, messages[replyIndex - 1]));
  if (!usual)
    return null;

  const elapsedMs = Math.max(0, now - turn.startedAtMs);
  const percent = Math.min(99, Math.max(1, Math.floor((elapsedMs / usual.durationMs) * 100)));
  const remainingMs = usual.durationMs - elapsedMs;
  const label = remainingMs >= 1000 ? `~${FormatDateTimeDurationMinutesAndSeconds(remainingMs)} left` : "Almost there";

  return (
    <div className={styles.replyEta} title={`Estimated from the last ${usual.sampleCount} AI replies`}>
      <div className={styles.track} role="progressbar" aria-label="Reply progress" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent}>
        <div className={styles.fill} style={{ width: `${percent}%` }} />
      </div>
      <span className={styles.label}>{label}</span>
    </div>
  );
}
