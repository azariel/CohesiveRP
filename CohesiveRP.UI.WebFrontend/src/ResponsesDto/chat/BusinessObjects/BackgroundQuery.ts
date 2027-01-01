type BackgroundQueryStatus =
    | "Pending"
    | "InProgress"
    | "ProcessedWaitingForFinalInstruction"
    | "ProcessingFinalInstruction"
    | "Completed"
    | "Error";

// Only sent while the inference server works on the query.
interface QueryProgress {
    phase : "prompt" | "generation" | "waiting",
    percent : number | null, // 1-99, null when there is no history to compare with
    elapsedMs : number,
}

interface BackgroundQuery {
    progress? : QueryProgress | null,
    priority : number,
    content : string
    createdAtUtc : string,
    ageMs : number, // time since creation, measured by the server
    startedAtMs? : number, // creation time on the UI clock, set by the poller
    linkedId : string,
    backgroundQueryId : string,
    dependenciesTags : string[],
    tags : string[],
    status : BackgroundQueryStatus,
    startFocusedGenerationDateTimeUtc : string,
    endFocusedGenerationDateTimeUtc : string,
}

export type {
    BackgroundQuery,
    QueryProgress,
    BackgroundQueryStatus
};