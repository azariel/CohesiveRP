import { useState } from "react";
import type { ReactNode } from "react";
import { ImSpinner2 } from "react-icons/im";
import { MdSearch } from "react-icons/md";
import styles from "./ItemPickerModalComponent.module.css";
import ModalComponent from "../modal/ModalComponent";
import PaginationBarComponent from "../pagination/PaginationBarComponent";
import { usePagination } from "../pagination/usePagination";

interface ItemPickerModalProps<T> {
  isOpen: boolean;
  title: string;
  // Called after onConfirm, and when the user cancels
  onClose: () => void;
  // Called with the chosen ids (and items) on confirmation. The picker closes itself afterwards.
  onConfirm: (ids: string[], items: T[]) => void;

  items: T[];
  isLoading?: boolean;
  emptyMessage?: string;
  getId: (item: T) => string;
  // Text the search box looks into. Every word typed must be found in it.
  getSearchText: (item: T) => string;
  // Content of a row (the picker adds the selection state around it)
  renderItem: (item: T) => ReactNode;

  // single: a click on a row confirms it. multiple: rows toggle, then the user confirms.
  selectionMode: "single" | "multiple";
  selectedIds?: string[];
  disabledIds?: string[];

  // Filters owned by the caller: a predicate and the controls driving it
  isItemVisible?: (item: T) => boolean;
  toolbar?: ReactNode;
  searchPlaceholder?: string;
  pageSize?: number;
}

const DEFAULT_PAGE_SIZE = 12;
const NO_IDS: string[] = [];

function ItemPickerContent<T>({
  title, onClose, onConfirm, items, isLoading = false, emptyMessage = "Nothing to show.", getId, getSearchText, renderItem,
  selectionMode, selectedIds = NO_IDS, disabledIds = NO_IDS, isItemVisible, toolbar, searchPlaceholder = "Search…", pageSize = DEFAULT_PAGE_SIZE,
}: ItemPickerModalProps<T>) {
  const [search, setSearch] = useState("");
  // The draft is only applied on confirmation, so a cancel keeps the previous selection
  const [draftIds, setDraftIds] = useState<string[]>(selectedIds);

  const words = search.trim().toLowerCase().split(/\s+/).filter(Boolean);
  const visibleItems = items.filter((item) => {
    if (isItemVisible && !isItemVisible(item)) return false;
    const text = getSearchText(item).toLowerCase();
    return words.every((word) => text.includes(word));
  });

  const resetKey = `${words.join(" ")}|${visibleItems.length}|${visibleItems.length > 0 ? getId(visibleItems[0]) : ""}`;
  const { page, totalPages, pageItems, setPage } = usePagination(visibleItems, pageSize, resetKey);

  const confirm = (ids: string[]) => {
    onConfirm(ids, items.filter((item) => ids.includes(getId(item))));
    onClose();
  };

  const handleRowClick = (item: T) => {
    const id = getId(item);
    if (disabledIds.includes(id)) return;

    if (selectionMode === "single") {
      confirm([id]);
      return;
    }

    setDraftIds((prev) => prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]);
  };

  const isMultiple = selectionMode === "multiple";
  const footer = (
    <div className={styles.footer}>
      <span className={styles.selectedCount}>{isMultiple ? `${draftIds.length} selected` : ""}</span>
      <div className={styles.footerActions}>
        {isMultiple && draftIds.length > 0 && (
          <button type="button" className={styles.secondaryBtn} onClick={() => setDraftIds([])}>Clear</button>
        )}
        {!isMultiple && selectedIds.length > 0 && (
          <button type="button" className={styles.secondaryBtn} onClick={() => confirm([])}>Clear selection</button>
        )}
        <button type="button" className={styles.secondaryBtn} onClick={onClose}>Cancel</button>
        {isMultiple && (
          <button type="button" className={styles.primaryBtn} onClick={() => confirm(draftIds)}>Confirm</button>
        )}
      </div>
    </div>
  );

  return (
    <ModalComponent isOpen={true} title={title} onClose={onClose} footer={footer}>
      <div className={styles.searchRow}>
        <MdSearch className={styles.searchIcon} />
        <input
          className={styles.searchInput}
          type="text"
          autoFocus
          placeholder={searchPlaceholder}
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>
      {toolbar && <div className={styles.toolbar}>{toolbar}</div>}
      <div className={styles.resultsBar}>{visibleItems.length} / {items.length}</div>

      <div className={styles.list} role="listbox" aria-multiselectable={isMultiple}>
        {isLoading ? (
          <ImSpinner2 className={styles.spinner} />
        ) : pageItems.length === 0 ? (
          <div className={styles.emptyState}>{emptyMessage}</div>
        ) : (
          pageItems.map((item) => {
            const id = getId(item);
            const isDisabled = disabledIds.includes(id);
            const isSelected = (isMultiple ? draftIds : selectedIds).includes(id);
            return (
              <div
                key={id}
                role="option"
                aria-selected={isSelected}
                aria-disabled={isDisabled}
                tabIndex={isDisabled ? -1 : 0}
                className={`${styles.row} ${isSelected ? styles.rowSelected : ""} ${isDisabled ? styles.rowDisabled : ""}`}
                onClick={() => handleRowClick(item)}
                onKeyDown={(e) => {
                  if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    handleRowClick(item);
                  }
                }}
              >
                <div className={styles.rowContent}>{renderItem(item)}</div>
                {isMultiple && <span className={`${styles.check} ${isSelected ? styles.checkOn : ""}`} />}
              </div>
            );
          })
        )}
      </div>

      <PaginationBarComponent page={page} totalPages={totalPages} totalItems={visibleItems.length} pageSize={pageSize} onPageChange={setPage} />
    </ModalComponent>
  );
}

/**
 * Generic modal to search, filter, page through and select one or several items. It knows nothing about
 * the items: the caller provides them and how to identify, search and render them (see CharacterPickerModalComponent).
 * The content is only mounted while open, so the search and the draft selection start fresh each time.
 */
export default function ItemPickerModalComponent<T>(props: ItemPickerModalProps<T>) {
  if (!props.isOpen) return null;
  return <ItemPickerContent {...props} />;
}

export type { ItemPickerModalProps };
