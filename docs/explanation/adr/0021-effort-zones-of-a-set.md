# 0021. Effort zones of a set against the 1RM

- Status: accepted by the owner on 2026-12-15
- Date: 2026-12-12
- Issues: #142
- Builds on: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) part A

## Context

The owner, 2026-12-12: on the session detail, each set of a Force part shows its load as a percentage of the athlete's 1RM. The display is a pill, not a bare number. It is green, yellow or red depending on whether the load suits the reps: "100 % of the 1RM for 20 reps is too much, so red". The 1RM is shown in kilograms, with a marker when it is estimated.

ADR 0020 already gives the 1RM (`OneRepMaxes.Of`) and the reps in reserve (`SetEffort.RepsInReserve`, rule 4). That reserve stops at 0, so it cannot tell a set at the limit from a set far beyond it.

## Decision

**One more function in the domain, on the same prediction as rule 4:**

```csharp
public enum EffortZone { InReserve, NearMax, BeyondMax }

public static class SetEffort
{
    /// Null when loadKg is 0.
    public static EffortZone? Zone(int reps, decimal loadKg, OneRepMax max);
}
```

The **margin** is the possible reps of rule 4 (Epley inverted, rounded, at least 1 up to the max, 0 above it) minus the reps done, without the floor at 0.

| Zone | Rule | Colour | Icon | Words (accessible name) |
| --- | --- | --- | --- | --- |
| `InReserve` | margin 2 or more | green | check | "de la marge" |
| `NearMax` | margin from −1 to 1 | yellow | warning | "proche du max" |
| `BeyondMax` | margin −2 or less, or a load above the 1RM | red | arrow up | "au-delà du max" |

Examples, with a recorded 1RM of 100 kg: 6 × 80 kg is green (8 possible); 8 × 80 kg and 1 × 100 kg are yellow; 10 × 80 kg is red; 20 × 100 kg, the owner's example, is red (1 possible, 19 beyond); 1 × 101 kg is red (above the max).

**Display on the session detail** (Force parts, and movement lines as below):

- Next to the lift's name: "1RM 140 kg"; an estimate reads "1RM ≈ 121 kg (3RM)", the brackets naming the source and, when converted, the related lift: "(1RM Clean)". The value is rounded to 0.5 kg (ADR 0020, rule 6). "≈" was preferred to an asterisk, which needs a footnote out of sight on a phone, and to italics, which hardly show at 15 px and are not read out. Screen readers hear "estimé à".
- Each set group ends with the pill: the load as a whole percentage of the unrounded 1RM, the zone icon, and a fill in the zone colour up to the percentage, capped at 100 %. The fill width comes from a `data-fill` attribute in steps of 5 %, because the CSP forbids inline styles.
- A lift without a 1RM shows neither. A set at 0 kg shows no pill.
- The colours are six new tokens, `--effort-*` and `--on-effort-*`, with 7:1 for the label on each fill in both themes.

## Evidence and conventions

- **Reps in reserve as the measure of effort.** The RIR-based RPE scale (Zourdos et al., 2016; Helms et al., 2016) rates a set by the reps left before failure. RPE 10 is 0 in reserve, RPE 8 is 2. Coaches use it to prescribe effort independently of the athlete's exact 1RM.
- **2 in reserve as the green line.** Meta-analyses find similar strength gains with and without training to failure (Grgic et al., 2022). Hypertrophy stays similar as long as sets end close to failure (Refalo et al., 2023). Sets with 2 or more reps left are the bulk of usual strength programming, so they need no warning.
- **A band of one rep on each side for yellow.** The reps possible at a given percentage vary with the lift and the athlete: far more on a squat than on a bench press at 60 % (Hoeger et al., 1990; Shimano et al., 2006). The variation is widest at high reps, and an estimated 1RM adds its own error. Red is kept for sets that are at least 2 reps beyond the prediction, or above the max itself, so that one rep of formula error does not turn a set red.
- **Too light is not flagged.** Light sets are warm-ups, technique or volume. The owner asked about loads that are too heavy.

The studies were read from their abstracts. The thresholds are a convention, to be tuned on real sessions.

## Alternatives considered

- **The NSCA percentage table instead of Epley.** It is closer to practice at 1 to 10 reps, but it would be a second formula beside ADR 0020's single estimate.
- **Fixed percentage bands (under 70, 70 to 85, over 85 %).** They ignore the reps: 20 × 100 % would be no worse than 1 × 86 %.
- **Colouring the number only.** The design system forbids showing a number by colour alone (`components/numbers.md`).
- **A PR tag on a set above the 1RM.** A session set is not a record (#43): the red zone says "beyond", and entering the record stays a separate act.

## Consequences

- Correcting or adding an old record can change the colours of later sessions, as for the muscle map.
- Movement lines of the other parts show the same 1RM and pill when the movement is a lift and a set has its reps and a load in kg that is not a pair of bells. Identical sets share one pill. The zone judges the set as written: the fatigue of rounds and of the other movements is not counted.
- The design system gains the tokens, the `.effort`, `.lift-head`, `.lift-max` and `.set-row` classes, and a specimen.
