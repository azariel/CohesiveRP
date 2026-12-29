import styles from "./DiceRollsComponent.module.css";
import { GiRollingDices } from "react-icons/gi";
import type { DiceRoll } from "../../../../../utils/diceUtils";

interface Props {
  rolls: DiceRoll[];
  afterMessageId: string | null;
}

export default function DiceRollsComponent({ rolls, afterMessageId }: Props) {
  return rolls
    .filter((roll) => roll.afterMessageId === afterMessageId)
    .map((roll) => (
      <div key={roll.id} className={styles.diceRoll}>
        <GiRollingDices />
        <span>1d{roll.sides}</span>
        <strong className={styles.diceRollValue}>{roll.value}</strong>
      </div>
    ));
}
