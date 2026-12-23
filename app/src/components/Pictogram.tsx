/** What the three pictograms share: a drawing of the design system's sprites, always beside the name it stands for. */
export function Pictogram({ drawing }: { drawing: string }) {
  return (
    <svg
      className="lift-picto"
      viewBox="0 0 48 48"
      aria-hidden="true"
      focusable="false"
      // biome-ignore lint/security/noDangerouslySetInnerHtml: a file of the design system, not a text of an athlete.
      dangerouslySetInnerHTML={{ __html: drawing }}
    />
  );
}
