/** The largest coefficient a C# decimal holds: 96 bits. */
const MAX = 2n ** 96n - 1n;
const MAX_SCALE = 28;

export type Rounding = "awayFromZero" | "toEven";

/** What an operation takes: a decimal, or a whole number. */
export type Operand = Decimal | number;

/**
 * A number with decimals, computed as the C# `decimal` does: exact as long as the result holds in 96 bits and 28
 * decimals, else rounded half to even at the last decimal that holds.
 *
 * Never compare two of them with `===`, which compares the objects; `<` and `>` throw.
 */
export class Decimal {
  // The value is coefficient / 10^scale, without zeros at the end: equal values have equal fields.
  readonly coefficient: bigint;
  readonly scale: number;

  private constructor(coefficient: bigint, scale: number) {
    let c = coefficient;
    let s = scale;
    while (s > 0 && c % 10n === 0n) {
      c /= 10n;
      s--;
    }
    this.coefficient = c;
    this.scale = s;
  }

  /** From a whole number, or from a text such as "102.5". */
  static of(value: number | string): Decimal {
    if (typeof value === "number") {
      if (!Number.isSafeInteger(value)) throw new RangeError(`${value} is not a whole number: write it as a text`);
      return new Decimal(BigInt(value), 0);
    }
    const match = /^(-?\d+)(?:\.(\d+))?$/.exec(value);
    if (!match) throw new RangeError(`"${value}" is not a decimal`);
    const decimals = match[2] ?? "";
    return Decimal.fit(BigInt(`${match[1]}${decimals}`), power(decimals.length));
  }

  /** The C# `(decimal)value` of a double, which .NET 11 converts exactly before it rounds. */
  static fromDouble(value: number): Decimal {
    if (!Number.isFinite(value)) throw new RangeError(`${value} is not a decimal`);
    let whole = value;
    let denominator = 1n;
    while (!Number.isInteger(whole)) {
      whole *= 2;
      denominator *= 2n;
    }
    return Decimal.fit(BigInt(whole), denominator);
  }

  plus(other: Operand): Decimal {
    const [a, b, scale] = align(this, other);
    return Decimal.exact(a + b, scale);
  }

  minus(other: Operand): Decimal {
    const [a, b, scale] = align(this, other);
    return Decimal.exact(a - b, scale);
  }

  times(other: Operand): Decimal {
    const by = decimal(other);
    return Decimal.exact(this.coefficient * by.coefficient, this.scale + by.scale);
  }

  dividedBy(other: Operand): Decimal {
    const [a, b] = align(this, other);
    if (b === 0n) throw new RangeError("Division by zero");
    return b < 0n ? Decimal.fit(-a, -b) : Decimal.fit(a, b);
  }

  /** `a % b`: what is left of the division, with the sign of this number. */
  remainder(other: Operand): Decimal {
    const [a, b, scale] = align(this, other);
    if (b === 0n) throw new RangeError("Division by zero");
    return new Decimal(a % b, scale);
  }

  /** `Math.Round(value, decimals, mode)`. The C# default is "toEven": the port says which one the rule uses. */
  round(decimals: number, rounding: Rounding): Decimal {
    if (this.scale <= decimals) return this;
    return new Decimal(divide(this.coefficient, power(this.scale - decimals), rounding), decimals);
  }

  /** `Math.Floor(value)`. */
  floor(): Decimal {
    const unit = power(this.scale);
    const whole = this.coefficient / unit;
    return new Decimal(whole * unit > this.coefficient ? whole - 1n : whole, 0);
  }

  /** `(int)value`: the whole part, towards zero. */
  toInteger(): number {
    return Number(this.coefficient / power(this.scale));
  }

  /** Below 0, 0 or above 0, as `sort` expects. */
  compare(other: Operand): number {
    const [a, b] = align(this, other);
    return a < b ? -1 : a > b ? 1 : 0;
  }

  equals(other: Operand): boolean {
    return this.compare(other) === 0;
  }

  lessThan(other: Operand): boolean {
    return this.compare(other) < 0;
  }

  greaterThan(other: Operand): boolean {
    return this.compare(other) > 0;
  }

  /** With a point, without zeros at the end: "102.5". Not for a screen, where a decimal takes a comma. */
  toString(): string {
    const negative = this.coefficient < 0n;
    const digits = (negative ? -this.coefficient : this.coefficient).toString().padStart(this.scale + 1, "0");
    const point = digits.length - this.scale;
    return (negative ? "-" : "") + digits.slice(0, point) + (this.scale > 0 ? `.${digits.slice(point)}` : "");
  }

  valueOf(): never {
    throw new TypeError("Compare and compute decimals with their methods");
  }

  /** coefficient / 10^scale, rounded only when it does not hold. */
  private static exact(coefficient: bigint, scale: number): Decimal {
    const holds = scale <= MAX_SCALE && coefficient <= MAX && coefficient >= -MAX;
    return holds ? new Decimal(coefficient, scale) : Decimal.fit(coefficient, power(scale));
  }

  /** numerator / denominator (above 0), at the last decimal that holds in 96 bits and 28 decimals. */
  private static fit(numerator: bigint, denominator: bigint): Decimal {
    for (let scale = MAX_SCALE; scale >= 0; scale--) {
      const coefficient = divide(numerator * power(scale), denominator, "toEven");
      if (coefficient <= MAX && coefficient >= -MAX) return new Decimal(coefficient, scale);
    }
    throw new RangeError("The result does not fit a decimal");
  }
}

const decimal = (value: Operand) => (value instanceof Decimal ? value : Decimal.of(value));

const power = (exponent: number) => 10n ** BigInt(exponent);

/** The coefficients of both at the same scale. */
function align(a: Decimal, other: Operand): [bigint, bigint, number] {
  const b = decimal(other);
  const scale = Math.max(a.scale, b.scale);
  return [a.coefficient * power(scale - a.scale), b.coefficient * power(scale - b.scale), scale];
}

function divide(numerator: bigint, denominator: bigint, rounding: Rounding): bigint {
  const quotient = numerator / denominator;
  const rest = numerator % denominator;
  const twice = 2n * (rest < 0n ? -rest : rest);
  if (twice < denominator || (twice === denominator && rounding === "toEven" && quotient % 2n === 0n)) return quotient;
  return quotient + (numerator < 0n ? -1n : 1n);
}
