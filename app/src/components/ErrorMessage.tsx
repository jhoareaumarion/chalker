import { Icon } from "./Icon";

/** Why a control was refused; the control points to it with aria-describedby. */
export function ErrorMessage({ id, children }: { id: string; children: string }) {
  return (
    <p className="error-msg" id={id}>
      <Icon name="i-warn" small />
      <span>{children}</span>
    </p>
  );
}
