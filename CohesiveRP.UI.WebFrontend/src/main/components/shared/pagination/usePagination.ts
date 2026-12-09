import { useState } from "react";

/**
 * Client-side pagination of an in-memory list. The page goes back to 1 whenever `resetKey` changes
 * (a new search, a new filter...), and is clamped when the list shrinks.
 */
export function usePagination<T>(items: T[], pageSize: number, resetKey: string) {
  const [requestedPage, setRequestedPage] = useState(1);
  const [previousResetKey, setPreviousResetKey] = useState(resetKey);

  if (previousResetKey !== resetKey) {
    setPreviousResetKey(resetKey);
    setRequestedPage(1);
  }

  const totalPages = Math.max(1, Math.ceil(items.length / pageSize));
  const page = Math.min(requestedPage, totalPages);
  const start = (page - 1) * pageSize;

  return {
    page,
    totalPages,
    pageItems: items.slice(start, start + pageSize),
    setPage: setRequestedPage,
  };
}
