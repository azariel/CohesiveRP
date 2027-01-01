import { useCallback, useEffect, useRef, useState } from "react";
import { getFromServerApiAsync } from "../../utils/http/HttpRequestHelper";
import type { ServerApiExceptionResponseDto } from "../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import type { BackgroundQueriesResponseDto } from "../../ResponsesDto/chat/BackgroundQueriesResponseDto";
import type { BackgroundQuery } from "../../ResponsesDto/chat/BusinessObjects/BackgroundQuery";

const POLL_INTERVAL_MS = 5000;
// Faster while a query runs, to move the progress bars.
// TODO: expose both intervals in the settings.
const RUNNING_POLL_INTERVAL_MS = 3000;

// Anything non-terminal is still active, including the two "final instruction" statuses:
// stopping on those would leave their pill on screen after the backend completed them.
const isActiveStatus = (status: string) => status !== "Completed" && status !== "Error";
const isRunningStatus = (status: string) => status === "InProgress" || status === "ProcessingFinalInstruction";

/**
 * Generic poller for a chat's background queries. Polls for as long as at least one
 * query is not Completed/Error (every 3s when one is running, else 5s), then stops. `triggerPoll` forces an
 * immediate fetch and (re)starts the interval if needed — used both for the
 * "poll once on load/refresh" case and the "start polling right after send" case.
 *
 * `ready` gates the very first fetch — pass false until it's safe to query
 * (e.g. until the initial hot-messages fetch has landed), to avoid racing other
 * effects that also mutate chat state on load.
 */
export function useBackgroundQueriesPoller(chatId: string | undefined, ready: boolean) {
  const [queries, setQueries] = useState<BackgroundQuery[]>([]);
  const [isLoadingInitial, setIsLoadingInitial] = useState(true);
  const [networkError, setNetworkError] = useState(false);
  const intervalRef = useRef<ReturnType<typeof setInterval> | null>(null);
  const intervalMsRef = useRef(POLL_INTERVAL_MS);
  const chatIdRef = useRef(chatId);
  chatIdRef.current = chatId;

  const stopPolling = useCallback(() => {
    if (intervalRef.current) {
      clearInterval(intervalRef.current);
      intervalRef.current = null;
    }
  }, []);

  const fetchOnce = useCallback(async () => {
    const currentChatId = chatIdRef.current;
    if (!currentChatId)
      return;

    const response = await getFromServerApiAsync<BackgroundQueriesResponseDto>(
      `api/backgroundQueries?chatId=${currentChatId}`
    );

    const serverApiException = response as ServerApiExceptionResponseDto | null;
    if (!response || response.code !== 200 || serverApiException?.message) {
      console.error(`Fetching background queries failed. Error Code:[${response?.code}], Message: [${serverApiException?.message}].`);
      setNetworkError(true);
      return;
    }

    setNetworkError(false);
    setIsLoadingInitial(false);

    const receivedAtMs = Date.now();
    const fetched = (response.queries ?? []).map((q) => ({ ...q, startedAtMs: receivedAtMs - q.ageMs }));
    setQueries(fetched);

    if (fetched.some((q) => isActiveStatus(q.status))) {
      const intervalMs = fetched.some((q) => isRunningStatus(q.status)) ? RUNNING_POLL_INTERVAL_MS : POLL_INTERVAL_MS;
      if (!intervalRef.current || intervalMsRef.current !== intervalMs) {
        stopPolling();
        intervalMsRef.current = intervalMs;
        intervalRef.current = setInterval(fetchOnce, intervalMs);
      }
    } else {
      stopPolling();
    }
  }, [stopPolling]);

  useEffect(() => {
    if (!chatId || !ready)
      return;

    fetchOnce();
    return () => stopPolling();
  }, [chatId, ready, fetchOnce, stopPolling]);

  const triggerPoll = useCallback(() => {
    fetchOnce();
  }, [fetchOnce]);

  return { queries, isLoadingInitial, networkError, triggerPoll };
}