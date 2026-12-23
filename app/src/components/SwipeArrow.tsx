import { Icon } from "./Icon";

export interface SwipeArrowProps {
  way: -1 | 1;
  name: string;
  hidden?: boolean;
  /** Nothing more on that side: dimmed, and it keeps the focus. */
  inactive: boolean;
  onStep: (way: -1 | 1) => void;
}

/** One side of a row that is swiped. */
export function SwipeArrow({ way, name, hidden, inactive, onStep }: SwipeArrowProps) {
  return (
    <button
      type="button"
      className="picker-arrow"
      aria-label={name}
      aria-disabled={inactive}
      hidden={hidden}
      onClick={() => onStep(way)}
    >
      <Icon name={way < 0 ? "i-back" : "i-chevron"} />
    </button>
  );
}
