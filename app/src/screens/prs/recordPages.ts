import { openInPlace } from "../../navigation";

/** The address of the page of a lift at a rep count. */
export const liftAddress = (liftId: string, reps: number) =>
  reps === 1 ? `/lifts/${liftId}` : `/lifts/${liftId}/${reps}`;

/**
 * Once a record is written, the form and the pages of its lift opened before are closed, then one of them opens: back
 * does not return to a form that was sent.
 */
export function openLift(liftId: string, address: string) {
  const old = (at: string) => at === `/lifts/${liftId}` || at.startsWith(`/lifts/${liftId}/`) || at.startsWith("/prs/");
  openInPlace((at) => old(at) && at !== "/prs/attempts" && at !== "/prs/progress", address);
}
