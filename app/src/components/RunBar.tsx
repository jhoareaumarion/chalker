import { Icon } from "./Icon";

export interface RunButton {
  text: string;
  onPress: () => void;
  disabled?: boolean;
}

export interface RunBarProps {
  /** « Série terminée »; none while a question is asked. Blue when it starts a timer. */
  main?: (RunButton & { timer?: boolean }) | null;
  /** « Échec », for a set of a Force part. */
  fail?: RunButton | null;
  /** The only button under it for a WOD whose clock was launched. */
  pause?: (RunButton & { paused: boolean }) | null;
  /** The buttons under it; none for a WOD. Their texts are read, the icons are seen. */
  controls?: { undo: RunButton; pause: RunButton & { paused: boolean }; more: RunButton; skip: RunButton } | null;
}

/** The buttons of the step being done, always at the same place at the bottom of the screen. */
export function RunBar(props: RunBarProps) {
  return (
    <div className="actionbar actionbar-run">
      <RunButtons {...props} />
    </div>
  );
}

export function RunButtons({ main, fail, pause, controls }: RunBarProps) {
  return (
    <>
      {main && (
        <div className="run-outcome">
          <button type="button" className="btn btn-danger" hidden={!fail} onClick={fail?.onPress}>
            <Icon name="i-x" /> {fail?.text}
          </button>
          <button
            type="button"
            className={`btn ${main.timer ? "btn-timer-solid" : "btn-primary"} btn-block run-main`}
            disabled={main.disabled}
            onClick={main.onPress}
          >
            {main.text}
          </button>
        </div>
      )}
      {pause && (
        <button type="button" className="btn btn-timer btn-block" onClick={pause.onPress}>
          <Icon name={pause.paused ? "i-play" : "i-pause"} /> {pause.text}
        </button>
      )}
      {controls && (
        <div className="run-row">
          <button
            type="button"
            className="btn btn-icon"
            aria-label={controls.undo.text}
            disabled={controls.undo.disabled}
            onClick={controls.undo.onPress}
          >
            <Icon name="i-back" />
          </button>
          <button
            type="button"
            className="btn btn-timer"
            aria-label={controls.pause.text}
            onClick={controls.pause.onPress}
          >
            <Icon name={controls.pause.paused ? "i-play" : "i-pause"} />
          </button>
          <button
            type="button"
            className="btn btn-timer"
            disabled={controls.more.disabled}
            onClick={controls.more.onPress}
          >
            {controls.more.text}
          </button>
          <button
            type="button"
            className="btn btn-icon btn-skip"
            aria-label={controls.skip.text}
            disabled={controls.skip.disabled}
            onClick={controls.skip.onPress}
          >
            <Icon name="i-chevron" />
          </button>
        </div>
      )}
    </>
  );
}
