import type { ReactNode } from "react";
import { MdClose } from "react-icons/md";
import styles from "./CharacterChipComponent.module.css";
import type { CharacterResponse } from "../../../../ResponsesDto/characters/CharacterResponse";
import { GetAvatarPathFromCharacterName, GetFallbackEmpty } from "../../../../utils/avatarUtils";

interface CharacterChipProps {
  // Undefined when the character isn't known (the fallback label is shown instead of its name)
  character?: CharacterResponse;
  fallbackLabel: string;
  hideAvatar?: boolean;
  isHighlighted?: boolean;
  // Shows the remove button when provided
  onRemove?: () => void;
  // Extra content after the name (badges, actions)
  children?: ReactNode;
}

/**
 * Compact pill showing a character: avatar, name, optional actions and an optional remove button.
 */
export default function CharacterChipComponent({ character, fallbackLabel, hideAvatar = false, isHighlighted = false, onRemove, children }: CharacterChipProps) {
  return (
    <span className={`${styles.chip} ${isHighlighted ? styles.chipHighlighted : ""}`}>
      {!hideAvatar && character && (
        <img
          className={styles.avatar}
          src={GetAvatarPathFromCharacterName(character.name ?? "")}
          alt=""
          onError={(e) => {
            e.currentTarget.onerror = null;
            e.currentTarget.src = GetFallbackEmpty();
          }}
        />
      )}
      <span className={styles.name}>{character?.name ?? fallbackLabel}</span>
      {children}
      {onRemove && (
        <button className={styles.removeButton} onClick={onRemove} title="Remove" type="button">
          <MdClose />
        </button>
      )}
    </span>
  );
}
