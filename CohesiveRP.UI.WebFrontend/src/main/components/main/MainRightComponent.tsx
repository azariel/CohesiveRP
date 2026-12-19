import styles from "./MainRightComponent.module.css";
import { sharedContext } from "../../../store/AppSharedStoreContext";
import type { SharedContextChatType } from "../../../store/SharedContextChatType";
import { useChatMessages } from "../../../store/MessagesStoreContext";
import {
  getAvatarPathFromCharacterAvatarDefinition,
  GetAvatarPathFromChatIdAndAvatarId,
  GetFallbackEmpty,
} from "../../../utils/avatarUtils";

export default function MainRightComponent() {
  const { activeModule } = sharedContext<SharedContextChatType>();
  const [messages] = useChatMessages(activeModule?.chatId);

  const lastAiMessage = [...messages]
    .reverse()
    .find(
      (m) =>
        m.sourceType === 1 &&
        m.characterAvatars &&
        m.characterAvatars.length > 0
    );

  const avatars = lastAiMessage?.characterAvatars ?? [];
  const firstAvatar = avatars[0];
  const chatId = activeModule?.chatId ?? "";

  const resolveAvatarSrc = (
    avatar: NonNullable<typeof avatars>[number] | undefined
  ) => {
    if (!avatar) return null;
    return avatar.name !== null
      ? getAvatarPathFromCharacterAvatarDefinition(avatar)
      : GetAvatarPathFromChatIdAndAvatarId(chatId, "avatar");
  };

  const handleAvatarError = (e: React.SyntheticEvent<HTMLImageElement>) => {
    const el = e.currentTarget;
    el.onerror = () => {
      el.onerror = null;
      el.src = GetFallbackEmpty();
    };
    el.src = GetAvatarPathFromChatIdAndAvatarId(chatId, "avatar");
  };

  const avatarSrc = resolveAvatarSrc(firstAvatar);

  // Avatars [1–3] become the small avatars row (discard anything beyond index 3)
  const smallAvatars = avatars.slice(1, 4).map((avatar) => ({
    src: resolveAvatarSrc(avatar),
    expression: avatar?.expression,
    name: avatar?.name,
  }));

  return (
    <main className={styles.body}>
      <div className={styles.centerModule}>
        {avatarSrc && activeModule?.hideAvatars !== true && (
          <>
            <div className={styles.avatarBlock}>
              <div className={styles.avatarContainer}>
                <img
                  src={avatarSrc}
                  alt={firstAvatar?.name ?? "Character avatar"}
                  className={styles.avatar}
                  onError={handleAvatarError}
                />
              </div>
              {firstAvatar?.expression && (
                <span className={styles.expressionLabel}>
                  {firstAvatar.expression}
                </span>
              )}
            </div>

            {smallAvatars.length > 0 && (
              <div
                className={styles.smallAvatarsRow}
                style={{
                  gridTemplateColumns: `repeat(${Math.max(smallAvatars.length, 2)}, 1fr)`,
                }}
              >
                {smallAvatars.map((item, i) => (
                  <div key={i} className={styles.smallAvatarBlock}>
                    <div className={styles.smallAvatarContainer}>
                      {item.src && (
                        <img
                          src={item.src}
                          alt={item.name ?? `Character avatar ${i + 2}`}
                          onError={handleAvatarError}
                        />
                      )}
                    </div>
                    {item.expression && (
                      <span className={styles.smallExpressionLabel}>
                        {item.expression}
                      </span>
                    )}
                  </div>
                ))}
              </div>
            )}
          </>
        )}
      </div>
    </main>
  );
}