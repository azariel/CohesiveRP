import { useState } from "react";
import type { BackgroundQuery } from "../../ResponsesDto/chat/BusinessObjects/BackgroundQuery";

export interface ReplyTurn {
  queryId: string;
  createdAtUtc: string; // server clock
  startedAtMs: number; // UI clock
}

/**
 * Start of the reply turn being tracked. Remembered because the 'main' query leaves the list
 * while the steps after it still run.
 */
export function useReplyTurn(queries: BackgroundQuery[], mainQueryId: string | null | undefined) {
  const [turn, setTurn] = useState<ReplyTurn | null>(null);
  const mainQuery = queries.find((q) => q.backgroundQueryId === mainQueryId);

  if (mainQuery?.startedAtMs !== undefined && turn?.queryId !== mainQuery.backgroundQueryId)
    setTurn({ queryId: mainQuery.backgroundQueryId, createdAtUtc: mainQuery.createdAtUtc, startedAtMs: mainQuery.startedAtMs });

  // Never the turn of a previous reply.
  return turn && turn.queryId === mainQueryId ? turn : null;
}
