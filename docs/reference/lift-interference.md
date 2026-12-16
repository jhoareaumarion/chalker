# Lifts that interfere: a rule by movement pattern

Research for the PR session (#566, epic #541), answering the owner: how does science define the interference between a front squat and a back squat, or a back squat and a deadlift? Proposal to replace rule 2 ("a shared principal muscle") of [Attempting a PR](pr-attempts.md). Searched 2026-12-16 on PubMed; every PMID below was checked with NCBI esummary; most were read as abstracts.

## 1. How the literature frames it

**"Interference" is not a defined term for two lifts.** In sports science, the *interference effect* means something else: endurance training blunting strength gains when both are trained over weeks (concurrent training) [1][2]. Nothing in the app's case is about that. Using the word in the UI is fine for athletes; in the docs, say "exercise order effect" or "residual fatigue".

What the literature does study, under other names:

- **Exercise order.** An exercise done later in a session gives fewer reps, whatever the muscle size; the effect is largest when the earlier exercise used the same muscles [3][4][5]. Over weeks, the exercise trained first gains more strength [6]. All these studies count reps at 8 to 20RM, not maximal singles.
- **Pre-exhaustion.** A same-muscle exercise just before a multi-joint lift lowers its reps and the activation of the shared muscles [7] (knee extension, then leg press).
- **Non-local fatigue.** Fatiguing muscles the next lift does not use barely changes its strength (effect size 0.11) [8]. So shared work, not general tiredness, is what matters.
- **Maximal lifts in sequence.** The only controlled pair of 1RMs found: a split squat 1RM did not lower a following back squat 1RM (+2.1 %, not significant, 14 untrained men) [9]. Heavy singles can even help a following power effort after a few minutes (potentiation) [21], but not reliably beyond a good warm-up.
- **Movement patterns.** Peer-reviewed research classifies *within* families (weightlifting pulling vs catching derivatives [18]; overhead pressing derivatives [20]) and compares the mechanics of pairs (front vs back squat [10]–[13]; squat vs deadlift [14][15]; sumo vs conventional [16]). The "squat, hinge, push, pull, carry" taxonomy is a coaching convention (practitioner [28]), not a tested model. Textbook order advice: power and technical lifts first, then multi-joint strength lifts, large muscle groups before small [25].

**No study found** measures two maximal attempts (1, 3 or 5RM) on any pair of the 24 lifts in one session: not squat then deadlift, not front after back squat, not clean after squat, not snatch then clean. Every pairwise answer below is inference from mechanics (how alike two movements are) plus the order studies (same-muscle work done first costs the second).

## 2. The specific pairs

| Pair | What exists | Strength of evidence |
| --- | --- | --- |
| Front squat / back squat | Same muscles: overall muscle recruitment equal [10]; at maximal loads only vastus medialis (more in front) and semitendinosus (more in back) differ, with more trunk lean in the back squat [11]. At the same relative load, knee extensor demands are comparable [12][13]. Same movement, same prime movers: the order studies apply directly. | Mechanics: good (4 small lab studies). Interference at 1RM: not measured; one study suggests a single maximal effort on a similar lift costs little [9]. |
| Back squat / deadlift | Overlap on hip extensors and back: back squat loads the hip more than a hex-bar deadlift, knee moments equal [14]; squat works hip and knee extensors together, RDL and hip thrust isolate the hip extensors [15]; sumo uses more quadriceps than conventional [16]. Recovery after 4 sets to failure is similar for squat, bench and deadlift, and the deadlift is not more fatiguing [17]. Powerlifting meets put the deadlift after the squat by rule [27], so lifters routinely max both, deadlift second. | Mechanics: moderate. Interference: no study; meet practice shows it is done, not what it costs. |
| Deadlift / clean | The clean's first pull is a deadlift-like lift from the floor; pulling derivatives are a continuum from deadlift to full clean [18]. Yet deadlift 1RM does not correlate with clean and jerk or snatch 1RM in trained weightlifters (r 0.20–0.58, n.s.), while front squat and overhead press do [19]: the limiting factors differ. | Weak. Coaching order puts the clean first [25]. |
| Clean / snatch | Same pull pattern, different grip and catch. Weightlifting competitions require the snatch then the clean and jerk at maximal effort in one session [26]: the sport is built on maxing both, snatch first. | Rules only; no measured cost. |
| Press variants (strict press, push press, push jerk, split jerk, Sots) | Same overhead pressing muscles; push press, push jerk and split jerk share the dip-and-drive and differ in how much the arms finish the lift [20]. | Mechanics: moderate (review of 13 studies). Interference: inferred. |
| Bench press / strict press | Shared anterior deltoid and triceps. In exercise order studies, a press done after the bench (or vice versa) gives fewer reps [3][4]. | Moderate for reps to failure; not measured at 1RM. |

**The honest answer to the owner:** science does not define interference between a front and a back squat. It shows they are nearly the same movement with the same muscles [10][11], and that same-muscle work done first lowers the next exercise [3][4][7]. So front then back squat is the strongest case of interference by inference. Back squat and deadlift share the hips and back but differ in knee demand [14][15]: a moderate case. Whether one maximal single costs much at all is unknown; the one test says probably little [9].

## 3. Proposed rule

Each lift has a **primary pattern** and may **contain** others (containment). Two lifts A and B interfere at the strongest level among:

1. the pair table for A's primary pattern and B's primary pattern;
2. a pattern contained in A against B's primary pattern, at the same-pattern level ("strong"), and vice versa. Two contained patterns are never compared with each other (a clean and a snatch both end in a squat, but the competition practice [26] shows they are maxed together);
3. the explicit pairs listed under the table.

Patterns: **Squat**, **Hinge** (hip extension), **Clean**, **Snatch**, **Overhead press**, **Jerk**, **Horizontal press**.

### Pattern per lift (the 24 seeded lifts)

| Lift | Primary | Contains |
| --- | --- | --- |
| Back squat | Squat | |
| Front squat | Squat | |
| Overhead squat | Squat | |
| Thruster | Squat | Overhead press (a push press) |
| Deadlift | Hinge | |
| Sumo deadlift | Hinge | |
| Romanian deadlift | Hinge | |
| Hip thrust | Hinge | |
| Bench press | Horizontal press | |
| Strict press | Overhead press | |
| Push press | Overhead press | |
| Sots press | Overhead press | |
| Push jerk | Jerk | |
| Split jerk | Jerk | |
| Clean | Clean | Squat (front squat catch) |
| Squat clean | Clean | Squat (front squat catch) |
| Hang clean | Clean | Squat, if the seed means a squat catch (CrossFit usage) |
| Power clean | Clean | |
| Hang power clean | Clean | |
| Muscle clean | Clean | |
| Clean and jerk | Clean | Squat (catch), Jerk |
| Snatch | Snatch | Squat (overhead squat catch) |
| Power snatch | Snatch | |
| Hang power snatch | Snatch | |

### Pair table (primary against primary)

| | Squat | Hinge | Clean | Snatch | Overhead press | Jerk | Horiz. press |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Squat** | strong | moderate | moderate | moderate | none | none | none |
| **Hinge** | | strong | moderate | moderate | none | none | none |
| **Clean** | | | strong | moderate | none | none | none |
| **Snatch** | | | | strong | none | none | none |
| **Overhead press** | | | | | strong | moderate | moderate |
| **Jerk** | | | | | | strong | none |
| **Horiz. press** | | | | | | | strong |

Reasons for the UI (French, a few words):

| Pair | Level | Reason | Basis |
| --- | --- | --- | --- |
| Squat–Squat | strong | même mouvement : squat | [10]–[13], [3][4] |
| Hinge–Hinge | strong | même mouvement : extension de hanche | [15][16] |
| Clean–Clean | strong | même mouvement : clean | [18] |
| Snatch–Snatch | strong | même mouvement : snatch | [18] |
| Overhead press–Overhead press | strong | même mouvement : développé | [20] |
| Jerk–Jerk | strong | même mouvement : jerk | [20] |
| Squat–Hinge | moderate | mêmes hanches et dos | [14][15] |
| Squat–Clean, Squat–Snatch | moderate | jambes déjà fatiguées | [19], inference |
| Hinge–Clean, Hinge–Snatch | moderate | même tirage depuis le sol | [18], inference |
| Clean–Snatch | moderate | même tirage olympique | [26], inference |
| Overhead press–Jerk | moderate | mêmes épaules, même impulsion | [20] |
| Overhead press–Horizontal press | moderate | mêmes épaules et triceps | [3][4] |
| contained pattern | strong | contient un front squat / un overhead squat / un jerk / un push press | containment |

Explicit pairs (rule 3):

- Push press with Push jerk and Split jerk: **strong**, "même impulsion des jambes" (identical dip-and-drive [20]).
- Sots press with Overhead squat and Snatch: **moderate**, "même position : overhead squat".

What it gives, for the owner's examples: Front squat + Back squat strong; Back squat + Deadlift moderate; Deadlift + Power clean moderate; Squat clean + Back squat strong (contains a front squat); Power clean + Back squat moderate; Snatch + Clean and jerk moderate; Strict press + Push press strong; Bench + Strict press moderate; Bench + Deadlift none; Hip thrust + Snatch moderate (was flagged by the muscle rule too, but now as "moderate", not on a par with two squats). Strength of evidence: "strong" rests on mechanics plus order studies; every "moderate" is inference; "none" follows [8].

Choices the owner may want to change: Hinge–Snatch and Hip thrust/RDL–Clean could be "none" (no floor pull in RDL or hip thrust); Overhead press–Horizontal press could be "none" for a single maximal effort. If the UI shows only one level, show "strong" and drop "moderate".

## 4. Rest between two maxed lifts

- **Within a lift:** 3 to 5 minutes between maximal attempts; 1, 3 and 5 minutes gave the same squat 1RM [22][23].
- **Between two lifts in a session:** no study. Competition practice: weightlifting puts the snatch before the clean and jerk [26], powerlifting the squat, then bench, then deadlift [27], each with the time a flight of lifters takes (tens of minutes; practitioner observation, not verified).
- **Across sessions:** after heavy squat work the thigh had recovered in about 33 hours [24]; velocity after 4 sets to failure took up to 72 hours to recover for the squat [17]. So a "strong" pair is best done on separate days; a "moderate" pair in the same session with the more technical lift first [25] (snatch, clean, jerk, squat, press, deadlift last). How long a break makes a moderate pair harmless is unknown; a suggested 5 to 10 minutes would be inference.

## 5. Gaps

No study of two maximal attempts on any pair of the catalogue; the order studies use reps to failure in mostly untrained or recreationally trained young men; mechanics studies have 8 to 16 people; none is of CrossFit athletes. The levels are an ordering by similarity of movement, not measured percentages. The warning should keep saying "may lower".

## Sources

1. Hickson (1980), interference of strength development by training for strength and endurance, PMID 7193134: https://pubmed.ncbi.nlm.nih.gov/7193134/ (title only)
2. Wilson et al. (2012), concurrent training, meta-analysis, PMID 22002517: https://pubmed.ncbi.nlm.nih.gov/22002517/ (title only)
3. Simão et al. (2012), exercise order in resistance training, review, PMID 22292516: https://pubmed.ncbi.nlm.nih.gov/22292516/
4. Simão et al. (2005), exercise order and reps (bench, pulldown, shoulder press...), PMID 15705026: https://pubmed.ncbi.nlm.nih.gov/15705026/
5. Spreuwenberg et al. (2006), back squat first vs after a whole-body session, PMID 16503673: https://pubmed.ncbi.nlm.nih.gov/16503673/
6. Nunes et al. (2021), exercise order and strength gains, systematic review, PMID 32077380: https://pubmed.ncbi.nlm.nih.gov/32077380/ (title only)
7. Augustsson et al. (2003), pre-exhaustion and leg press, 17 men, PMID 12741886: https://pubmed.ncbi.nlm.nih.gov/12741886/
8. Behm et al. (2021), non-local muscle fatigue, meta-analysis, PMID 33818751: https://pubmed.ncbi.nlm.nih.gov/33818751/
9. Urquhart et al. (2015), split squat and back squat 1RM in one session, 14 men, PMID 26102262: https://pubmed.ncbi.nlm.nih.gov/26102262/
10. Gullett et al. (2009), back vs front squat biomechanics and EMG, 15 people, PMID 19002072: https://pubmed.ncbi.nlm.nih.gov/19002072/
11. Yavuz et al. (2015), front vs back squat at maximal loads, kinematics and EMG, 12 people, PMID 25630691: https://pubmed.ncbi.nlm.nih.gov/25630691/
12. Krzyszkowski and Kipp (2020), load-dependent demands of back and front squat, 11 athletes, PMID 32544021: https://pubmed.ncbi.nlm.nih.gov/32544021/
13. Russell and Phillips (1989), front vs back squat, 8 men, PMID 2489844: https://pubmed.ncbi.nlm.nih.gov/2489844/
14. Stahl et al. (2024), back squat vs hex-bar deadlift biomechanics, 16 people, PMID 38662880: https://pubmed.ncbi.nlm.nih.gov/38662880/
15. Delgado et al. (2019), back squat, RDL and hip thrust EMG at 1RM, 8 men, PMID 31356511: https://pubmed.ncbi.nlm.nih.gov/31356511/
16. Escamilla et al. (2002), sumo vs conventional deadlift EMG, 13 players, PMID 11932579: https://pubmed.ncbi.nlm.nih.gov/11932579/
17. Belcher et al. (2019), recovery after squat, bench and deadlift, 12 men, PMID 30779596: https://pubmed.ncbi.nlm.nih.gov/30779596/
18. Suchomel et al. (2015), weightlifting pulling derivatives, review, PMID 25689955: https://pubmed.ncbi.nlm.nih.gov/25689955/ (title only)
19. Zecchin et al. (2023), foundation strength and weightlifting 1RMs, 19 weightlifters, PMID 36728004: https://pubmed.ncbi.nlm.nih.gov/36728004/
20. Soriano et al. (2019), weightlifting overhead pressing derivatives, review of 13 studies, PMID 30924081: https://pubmed.ncbi.nlm.nih.gov/30924081/
21. Seitz et al. (2014), back squat and power clean before a sprint, PMID 24155118: https://pubmed.ncbi.nlm.nih.gov/24155118/
22. Matuszak et al. (2003), rest between repeated squat 1RMs, 17 men, PMID 14636099: https://pubmed.ncbi.nlm.nih.gov/14636099/
23. de Salles et al. (2009), rest between sets, review, PMID 19691365: https://pubmed.ncbi.nlm.nih.gov/19691365/
24. Raastad and Hallén (2000), recovery after strength exercise, PMID 10929214: https://pubmed.ncbi.nlm.nih.gov/10929214/
25. Textbook: Sheppard and Triplett (2016), program design, in NSCA *Essentials*, as summarised by HPRC: https://www.hprc-online.org/physical-fitness/training-performance/choosing-right-exercises-optimize-your-resistance-training
26. Rules: IWF (2020), Technical and Competition Rules and Regulations: https://iwlf.in/wp-content/uploads/2021/03/IWF_TCRR_2020.pdf (as read for pr-attempts.md)
27. Rules: IPF Technical Rules, order squat, bench press, deadlift; not opened.
28. Practitioner: the "squat, hinge, push, pull, carry" taxonomy of strength coaches (e.g. Dan John); not opened, not peer-reviewed.
