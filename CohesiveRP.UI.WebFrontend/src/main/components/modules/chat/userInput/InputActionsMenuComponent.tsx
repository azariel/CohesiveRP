import styles from "./InputActionsMenuComponent.module.css";
import { useEffect, useRef, useState } from "react";
import type { ReactNode } from "react";
import { HiMiniChevronRight } from "react-icons/hi2";

interface InputActionOption {
  label: string;
  onSelect: () => void;
}

interface InputAction {
  label: string;
  options: InputActionOption[];
}

interface Props {
  icon: ReactNode;
  actions: InputAction[];
}

export default function InputActionsMenuComponent({ icon, actions }: Props) {
  const [isOpen, setIsOpen] = useState(false);
  const [openActionLabel, setOpenActionLabel] = useState<string | null>(null);
  const containerRef = useRef<HTMLDivElement>(null);

  const closeMenu = () => {
    setIsOpen(false);
    setOpenActionLabel(null);
  };

  useEffect(() => {
    if (!isOpen)
      return;

    const handlePointerDown = (event: PointerEvent) => {
      if (!containerRef.current?.contains(event.target as Node))
        closeMenu();
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape")
        closeMenu();
    };

    document.addEventListener("pointerdown", handlePointerDown);
    document.addEventListener("keydown", handleKeyDown);

    return () => {
      document.removeEventListener("pointerdown", handlePointerDown);
      document.removeEventListener("keydown", handleKeyDown);
    };
  }, [isOpen]);

  return (
    <div className={styles.actionsMenu} ref={containerRef}>
      <button type="button" className={styles.trigger} title="Actions" aria-haspopup="menu" aria-expanded={isOpen} onClick={() => (isOpen ? closeMenu() : setIsOpen(true))}>
        {icon}
      </button>
      {isOpen && (
        <div className={styles.menu} role="menu">
          {actions.map((action) => (
            <div key={action.label} className={styles.actionRow}>
              <button type="button" role="menuitem" className={styles.menuItem} aria-haspopup="menu" aria-expanded={openActionLabel === action.label} onClick={() => setOpenActionLabel((prev) => (prev === action.label ? null : action.label))}>
                <span>{action.label}</span>
                <HiMiniChevronRight />
              </button>
              {openActionLabel === action.label && (
                <div className={`${styles.menu} ${styles.subMenu}`} role="menu">
                  {action.options.map((option) => (
                    <button key={option.label} type="button" role="menuitem" className={styles.menuItem} onClick={() => { closeMenu(); option.onSelect(); }}>
                      {option.label}
                    </button>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

export type { InputAction };
