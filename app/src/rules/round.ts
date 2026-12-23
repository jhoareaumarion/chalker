// Math.Round of C# on a double. JavaScript's Math.round is neither: it rounds -2.5 to -2. For a decimal, Decimal.round.

/** `Math.Round(value, MidpointRounding.AwayFromZero)`: 2.5 gives 3, -2.5 gives -3. */
export function roundAwayFromZero(value: number): number {
  const whole = Math.trunc(value);
  return Math.abs(value - whole) >= 0.5 ? whole + Math.sign(value) : whole;
}

/** `Math.Round(value)`, the default of C#: 2.5 gives 2, 3.5 gives 4. */
export function roundToEven(value: number): number {
  const whole = Math.trunc(value);
  const rest = Math.abs(value - whole);
  return rest > 0.5 || (rest === 0.5 && whole % 2 !== 0) ? whole + Math.sign(value) : whole;
}
