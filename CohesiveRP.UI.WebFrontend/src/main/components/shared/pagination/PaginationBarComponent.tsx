import { MdChevronLeft, MdChevronRight, MdFirstPage, MdLastPage } from "react-icons/md";
import styles from "./PaginationBarComponent.module.css";

interface PaginationBarProps {
  page: number;
  totalPages: number;
  totalItems: number;
  pageSize: number;
  onPageChange: (page: number) => void;
}

// Compact strip of at most 5 page buttons around the current page
const getPageButtons = (page: number, totalPages: number): number[] => {
  if (totalPages <= 5) return Array.from({ length: totalPages }, (_, i) => i + 1);
  if (page <= 3) return [1, 2, 3, 4, 5];
  if (page >= totalPages - 2) return [totalPages - 4, totalPages - 3, totalPages - 2, totalPages - 1, totalPages];
  return [page - 2, page - 1, page, page + 1, page + 2];
};

export default function PaginationBarComponent({ page, totalPages, totalItems, pageSize, onPageChange }: PaginationBarProps) {
  if (totalPages <= 1) return null;

  const pageButtons = getPageButtons(page, totalPages);
  const firstItem = (page - 1) * pageSize + 1;
  const lastItem = Math.min(page * pageSize, totalItems);

  return (
    <div className={styles.paginationBar}>
      <button type="button" className={styles.paginationBtn} onClick={() => onPageChange(1)} disabled={page === 1} title="First page"><MdFirstPage /></button>
      <button type="button" className={styles.paginationBtn} onClick={() => onPageChange(page - 1)} disabled={page === 1} title="Previous page"><MdChevronLeft /></button>

      {pageButtons[0] > 1 && <span className={styles.paginationEllipsis}>…</span>}
      {pageButtons.map((n) => (
        <button
          type="button"
          key={n}
          className={`${styles.paginationBtn} ${n === page ? styles.paginationBtnActive : ""}`}
          onClick={() => onPageChange(n)}
        >
          {n}
        </button>
      ))}
      {pageButtons[pageButtons.length - 1] < totalPages && <span className={styles.paginationEllipsis}>…</span>}

      <button type="button" className={styles.paginationBtn} onClick={() => onPageChange(page + 1)} disabled={page === totalPages} title="Next page"><MdChevronRight /></button>
      <button type="button" className={styles.paginationBtn} onClick={() => onPageChange(totalPages)} disabled={page === totalPages} title="Last page"><MdLastPage /></button>

      <span className={styles.paginationInfo}>{firstItem}–{lastItem} of {totalItems}</span>
    </div>
  );
}
