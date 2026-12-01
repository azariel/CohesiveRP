interface CharacterCardRefinementResponse {
    characterCardRefinementQueryId: string,
    characterId: string,
    status: string, // Pending | Processing | Completed | Error
    tags: string[] | null, // field refined by this task (CharacterCardRefinementTaskTag name)
    metadata: string | null,
}

export type {
    CharacterCardRefinementResponse
};
