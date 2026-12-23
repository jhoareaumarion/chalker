import { type Ref, useId } from "react";

export interface SearchFieldProps {
  label: string;
  hint?: string;
  value: string;
  onChange: (value: string) => void;
  ref?: Ref<HTMLInputElement>;
}

/** Filters what is under it while it is typed in: there is nothing to press, Enter does nothing. */
export function SearchField({ label, hint, value, onChange, ref }: SearchFieldProps) {
  const id = useId();
  return (
    <search className="filter">
      <div className="field">
        <label htmlFor={id}>{label}</label>
        <input
          ref={ref}
          className="input"
          type="search"
          id={id}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === "Enter") event.preventDefault();
          }}
          autoComplete="off"
          aria-describedby={hint && `${id}-hint`}
        />
        {hint && (
          <p className="hint" id={`${id}-hint`}>
            {hint}
          </p>
        )}
      </div>
    </search>
  );
}
