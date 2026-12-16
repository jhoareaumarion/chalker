# Estimating a lift from other lifts, and the first PR

Research for the PR session (#566, epic #541), as a follow-up to [Attempting a PR](pr-attempts.md) (#542). Written 2026-12-16. Values are proposals for the owner; nothing here is decided.

In short:

- **Ratios between lifts** have almost no peer-reviewed support as ratios. Studies that test two lifts in the same people are few, small, and usually report only means (sumo/conventional deadlift, push press/push jerk/split jerk, thruster/clean and jerk, hip thrust/back squat, power clean/back squat). Most numbers come from coaching tables, derived from Soviet weightlifting norms, and from crowd-sourced strength standards. Those tables describe **weightlifters**, who are technically efficient, so applied to recreational CrossFit athletes they **overestimate** the Olympic lifts.
- **Proposed graph:** one reference lift per family, as ADR 0020 already does for the clean. A few cross-family links. At most two links per estimate. Choose the source with the smallest expected error; break ties by the most recent record, then by the lower estimate.
- **First PR with nothing to estimate from:** a ramp in sets of 3 from the empty bar. The athlete rates reps in reserve (RIR) after each set and stops at a set of 3 rated 0 to 1 RIR. That load becomes their first 3RM record. Olympic lifts ramp in singles and stop at the first miss or loss of form.

Throughout, "A/B = x" means 1RM of A = x × 1RM of B.

---

## Question 1: links between lifts

### What the evidence is

| Evidence | What it gives | Weight |
| --- | --- | --- |
| Studies testing both lifts' 1RM in the same people | A ratio, or means from which one can be derived, with n, sex and training level | Strongest available, but n = 14 to 73, and the spread between individuals is rarely reported |
| Correlation and regression studies in weightlifters [8][9][10] | How much of one lift is explained by another (r ≈ 0.7 to 0.84, R² ≈ 0.6) | Says the links exist and are loose: about 40 % of the variance is not explained |
| Coaching tables (Soviet-derived, Catalyst Athletics, Takano, Torokhtiy) [P1–P6] | Ranges of ratios | Practitioner consensus. Population is weightlifters, rarely stated; original Soviet sources not seen |
| Crowd-sourced standards (Strength Level, Symmetric Strength, Lift Vault) [P7–P9] | Ratios derived from their tables by level | Self-reported, unverified lifts; derived by us, not by them |

No study was found that reports the **individual spread** of any ratio (an SD of the ratio itself). Where an error is given below, it is inferred from the spread across levels and sources.

### Table of ratios

Level of evidence: **P** = peer-reviewed study testing both lifts; **C** = correlation only; **T** = practitioner tables that agree; **W** = one practitioner source, or tables that disagree; **N** = no source (convention).

| Ratio | Value (range) | Population | Sources | Level |
| --- | --- | --- | --- | --- |
| Front squat / Back squat | 0.82 (0.79–0.96, rises with level) | Weightlifters by level 0.82–0.96 [P4]; Catalyst 0.85–0.93 [P2]; crowd 0.80 [P8], 0.79–0.83 men [P7] | [P2][P4][P7][P8] | T. Two studies tested both lifts [1][2]; their 1RMs were not read |
| Overhead squat / Back squat | 0.65 (0.65–0.70) | Weightlifters | [P2] | W |
| Overhead squat / Snatch | 1.08 (1.06–1.10) | Soviet-derived, more than 2 years of training | [P3] | W. Recreational athletes are often mobility-limited |
| Thruster / Clean and jerk | ≈ 0.9; TH ≈ 0.81 × CJ + 10 kg (experienced men), 0.96 × CJ − 2 kg (beginner women) | 73 CrossFit athletes, 40 men and 33 women, at least 3 months of experience; r = 0.90–0.98 | [3] | P. The abstract prints the equations as "TH = 0.81*TH", a typo |
| Thruster / Front squat | 0.70 (0.57–0.76) | Crowd data | [P7] | W, but consistent with [3] |
| Deadlift / Back squat | 1.15 (1.10–1.30) | Raw powerlifters: median squat/deadlift 0.87 [P8]; crowd 1.16–1.21 [P7]; Lift Vault 1.1–1.3 [P9] | [P7][P8][P9] | T |
| Sumo / Conventional deadlift | 1.00 (0.96–1.12) | 47 deadlift-naive people (28 men, 19 women): 116.4 vs 115.6 kg, no difference [4]; crowd data disagree in direction [P7][P8] | [4][P7][P8] | P. The individual ratio depends on torso length [4] |
| Romanian deadlift / Deadlift | 0.75 (0.73–0.83) | Crowd data | [P7] | W. No study reports both 1RMs [5] |
| Hip thrust / Back squat | 1.1 (0.7–1.5) | 14 trained men: medians 160–162.5 vs 110–115 kg, about 1.4 [6]; crowd 0.69–1.31 men, 1.10–1.48 women [P7] | [6][P7] | P (n = 14) but very wide. Setup (bench, pad, depth) changes the load a lot |
| Strict press / Bench press | 0.65 (0.55–0.75) | Crowd and coaching [P7][P8][P9]. Only peer-reviewed link: dumbbell press 6RM = 0.42 × bench 6RM + 5.8 kg [7] | [7][P7][P8][P9] | T |
| Push press / Strict press | 1.30 (1.14–1.43) | Catalyst: press is 70–75 % of the push press [P2]; crowd 1.29–1.35 [P7], 1.14–1.26 [P8] | [P2][P7][P8] | T |
| Push jerk / Push press | 1.10 | 15 men: PP 1.0, PJ 1.1, SJ 1.2 kg per kg of body mass; 15 women: 0.8, 0.9, 0.9 [11] | [11][12] | P |
| Split jerk / Push press | 1.15 (1.12–1.2) | As above. The gaps are larger in weightlifters than in CrossFit athletes [12] | [11][12] | P |
| Push press / Jerk | 0.80 (0.75–0.85) | Weightlifters | [P2] | W. Consistent with [11] |
| Jerk (from rack) / Clean and jerk | 1.01 (1.00–1.02) | Soviet-derived | [P3] | W |
| Clean / Clean and jerk | 1.03 (1.01–1.04) | Soviet-derived; BoxRox 1.025 | [P3][P5] | T |
| Power clean / Clean | 0.85 (0.80–0.90) | Catalyst 0.80–0.90 [P2]; Soviet-derived power clean 84–88 % of C&J [P3]; "power lifts 87–90 % of full" [P6] | [P2][P3][P6] | T. Already in the seed |
| Hang clean / Clean | 0.90 (0.88–0.94) | Hang clean 91–95 % of C&J [P3], so 0.88–0.94 of the clean | [P3] | W. The seed used 0.95 until #546, which took 0.90 (ADR 0045) |
| Hang power clean / Clean | 0.80 | None found | | N. Seed convention |
| Muscle clean / Clean | 0.60 | None found | | N. Seed convention |
| Clean / Front squat | 0.80 (0.78–0.92) | Weightlifters: C&J/FS 0.78–0.83 developing, up to 0.94 elite [P4]; 0.85–0.90 [P2]; FS = 109–118 % of C&J [P3]. FS 1RM correlates with C&J (r = 0.72) [8]; 3RM FS is a main predictor of C&J in elite lifters [9] | [8][9][P2][P3][P4] | T + C. Overestimates athletes with weak technique |
| Clean / Back squat | 0.68 (0.54–0.80) | Weightlifters: BS 125–135 % of clean, so 0.74–0.80 [P1][P2]. 44 inexperienced college athletes: power clean 70.6 kg vs back squat 130.3 kg, so 0.54, meaning clean ≈ 0.64 [13] | [13][P1][P2] | T + P. Strongly level-dependent |
| Snatch / Clean and jerk | 0.80 (0.76–0.85) | Soviet-derived 0.78–0.82 [P1]; Catalyst 0.78–0.85 [P2]; by level 0.76–0.79 developing, 0.82–0.87 elite [P4] | [P1][P2][P4] | T (the most consistent ratio found) |
| Snatch / Back squat | 0.60 (0.60–0.82) | Weightlifters 0.60–0.65 developing [P2][P4]. Squat and snatch correlate at r = 0.84 after scaling, n = 65 [10] | [10][P2][P4] | T + C |
| Snatch / Front squat | (via C&J) ≈ 0.65 | FS correlates with snatch (r = 0.73) [8] | [8] | C |
| Power snatch / Snatch | 0.85 (0.80–0.90) | Catalyst 0.80–0.85 [P2]; Soviet-derived 0.85–0.88 [P3]; 0.87–0.90 [P6]; BoxRox 0.68 of C&J, about 0.82 [P5] | [P2][P3][P5][P6] | T |
| Hang power snatch / Snatch | 0.80 | None found. By analogy with hang power clean / clean | | N |
| Sots press / anything | — | No ratio found in any source | | N |

Not found anywhere: a ratio for the muscle clean or the Sots press, or a peer-reviewed ratio for the RDL. Also not found: Soviet ratios for the strict press, push press or deadlift (search snippets say the Soviet tables give none).

### Population caveat: the main source of error

The weightlifting ratios describe lifters whose technique converts most of their squat into a clean or a snatch. The evidence that this falls with level is consistent:

- Snatch/back squat runs from 0.60 for developing weightlifters to 0.82 for elite ones [P4].
- Front squat/back squat runs from 0.82 to 0.96 [P4].
- In inexperienced athletes the power clean is only 0.54 of the back squat [13].

So when Chalker estimates a **technical lift from a strength lift** (clean from back squat, snatch from clean and jerk), it should use the **low end** of the range. An overestimate there means a missed lift, or a dangerous one. Estimating a **strength lift from a technical one** (back squat from clean) errs the other way: the athlete's technique caps the clean, so the estimate comes out too low. That direction is safe but useless, and the inverse ratio should not be used for it (see the graph rule "direction").

### Proposed graph

Keep ADR 0020's model: each lift has a ratio to the reference of its family, and a conversion inside a family is `source 1RM × ratio(lift) / ratio(source)`. Add a few **cross-family links between references**, and an **error class** on each link to rank sources.

Error classes, inferred from the spread of the ranges above (not measured):

- **A ≈ 5 %**: variant of the same lift.
- **B ≈ 8 %**: same family, different pattern.
- **C ≈ 12 %**: across families, or level-dependent.
- **D ≥ 15 %**: no evidence.

**Family ratios (to the family reference)**

| Family (reference) | Lift: ratio, class |
| --- | --- |
| squat (Back squat 1.00) | Front squat 0.82 B; Overhead squat 0.65 C; Thruster 0.57 C (= 0.70 × FS) |
| deadlift (Deadlift 1.00) | Sumo deadlift 1.00 A; Romanian deadlift 0.75 B; Hip thrust: see below |
| press (Strict press 1.00) | Bench press 1.55 B; Push press 1.30 B; Push jerk 1.43 B (1.10 × PP); Split jerk 1.50 B (1.15 × PP) |
| clean (Clean 1.00) | Squat clean 1.00 A; Power clean 0.85 A; Hang clean 0.90 B (proposed instead of 0.95); Hang power clean 0.80 D; Muscle clean 0.60 D; Clean and jerk 0.97 B |
| snatch (Snatch 1.00) | Power snatch 0.85 A; Hang power snatch 0.80 D; Sots press: none |

**Cross-family links (between lifts, used only when the family has no record)**

| To estimate | From, closest first: ratio, class |
| --- | --- |
| Clean (family) | Front squat × 0.80 C; Back squat × 0.68 C |
| Snatch (family) | Clean and jerk × 0.78 C (low end); Clean × 0.76 C; Front squat × 0.62 C; Back squat × 0.55 D (low end for recreational athletes) |
| Overhead squat | Snatch × 1.05 C (lower than the Soviet 1.08 for mobility); else family ratio from Back squat |
| Thruster | Clean and jerk × 0.90 B (peer-reviewed, CrossFit athletes [3]); else Front squat × 0.70 C |
| Split jerk, Push jerk | Clean and jerk × 1.00 (split) or × 0.95 (push) C; else family ratio from Push press |
| Deadlift (family) | Back squat × 1.15 C |
| Back squat (family) | Deadlift ÷ 1.15 C; Front squat ÷ 0.82 B (from the squat family); **never from an Olympic lift** |
| Strict press (family) | Push press ÷ 1.30 B; Bench press × 0.65 B (from the family); **never from a jerk** (technique-limited) |
| Hip thrust | Back squat × 1.1 D. Never used as a source |
| Sots press, Muscle clean, Hang power snatch | No estimate proposed (D); or convention only, clearly labelled |

**Rules**

1. **Own records first** (ADR 0020 rules 2 and 3 unchanged).
2. **Direction.** Use a link only in the direction listed. A technique-limited lift (clean, snatch, jerk, C&J, Sots press, muscle clean) is never a source for a strength lift. A hip thrust is never a source.
3. **Choosing among sources.** Take the path with the smallest total error, adding errors in quadrature: A+B ≈ 9 %, B+C ≈ 14 %. On a tie, take the most recent record (as ADR 0020 does today). If two tied paths still differ by more than 10 %, take the **lower** estimate. Do not average: one stale or technique-capped record would pull the result without warning.
4. **At most two links** (for example Back squat → Front squat → Clean), and never two class C links.

**Is chaining defensible?** Within limits. If the errors are independent, they add roughly in quadrature:

- Two class B links: about 11 %.
- A class B and a class C link: about 14 %.
- Two class C links: about 17 %.

On a 100 kg lift, 17 % means plus or minus 17 kg, too wide to plan attempts from. The errors are not fully independent either: a recreational athlete is below the weightlifting norm on every technical link at once. That bias compounds rather than cancels, and it points towards overestimation. Hence the cap of two links and no two C links, and the low-end ratios on technical lifts. ADR 0020 today forbids any chaining ("a converted value is never converted again"). Keeping that rule is the safe option: it simply leaves more lifts without an estimate.

For scale: the best models in the literature predict the snatch to about 3 to 9 kg and the clean and jerk to about 3 to 7 kg, using several lifts at once in elite lifters [9]. A single ratio in a recreational athlete will do worse.

---

## Question 2: the first PR

### What science offers

**Direct 1RM test (NSCA, ACSM)** [14][15]:

- Warm up with a set of 5 to 10 reps.
- Then a set of 3 to 5 reps, adding 5 to 10 % (upper body) or 10 to 20 % (lower body). Rest 2 min.
- Then a near-maximal set of 2 to 3 reps, with the same increments. Rest 2 to 4 min.
- Then single attempts with the same increments, reaching the 1RM within 3 to 5 attempts.
- After a miss, rest 2 to 4 min and remove 2.5 to 5 % (upper) or 5 to 10 % (lower).

ACSM, as quoted by secondary sources, gives 3 to 5 min of rest and a 1RM within about 4 trials, starting at 50 to 70 % of perceived capacity. The ACSM text itself was not opened. Every protocol assumes the tester can guess a near-maximal load, which is exactly what is missing here.

**Familiarisation and novices:**

- The 1RM is reliable even without a familiarisation session [16].
- Beginners gain 4 to 11 % over repeated tests; athletes with more than 2 years of training do not [17].
- A beginner's first max is therefore a floor that will rise quickly, which is acceptable for a first record.
- Supervised 1RM testing caused no injuries in 96 children [18] and is generally reported as safe with proper procedure. The safety data come from supervised, mostly machine-based tests, not from unsupervised barbell lifts. The NSCA advises against multiple-rep tests beyond 5 reps on power lifts, because form breaks down [14].

**Prediction from submaximal reps:**

- A 5RM predicts the 1RM best: the bench 1RM is predicted within about 3 kg, the leg press within about 16 kg [19].
- Equations should not be used above 10 reps [19].
- The equations underestimated the deadlift 1RM by 9 to 14 % in untrained students [20].
- In a meta-regression of 269 studies, the reps-at-%1RM relationship varies little with sex, age or training status, but between individuals it varies widely [21]. A 5RM sits nearer 90 % of the 1RM than the 86 % Epley implies.
- Chalker already uses Epley (3RM × 1.1, 5RM × 7/6). It is accurate enough at 3 to 5 reps and not validated on the Olympic lifts.

**RIR/RPE:**

- The RIR-based RPE scale (RPE 10 = 0 RIR, RPE 9 = 1 RIR, and so on) tracks bar velocity and %1RM closely [22][23].
- It is more accurate close to failure. In sets of about 16 reps at 70 %, the error was about 2 reps at a stated 1 RIR, and about 5 reps at a stated 5 RIR; errors grew with the number of reps in the set [24].
- Novices and experienced lifters were equally accurate in two studies [25][26].
- An estimated-reps-to-failure scale predicted failure well in trained bodybuilders [27].
- So: rate RIR on **short sets (3 reps)** and only trust the rating when it is **low (≤ 2)**.

**Load–velocity:**

- Predicting the 1RM from warm-up sets up to 90 % gave an individual error of up to +28 % [28].
- It needs a velocity device anyway. Not relevant for Chalker.

### Recommended protocol: "Find your first record"

Use it on a lift with no record and no usable estimate. The goal is a safe first **3RM** for strength lifts, a 1RM for Olympic lifts, and a starting load for training. It is not a true max: it is a floor the next PR session will beat.

**Strength lifts** (squats, deadlifts, hip thrust, presses, bench):

| Step | Load | Reps | After the set |
| --- | --- | --- | --- |
| 1 | Empty bar, 20 kg (15 kg bar if the athlete uses one) | 8 to 10, technique | 1 min |
| 2 onwards | Previous + step (below) | 3 | Rate RIR: "how many more good reps?" Rest 2 min; 3 min once RIR ≤ 3 |
| Stop | | | When a set of 3 is rated **RIR 0 to 1**, or form breaks, or the bar slows clearly. Record that load as the **3RM** |
| If a set is failed | | | Stop. Record the last completed set of 3 as the 3RM |

Step size by the last RIR:

| Last RIR | Lower body (squats, deadlifts, hip thrust) | Upper body (presses, bench) |
| --- | --- | --- |
| 5 or more ("easy") | +10 kg (+20 kg for deadlift and hip thrust while very easy) | +5 kg |
| 3 to 4 | +5 kg | +2.5 kg |
| 2 | +2.5 kg | +1 to 2.5 kg |

- Aim for 6 to 10 sets. If the athlete is still at RIR ≥ 3 after 10 sets, offer to finish next session from the current load, so the ramp does not turn into volume.
- Why sets of 3:
  - RIR is accurate near failure and on short sets [24].
  - The 3RM and 5RM are the best predictors of the 1RM [19].
  - Chalker already converts a 3RM to a 1RM.
  - A failed triple at RIR 1 costs less than a failed single for a novice without a spotter.
- The recorded 3RM will be slightly below the athlete's true 3RM: RIR "1" often hides 1 to 2 more reps [24]. That error is in the safe direction.

**Olympic lifts** (cleans, snatches, jerks, C&J, thruster, overhead squat):

- Empty bar (or a technique bar) for 2 × 3. Then singles (doubles while the bar is light). Rest 2 min.
- Steps: +10 kg while fast and clean, then +5 kg, then +2 to 2.5 kg.
- Stop at the first miss, a technique fault (pressing out, catching high or soft, a rounded back), or a second miss at the same load. Record the heaviest good single as the **1RM**.
- RIR is not meaningful for these lifts, which are limited by technique. Neither the equations nor RIR are validated on them.

**Safety notes the page should carry:** use collars and a safe way to bail (bumper plates, safety arms or a spotter for the squat and bench). Stop on pain. No ramp to RIR 0 on the first day of a lift the athlete has never done; there, stop at RIR 2 and record nothing, or record it as "estimation".

### Presenting an estimate

- **Label and source:** "estimation", plus the lift it comes from and the path, e.g. "≈ 68 kg, estimation d'après Front squat". This is already ADR 0020 rule 6. Add "via Back squat" when two links are used.
- **Round down**, to 1 kg or to a loadable 2.5 kg, never up.
- **Show uncertainty** through the error class: either a range (± 10 % for class C) or a qualifier like "estimation large". Keep the number, because the athlete needs a load.
- **In the PR attempt (pr-attempts.md):** for a converted estimate, do not set a fixed target.
  - Warm up at 50, 70 and 80 % of the estimate.
  - Attempt singles at about 88, 94 and 100 %.
  - Continue in +2.5 % steps only while each single feels like RPE ≤ 8.5, and stop at the first miss.
  - This is the existing "T = R when estimated" rule, made open-ended. For class C paths, consider aiming at 95 % of the estimate.
- Replace the estimate as soon as the athlete has a record of their own. The record always wins.

---

## Open questions for the owner

1. **Chaining:** keep ADR 0020's "never converted twice" (fewer estimates, safer), or allow two links with the error ranking?
2. **Cross-family links at all?** They are class C (about 12 %) and biased upwards for recreational athletes. An alternative is family links only, plus the thruster ← C&J link (peer-reviewed in CrossFit athletes).
3. **Hang clean:** keep 0.95, or use 0.90 as the only practitioner source suggests?
4. **No estimate** for Sots press, Muscle clean, Hang power snatch and Hip thrust (or keep the conventions, clearly labelled)?
5. **Level:** should ratios depend on the athlete's training age or sex? The sources show level matters most. Sex mainly changes the spread [11]. Chalker does not seem to store training age.
6. **First-record ramp:** record a 3RM (proposed) or a 5RM? Should the 20 kg start be skipped when the athlete has a class C estimate (start at 50 % of it instead)?
7. Is the **rounding** to 1 kg (current pr-attempts.md) or 2.5 kg (loadable plates) for estimates?

## Limits of this search

- Not systematic. One agent searched PubMed through E-utilities, and a second searched practitioner sites, both on 2026-12-16. Every PMID below was retrieved from PubMed by E-utilities; abstracts were read, plus two full texts ([4] and [6]).
- Two studies hold both front and back squat 1RMs [1][2], and one holds squat, RDL and hip thrust 1RMs (Delgado et al. 2019, PMID 31356511). They are paywalled and their numbers were not read.
- The Soviet primary sources (Medvedyev, Roman, Laputin and Oleshko) were not seen; [P1], [P3] and [P6] reproduce them without page references.
- The crowd-sourced ratios were derived by us from standards tables.

## Sources

Peer-reviewed (each checked in PubMed by E-utilities):

1. Kasovic J, Martin B, Fahs CA (2019). Kinematic differences between the front and back squat and conventional and sumo deadlift. *J Strength Cond Res* 33(12):3213-9. 24 men and women, 1RM of all four lifts. doi:10.1519/JSC.0000000000003377. https://pubmed.ncbi.nlm.nih.gov/31567791/
2. Yavuz HU et al. (2015). Kinematic and EMG activities during front and back squat variations in maximum loads. *J Sports Sci* 33(10):1058-66. https://pubmed.ncbi.nlm.nih.gov/25630691/
3. Oliver-López A et al. (2025). Prediction of thruster maximum load using clean and jerk 1RM in CrossFit athletes. *J Sports Med Phys Fitness*. doi:10.23736/S0022-4707.25.16660-7. https://pubmed.ncbi.nlm.nih.gov/40131349/
4. Cholewa JM et al. (2019). Anthropometrical determinants of deadlift variant performance. *J Sports Sci Med* 18(3):448-53. Full text: https://pmc.ncbi.nlm.nih.gov/articles/PMC6683626/
5. Lee S et al. (2018). An electromyographic and kinetic comparison of conventional and Romanian deadlifts. *J Exerc Sci Fit*. RDL 1RM only. https://pmc.ncbi.nlm.nih.gov/articles/PMC6323186/
6. Hammond A et al. (2019). The effects of back squat versus hip thrust training. *PeerJ* 7:e7337, Table 2. doi:10.7717/peerj.7337. https://pmc.ncbi.nlm.nih.gov/articles/PMC6662562/
7. Wong DP et al. (2013). Using bench press load to predict upper body exercise loads. *J Sports Sci Med* 12(1):38-43. https://pubmed.ncbi.nlm.nih.gov/24149723/
8. Zecchin A et al. (2023). Association between foundation strength and weightlifting exercises in highly trained weightlifters. *J Strength Cond Res* 37(7):1375-81. https://pubmed.ncbi.nlm.nih.gov/36728004/
9. Sandau I, Kipp K (2025). Prediction of snatch and clean and jerk performance from physical performance measures in elite male weightlifters. *J Strength Cond Res* 39(1):33-40. https://pubmed.ncbi.nlm.nih.gov/39316791/
10. Stone MH et al. (2005). Relationship of maximum strength to weightlifting performance. *Med Sci Sports Exerc* 37(6). https://pubmed.ncbi.nlm.nih.gov/15947731/
11. Soriano MA et al. (2022). Does sex impact the differences in 1RM across weightlifting overhead pressing exercises? *J Strength Cond Res* 36(7):1930-5. https://pubmed.ncbi.nlm.nih.gov/32732776/
12. Soriano MA et al. (2020). Comparison of 1RM performance across 3 weightlifting overhead pressing exercises and sport groups. *Int J Sports Physiol Perform* 15(6):862-7. https://pubmed.ncbi.nlm.nih.gov/32150725/
13. Comfort P, McMahon JJ (2015). Reliability of maximal back squat and power clean performances in inexperienced athletes. *J Strength Cond Res* 29(11):3089-96. https://pubmed.ncbi.nlm.nih.gov/25559912/
14. NSCA protocol (Haff and Triplett, *Essentials of Strength Training and Conditioning*, 4th ed.), as reproduced by HPRC, "One rep max for strength" (opened): https://www.hprc-online.org/articles/one-rep-max-for-strength
15. ACSM, *Guidelines for Exercise Testing and Prescription*. Not opened; the protocol is as quoted secondarily (see [14] and pr-attempts.md).
16. Grgic J et al. (2020). Test–retest reliability of the 1RM, systematic review. https://pubmed.ncbi.nlm.nih.gov/32681399/
17. Ritti-Dias RM et al. (2011). Influence of training experience on the reliability of the 1RM. https://pubmed.ncbi.nlm.nih.gov/21522076/
18. Faigenbaum AD et al. (2003). Maximal strength testing in healthy children. *J Strength Cond Res* 17(1):162-6. https://pubmed.ncbi.nlm.nih.gov/12580672/
19. Reynolds JM et al. (2006). Prediction of 1RM strength from multiple RM testing and anthropometry. *J Strength Cond Res* 20(3). https://pubmed.ncbi.nlm.nih.gov/16937972/
20. LeSuer DA et al. (1997), accuracy of prediction equations on bench, squat and deadlift, read through Eston and Evans (2009): https://pmc.ncbi.nlm.nih.gov/articles/PMC3761544/
21. Nuzzo JL et al. (2024). Maximal number of repetitions at percentages of the 1RM: meta-regression. *Sports Med*. doi:10.1007/s40279-023-01937-7. https://pubmed.ncbi.nlm.nih.gov/37792272/
22. Zourdos MC et al. (2016). Novel resistance training-specific RPE scale measuring repetitions in reserve. *J Strength Cond Res*. doi:10.1519/JSC.0000000000001049. https://pubmed.ncbi.nlm.nih.gov/26049792/
23. Helms ER et al. (2017). RPE and velocity relationships for the back squat, bench press and deadlift in powerlifters. *J Strength Cond Res* 31(2):292-7. https://pubmed.ncbi.nlm.nih.gov/27243918/
24. Zourdos MC et al. (2021). Proximity to failure and total repetitions influence accuracy of intraset RIR. *J Strength Cond Res* 35(2S):S158-65. https://pubmed.ncbi.nlm.nih.gov/30747900/
25. Remmert JF et al. (2023). Accuracy of predicted intraset RIR among trained and untrained men and women. *Percept Mot Skills*. https://pubmed.ncbi.nlm.nih.gov/37036795/
26. Droguett FAB et al. (2026). Objective accuracy in estimating RIR in the back squat: experienced vs novice. *J Hum Kinet*. https://pubmed.ncbi.nlm.nih.gov/42211811/
27. Hackett DA et al. (2012). A novel scale to assess resistance-exercise effort. *J Sports Sci*. https://pubmed.ncbi.nlm.nih.gov/22873691/
28. Banyard HG et al. (2017). Reliability and validity of the load–velocity relationship to predict the 1RM back squat. *J Strength Cond Res* 31(7):1897-904. https://pubmed.ncbi.nlm.nih.gov/27669192/

Practitioner sources (coaching or crowd data, not peer-reviewed; each opened by the research agent on 2026-12-16):

- P1. Takano B, "Weightlifting programming modifications" (Soviet coaches' ratios, unnamed): https://sportsedtv.com/blog/weightlifting-programming-modifications-balancing-strength-speed-and-intensity
- P2. Everett G (Catalyst Athletics, 2013), "The relation of snatch, clean & jerk and squat weights", and its Table 33.3: https://www.catalystathletics.com/article/1786/The-Relation-of-Snatch-Clean-Jerk-and-Squat-Weights/ and https://www.catalystathletics.com/articles/images/liftRatios.jpg
- P3. Putsov S, "How to determine your PR" (USSR team method, 1970s): https://torokhtiy.com/blogs/guides/how-to-determine-your-pr
- P4. OlyLiftPlan, "Strength ratios in Olympic weightlifting" (Soviet-derived, by level): https://www.olyliftplan.com/learn/snatch-clean-jerk-ratio
- P5. Hudson RW (BoxRox, 2021), "How to calculate strength with weightlifting ratios": https://www.boxrox.com/?p=133994
- P6. Notes on Roman, *Training of the Weightlifter* (blog): https://chinfl.blogspot.com/2014/01/soviet-style-programming.html
- P7. Strength Level comparison pages (crowd data), e.g. https://strengthlevel.com/strength-standards/squat-vs-front-squat , …/squat-vs-deadlift , …/deadlift-vs-sumo-deadlift , …/deadlift-vs-romanian-deadlift , …/squat-vs-hip-thrust , …/front-squat-vs-thruster , …/bench-press-vs-shoulder-press , …/shoulder-press-vs-push-press
- P8. Symmetric Strength, about page and standards: https://symmetricstrength.com/about and https://symmetricstrength.com/standards/front-squat (and the other lifts)
- P9. Lift Vault, strength ratio calculator (Thibaudeau and Poliquin table): https://liftvault.com/resources/strength-ratio-calculator/
