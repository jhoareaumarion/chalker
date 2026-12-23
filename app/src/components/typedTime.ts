/** Digits typed one after the other, read from the right: 1, 13, 134 then 1342 are 0:01, 0:13, 1:34 then 13:42. */
export function timeOfDigits(typed: string): string {
  const digits = typed.replace(/\D/g, "").replace(/^0+/, "").slice(0, 5);
  return digits && `${digits.slice(0, -2) || "0"}:${digits.slice(-2).padStart(2, "0")}`;
}

/** 75 seconds are allowed while typing, and are a minute more once the field is left: 1:75 becomes 2:15. */
export function carried(time: string): string {
  const [minutes = "", seconds] = time.split(":");
  if (seconds === undefined) return time;
  const total = Number(minutes) * 60 + Number(seconds);
  return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, "0")}`;
}
