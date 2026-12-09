import { useEffect, useMemo, useState } from "react";
import { ImSpinner2 } from "react-icons/im";
import styles from "./CharacterLinksComponent.module.css";
import { getFromServerApiAsync, putToServerApiAsync } from "../../../../../utils/http/HttpRequestHelper";
import { sharedContext } from "../../../../../store/AppSharedStoreContext";
import type { SharedContextChatType } from "../../../../../store/SharedContextChatType";
import type { ServerApiExceptionResponseDto } from "../../../../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import type { CharacterLinksResponseDto } from "../../../../../ResponsesDto/characters/CharacterLinksResponseDto";
import { useCharactersList } from "../../../../hooks/useCharactersList";
import CharacterChipComponent from "../../../shared/characterChip/CharacterChipComponent";
import CharacterPickerModalComponent from "../../../shared/characterPicker/CharacterPickerModalComponent";

interface CharacterLinksProps {
  characterId: string;
}

/**
 * Links tab of a character: the characters that link to it (read-only) and the characters it links to.
 * The linked characters are added to every new chat created from this character, together with their own links.
 * Each change is saved as soon as it is made, and the lists are loaded again every time the tab opens.
 */
export default function CharacterLinksComponent({ characterId }: CharacterLinksProps) {
  const { activeModule } = sharedContext<SharedContextChatType>();
  const { characters, isLoading: isLoadingCharacters } = useCharactersList();
  const [linkedCharacterIds, setLinkedCharacterIds] = useState<string[]>([]);
  const [parentCharacterIds, setParentCharacterIds] = useState<string[]>([]);
  const [isLoadingLinks, setIsLoadingLinks] = useState(true);
  const [hasLoadFailed, setHasLoadFailed] = useState(false);
  const [reloadCount, setReloadCount] = useState(0);
  const [isSaving, setIsSaving] = useState(false);
  const [errorMessage, setErrorMessage] = useState("");
  const [isPickerOpen, setIsPickerOpen] = useState(false);
  const excludeIds = useMemo(() => [characterId], [characterId]);

  const applyLinks = (response: CharacterLinksResponseDto) => {
    setLinkedCharacterIds(response.linkedCharacterIds ?? []);
    setParentCharacterIds(response.parentCharacterIds ?? []);
  };

  useEffect(() => {
    let cancelled = false;

    const fetchLinks = async () => {
      try {
        const response = await getFromServerApiAsync<CharacterLinksResponseDto>(`api/characters/${characterId}/linkedcharacters`);
        const serverApiException = response as ServerApiExceptionResponseDto | null;
        if (!response || response.code != 200 || serverApiException?.message) {
          console.error(`Failed to fetch the linked characters. [${JSON.stringify(serverApiException)}]`);
          if (!cancelled) setHasLoadFailed(true);
          return;
        }

        if (!cancelled) applyLinks(response);
      } catch (error) {
        console.error("Fetch linked characters error:", error);
        if (!cancelled) setHasLoadFailed(true);
      } finally {
        if (!cancelled) setIsLoadingLinks(false);
      }
    };

    fetchLinks();
    return () => { cancelled = true; };
  }, [characterId, reloadCount]);

  const retryLoad = () => {
    setHasLoadFailed(false);
    setIsLoadingLinks(true);
    setReloadCount((count) => count + 1);
  };

  const saveLinks = async (characterIds: string[]) => {
    if (isSaving) return;

    setIsSaving(true);
    setErrorMessage("");
    try {
      const response = await putToServerApiAsync<CharacterLinksResponseDto>(`api/characters/${characterId}/linkedcharacters`, {
        characterIds: characterIds,
      });

      const serverApiException = response as ServerApiExceptionResponseDto | null;
      if (!response || response.code != 200 || serverApiException?.message) {
        console.error(`Failed to save the linked characters. [${JSON.stringify(serverApiException)}]`);
        setErrorMessage("Couldn't save the linked characters.");
        return;
      }

      // The server is the source of truth (it drops unknown and duplicate ids)
      applyLinks(response);
    } catch (error) {
      console.error("Save linked characters error:", error);
      setErrorMessage("Couldn't save the linked characters.");
    } finally {
      setIsSaving(false);
    }
  };

  const renderChip = (id: string, onRemove?: () => void) => (
    <CharacterChipComponent
      key={id}
      character={characters.find((c) => c.characterId === id)}
      fallbackLabel={id}
      hideAvatar={activeModule?.hideAvatars === true}
      onRemove={onRemove}
    />
  );

  if (isLoadingLinks || isLoadingCharacters) {
    return <ImSpinner2 className={styles.spinner} />;
  }

  // Nothing is editable after a failed load: saving would replace the stored links with a partial list
  if (hasLoadFailed) {
    return (
      <div className={styles.linksContainer}>
        <span className={styles.error}>Couldn't load the linked characters.</span>
        <button className={styles.addButton} onClick={retryLoad} type="button">Retry</button>
      </div>
    );
  }

  return (
    <div className={styles.linksContainer}>
      <section className={styles.section}>
        <span className={styles.sectionTitle}>Main characters</span>
        <span className={styles.hint}>Characters that link to this one. Edit the link from their own page.</span>
        <div className={styles.chips}>
          {parentCharacterIds.length === 0
            ? <span className={styles.empty}>None</span>
            : parentCharacterIds.map((id) => renderChip(id))}
        </div>
      </section>

      <section className={styles.section}>
        <span className={styles.sectionTitle}>Linked characters</span>
        <span className={styles.hint}>Added to every new chat created from this character, together with their own linked characters. Existing chats are not changed.</span>
        <div className={styles.chips}>
          {linkedCharacterIds.length === 0
            ? <span className={styles.empty}>None</span>
            : linkedCharacterIds.map((id) => renderChip(id, () => saveLinks(linkedCharacterIds.filter((x) => x !== id))))}
        </div>
        <button className={styles.addButton} onClick={() => setIsPickerOpen(true)} disabled={isSaving} type="button">
          {isSaving ? <ImSpinner2 className={styles.buttonSpinner} /> : "Add / change…"}
        </button>
        {errorMessage && <span className={styles.error}>{errorMessage}</span>}
      </section>

      <CharacterPickerModalComponent
        isOpen={isPickerOpen}
        onClose={() => setIsPickerOpen(false)}
        onConfirm={(ids) => saveLinks(ids)}
        selectionMode="multiple"
        title="Link characters"
        selectedIds={linkedCharacterIds}
        excludeIds={excludeIds}
        characters={characters}
      />
    </div>
  );
}
