import styles from "./QueryStatusDotComponent.module.css";
import type { QueryProgress } from "../../../../../ResponsesDto/chat/BusinessObjects/BackgroundQuery";

const RADIUS = 8;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;
const INDETERMINATE_PERCENT = 25;

interface Props {
  dotClass: string;
  progress?: QueryProgress | null;
}

/** The status dot, wrapped in a circular progress bar while the inference server works on the query. */
export default function QueryStatusDotComponent({ dotClass, progress }: Props) {
  // A non-streaming provider gives nothing to measure: keep the plain dot.
  if (!progress || progress.phase === "waiting")
    return <span className={dotClass} />;

  const isIndeterminate = progress.percent === null;
  const percent = progress.percent ?? INDETERMINATE_PERCENT;
  const phaseClass = progress.phase === "prompt" ? styles.promptPhase : styles.generationPhase;

  return (
    <span className={styles.ringContainer}>
      {/* Keyed by phase so the arc restarts at zero instead of rewinding */}
      <svg key={progress.phase} className={`${styles.ring} ${phaseClass} ${isIndeterminate ? styles.indeterminate : ""}`} viewBox="0 0 20 20" aria-hidden="true">
        <circle className={styles.ringTrack} cx="10" cy="10" r={RADIUS} />
        <circle className={styles.ringArc} cx="10" cy="10" r={RADIUS} strokeDasharray={CIRCUMFERENCE} strokeDashoffset={CIRCUMFERENCE * (1 - percent / 100)} />
      </svg>
      <span className={dotClass} />
    </span>
  );
}
