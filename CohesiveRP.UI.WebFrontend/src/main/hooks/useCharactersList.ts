import { useEffect, useState } from "react";
import { getFromServerApiAsync } from "../../utils/http/HttpRequestHelper";
import type { ServerApiExceptionResponseDto } from "../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import type { CharactersResponseDto } from "../../ResponsesDto/characters/CharactersResponseDto";
import type { CharacterResponse } from "../../ResponsesDto/characters/CharacterResponse";

/**
 * Fetches every character once when the calling component mounts (nothing is fetched when isEnabled is false).
 * The list is empty (and isLoading false) when the call fails.
 */
export function useCharactersList(isEnabled: boolean = true) {
  const [characters, setCharacters] = useState<CharacterResponse[]>([]);
  const [isLoading, setIsLoading] = useState(isEnabled);

  useEffect(() => {
    if (!isEnabled) return;

    let cancelled = false;

    const fetchCharacters = async () => {
      try {
        const response = await getFromServerApiAsync<CharactersResponseDto>(`api/characters`);
        const serverApiException = response as ServerApiExceptionResponseDto | null;
        if (!response || response.code != 200 || serverApiException?.message) {
          console.error(`Failed to fetch available characters. [${JSON.stringify(serverApiException)}]`);
          return;
        }

        if (!cancelled) setCharacters(response.characters ?? []);
      } catch (error) {
        console.error("Fetch available characters error:", error);
      } finally {
        if (!cancelled) setIsLoading(false);
      }
    };

    fetchCharacters();
    return () => { cancelled = true; };
  }, [isEnabled]);

  return { characters, isLoading };
}
