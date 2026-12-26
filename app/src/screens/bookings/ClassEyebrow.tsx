import { usePreparing } from "./preparing";
import { classText } from "./words";

/** Above the title of a page of « Nouvelle séance »: the class that is being prepared, or else what the page says. */
export function ClassEyebrow({ children }: { children: string }) {
  const booked = usePreparing();
  return <p className="eyebrow">{booked ? classText(booked) : children}</p>;
}
