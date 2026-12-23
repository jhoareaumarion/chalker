/** The drawing of the wordmark: a chalk and its dust. */
export function BrandMark() {
  return (
    <svg className="brand-mark" viewBox="0 0 28 28" aria-hidden="true" focusable="false">
      <rect className="brand-chalk" x="3" y="9" width="17" height="11" rx="2.5" transform="rotate(-18 11.5 14.5)" />
      <circle className="brand-dust" cx="23" cy="21" r="1.6" />
      <circle className="brand-dust" cx="25" cy="15.5" r="1.1" />
      <circle className="brand-dust" cx="19.5" cy="24.5" r="1.1" />
    </svg>
  );
}
