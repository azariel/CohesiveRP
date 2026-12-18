import styles from "../../characters/characterSheets/shared/CharacterSheetForm.module.css";
import { useEffect, useState } from "react";
import { ImSpinner2 } from "react-icons/im";
import { deleteFromServerApiAsync, getFromServerApiAsync, putToServerApiAsync } from "../../../../../utils/http/HttpRequestHelper";
import type { ServerApiExceptionResponseDto } from "../../../../../ResponsesDto/Exceptions/ServerApiExceptionResponseDto";
import type { CharacterRelationship, CharacterRelationshipsResponseDto } from "../../../../../ResponsesDto/characters/characterSheetInstances/CharacterRelationshipsResponseDto";
import type { CharacterRelationshipRequestDto } from "../../../../../RequestDto/characters/characterSheetInstances/CharacterRelationshipRequestDto";
import { Field, Section, SheetNumberInput, SheetTextarea } from "../../characters/characterSheets/shared/CharacterSheetFormPrimitives";

interface Props {
  characterId: string;
  chatId: string;
}

const getRelationshipKey = (relationship: CharacterRelationship) => relationship.targetCharacterId ?? relationship.targetPersonaId ?? relationship.targetName;

/** How one character sees the other characters and the persona in this chat. Each relationship is saved or cleared on its own, and only that card takes the server answer. */
export default function CharacterRelationshipsComponent({ characterId, chatId }: Props) {
  const [isLoading, setIsLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [relationships, setRelationships] = useState<CharacterRelationship[]>([]);
  const [busyKey, setBusyKey] = useState<string | null>(null);
  const [errorKey, setErrorKey] = useState<string | null>(null);
  const [savedKey, setSavedKey] = useState<string | null>(null);
  const [conflictKey, setConflictKey] = useState<string | null>(null);

  const relationshipsUrl = `api/characters/${characterId}/chats/${chatId}/characterSheetInstance/relationships`;

  useEffect(() => {
    const fetchRelationships = async () => {
      try {
        const response = await getFromServerApiAsync<CharacterRelationshipsResponseDto>(relationshipsUrl);

        const ex = response as ServerApiExceptionResponseDto | null;
        if (!response || ex?.message) {
          console.error("Failed to load character relationships:", ex);
          setLoadError(true);
          return;
        }

        setRelationships(response.relationships ?? []);
      } catch (err) {
        console.error("Fetch character relationships error:", err);
        setLoadError(true);
      } finally {
        setIsLoading(false);
      }
    };

    fetchRelationships();
  }, [relationshipsUrl]);

  const updateRelationship = (key: string, changes: Partial<CharacterRelationship>) => {
    setRelationships((previous) => previous.map((r) => (getRelationshipKey(r) === key ? { ...r, ...changes } : r)));
  };

  /**
   * Applies the server answer for one relationship, or flags it as failed.
   * Only that relationship is replaced (or removed when the server no longer has it), so unsaved edits on the other cards stay.
   */
  const applyResponse = async (response: CharacterRelationshipsResponseDto | null, key: string) => {
    const ex = response as ServerApiExceptionResponseDto | null;

    // A relationship update changed this card after it was loaded: show the current content instead of the stale edit
    if (ex?.message && ex.code === 409) {
      const current = await getFromServerApiAsync<CharacterRelationshipsResponseDto>(relationshipsUrl);
      const currentEx = current as ServerApiExceptionResponseDto | null;
      const refreshedAfterConflict = !current || currentEx?.message ? undefined : (current.relationships ?? []).find((r) => getRelationshipKey(r) === key);
      if (refreshedAfterConflict) {
        setRelationships((previous) => previous.map((r) => (getRelationshipKey(r) === key ? refreshedAfterConflict : r)));
        setConflictKey(key);
        return;
      }
    }

    if (!response || ex?.message) {
      setErrorKey(key);
      return;
    }

    const refreshed = (response.relationships ?? []).find((r) => getRelationshipKey(r) === key);
    setRelationships((previous) =>
      refreshed
        ? previous.map((r) => (getRelationshipKey(r) === key ? refreshed : r))
        : previous.filter((r) => getRelationshipKey(r) !== key)
    );
    setSavedKey(key);
    setTimeout(() => setSavedKey((current) => (current === key ? null : current)), 5000);
  };

  const handleSave = async (relationship: CharacterRelationship) => {
    const key = getRelationshipKey(relationship);
    setBusyKey(key);
    setErrorKey(null);
    setSavedKey(null);
    setConflictKey(null);

    try {
      const payload: CharacterRelationshipRequestDto = {
        chatId,
        characterId,
        targetCharacterId: relationship.targetCharacterId,
        targetPersonaId: relationship.targetPersonaId,
        expectedVersion: relationship.version,
        latentMood: relationship.latentMood,
        olderInteractionsSummary: relationship.olderInteractionsSummary,
        recentInteractions: relationship.recentInteractions,
        definingMoments: relationship.definingMoments,
      };

      await applyResponse(await putToServerApiAsync<CharacterRelationshipsResponseDto>(relationshipsUrl, payload), key);
    } catch (err) {
      console.error("Save character relationship error:", err);
      setErrorKey(key);
    } finally {
      setBusyKey(null);
    }
  };

  const handleClear = async (relationship: CharacterRelationship) => {
    if (!window.confirm(`Clear this character's memory of ${relationship.targetName}? It starts again from the next relationship update.`)) {
      return;
    }

    const key = getRelationshipKey(relationship);
    setBusyKey(key);
    setErrorKey(null);
    setSavedKey(null);
    setConflictKey(null);

    try {
      const query = relationship.targetCharacterId
        ? `targetCharacterId=${encodeURIComponent(relationship.targetCharacterId)}`
        : `targetPersonaId=${encodeURIComponent(relationship.targetPersonaId ?? "")}`;

      await applyResponse(await deleteFromServerApiAsync<CharacterRelationshipsResponseDto>(`${relationshipsUrl}?${query}`), key);
    } catch (err) {
      console.error("Clear character relationship error:", err);
      setErrorKey(key);
    } finally {
      setBusyKey(null);
    }
  };

  if (isLoading) {
    return (
      <div className={styles.loadingContainer}>
        <ImSpinner2 className={styles.spinner} />
      </div>
    );
  }

  if (loadError) {
    return (
      <div className={styles.errorContainer}>
        <label>Failed to load relationships.</label>
      </div>
    );
  }

  if (relationships.length === 0) {
    return (
      <div className={styles.section}>
        <div className={styles.statusEffectEmpty}>No relationship memory yet. It builds up as the story goes.</div>
      </div>
    );
  }

  return (
    <>
      {relationships.map((relationship) => {
        const key = getRelationshipKey(relationship);
        const isBusy = busyKey === key;

        return (
          <Section key={key} title={`${relationship.targetName}${relationship.isPersona ? " (you)" : ""}`}>
            <Field label="Latent mood">
              <SheetTextarea value={relationship.latentMood ?? ""} onChange={(v) => updateRelationship(key, { latentMood: v })} minHeight="4em" />
            </Field>

            <Field label="Older interactions">
              <SheetTextarea value={relationship.olderInteractionsSummary ?? ""} onChange={(v) => updateRelationship(key, { olderInteractionsSummary: v })} minHeight="6em" />
            </Field>

            <Field label="Recent interactions (newest last)">
              <div className={styles.statusEffectList}>
                {relationship.recentInteractions.length === 0 && <span className={styles.statusEffectEmpty}>None yet.</span>}
                {relationship.recentInteractions.map((interaction, index) => (
                  <div key={index} className={styles.statusEffectRow}>
                    <SheetTextarea
                      value={interaction.summary ?? ""}
                      onChange={(v) => updateRelationship(key, { recentInteractions: relationship.recentInteractions.map((item, i) => (i === index ? { ...item, summary: v } : item)) })}
                      minHeight="3.5em"
                    />
                    <div className={styles.statusEffectMeta}>
                      <span>{interaction.inRoleplayDateTime}</span>
                      <button
                        type="button"
                        className={styles.statusEffectRemoveBtn}
                        onClick={() => updateRelationship(key, { recentInteractions: relationship.recentInteractions.filter((_, i) => i !== index) })}
                        title="Remove interaction"
                      >
                        Remove
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </Field>

            <Field label="Defining moments (strongest first)">
              <div className={styles.statusEffectList}>
                {relationship.definingMoments.length === 0 && <span className={styles.statusEffectEmpty}>None yet.</span>}
                {relationship.definingMoments.map((moment, index) => (
                  <div key={moment.definingMomentId ?? index} className={styles.statusEffectRow}>
                    <SheetTextarea
                      value={moment.summary ?? ""}
                      onChange={(v) => updateRelationship(key, { definingMoments: relationship.definingMoments.map((item, i) => (i === index ? { ...item, summary: v } : item)) })}
                      minHeight="3.5em"
                    />
                    <div className={styles.statusEffectMeta}>
                      <span>{moment.inRoleplayDateTime}</span>
                      <SheetNumberInput
                        value={moment.impact}
                        min={1}
                        max={10}
                        onChange={(v) => updateRelationship(key, { definingMoments: relationship.definingMoments.map((item, i) => (i === index ? { ...item, impact: v } : item)) })}
                      />
                      <button
                        type="button"
                        className={styles.statusEffectRemoveBtn}
                        onClick={() => updateRelationship(key, { definingMoments: relationship.definingMoments.filter((_, i) => i !== index) })}
                        title="Remove defining moment"
                      >
                        Remove
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </Field>

            <div className={styles.saveBar}>
              {errorKey === key && <label className={styles.saveErrorLabel}>Failed. Please try again.</label>}
              {conflictKey === key && <label className={styles.saveErrorLabel}>Changed by a relationship update in the meantime. Reloaded, review it and save again.</label>}
              {savedKey === key && <label className={styles.saveSuccessLabel}>Saved.</label>}
              <button className={styles.jsonActionButton} onClick={() => handleClear(relationship)} disabled={isBusy}>
                Clear relationship
              </button>
              <button className={styles.saveButton} onClick={() => handleSave(relationship)} disabled={isBusy}>
                {isBusy ? <ImSpinner2 className={styles.saveSpinner} /> : "Save"}
              </button>
            </div>
          </Section>
        );
      })}
    </>
  );
}
