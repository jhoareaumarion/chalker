# Attempting a PR, and lifts that interfere

Research for the PR session (#541, #542): how Chalker should suggest a warm-up ramp and attempts for a lift whose 1RM, 3RM or 5RM PR an athlete wants to beat, and which lifts interfere when they are attempted in the same session. The values below are proposals for the owner to sign off; the ADR of #543 decides how Chalker uses them.

In short: the warm-up and attempt protocol rests on a textbook protocol (NSCA) and on reliability studies; the target above the PR and the order of the attempts come from powerlifting data and from the day-to-day variation of a 1RM; the interference between two lifts is measured only for rep work to failure, never for PR attempts, so the list of pairs is inference from shared muscles.

## Protocol of a PR attempt

### Reference load and target

The **reference load** R is the athlete's PR for the rep count attempted, as Chalker computes it on the session's date (ADR 0020):

| Attempt | R, in this order |
| --- | --- |
| 1RM | the 1RM PR; else the 1RM estimated from the 3RM or 5RM PR, or converted from a related lift (ADR 0020 rules 2 and 3) |
| 3RM | the 3RM PR; else the 1RM (recorded or estimated) ÷ 1.1 |
| 5RM | the 5RM PR; else the 1RM (recorded or estimated) × 6/7 |

The conversions are those of ADR 0020 read backwards, so the suggestion never disagrees with the 1RM Chalker already shows.

The **target** T is the load of the last attempt:

- With a record of the athlete's own at that rep count: **T = R × 1.025**, rounded to the nearest kilogram, and at least R + 1 kg.
- With R estimated or converted: **T = R**, the estimate itself. The attempt then gives the athlete a real PR rather than chasing a figure that may be several percent off (see "Without a record").
- With no R at all: no suggestion; the athlete records a PR first.

Why 2.5 %: the 1RM of resistance-trained people varies by about 3.3 % from one test to the next (median coefficient of variation, [1]), and the smallest real change in a back squat or a power clean is about 5 % [2]. A target within that band is one the athlete can reach on a good day without a training cycle. This step from variation to target is inference: no study gives a target above a recent PR for recreational athletes.

### Ramp and attempts

Percentages of R for the warm-up, of T for the attempts. Loads are rounded to the nearest kilogram.

**1RM**

| Set | Reps | Load | Rest after |
| --- | --- | --- | --- |
| Warm-up 1 | 5 | 50 % of R | 1 min |
| Warm-up 2 | 3 | 70 % of R | 2 min |
| Warm-up 3 | 1 | 85 % of R | 3 min |
| Attempt 1 | 1 | 92 % of T | 3 min |
| Attempt 2 | 1 | 97 % of T | 3 min |
| Attempt 3 | 1 | T | — |

**3RM and 5RM**

| Set | Reps | Load | Rest after |
| --- | --- | --- | --- |
| Warm-up 1 | 5 | 50 % of R | 1 min |
| Warm-up 2 | 3 | 70 % of R | 2 min |
| Warm-up 3 | 2 | 85 % of R | 3 min |
| Attempt 1 | 3 or 5 | 95 % of T | 4 min |
| Attempt 2 | 3 or 5 | T | — |

After a missed attempt the athlete repeats the load once or lowers it by 2.5 to 5 % [3]; Chalker suggests nothing more, the athlete changes the plan or the logged sets as they go.

What this rests on:

- **Shape of the ramp.** The NSCA protocol: a light set of 5 to 10 reps, a set of 3 to 5, a near-maximal set of 2 to 3, then attempts, the 1RM reached in three to five attempts [3][4]. In 32 reliability studies, the warm-up was 1 to 3 submaximal sets at 40 to 80 % for 1 to 10 reps, with 3 to 8 attempts [1]. The 85 % single is a convention that keeps the heaviest warm-up below the first attempt.
- **Order of the attempts.** Elite powerlifters open at about 91 % of their third attempt, then add about 5 % and about 3 % [5]. In 93,333 raw powerlifters, third attempts succeed less often than second ones, and success falls with large jumps: above about 10 kg on the bench for men, 4 kg for women's third attempt, 20 kg on the squat and deadlift for men [6]. 92 %, 97 % and 100 % of T follow that shape with smaller jumps, which fit a target only 2.5 % above the PR.
- **Two attempts at 3 and 5 reps.** No protocol for a 3RM or 5RM was found; the NSCA protocol is said to apply to multiple-rep tests [4]. A failed set of 5 costs more than a failed single, hence one attempt fewer. Convention.
- **Rest.** A second back squat 1RM succeeded after 1, 3 or 5 min of rest with no significant difference, though in 13 of 17 men after 1 min against 16 after 3 and 15 after 5 [7]; a review finds 1 min may be enough and 3 to 5 min safer [8]. NSCA gives 2 to 4 min between attempts [3]. 3 min, and 4 before a multiple-rep attempt, sit inside both.
- **Warm-up.** Adding a light general warm-up before the specific sets improved a leg press 1RM by 8.4 % [9]; 15 min at moderate intensity lowered it [10]. No study compares a specific barbell warm-up with none on a 1RM, nor says how many warm-up sets start to tire [11][12]. Three sets is the low end of the NSCA protocol. The app proposes a general warm-up before the first lift ([0077](../explanation/adr/0077-warm-up-of-a-pr-session.md)).
- **No familiarisation session.** The 1RM is reliable without one (median ICC 0.96 without, 0.98 with) [1]; athletes with more than two years of training do not improve across repeated tests, beginners gain 4 to 11 % [13]. A PR session suits trained athletes; a beginner's first PRs come from ordinary sessions.

### Olympic lifts

Snatch, Clean, Squat clean, Power clean, Hang power clean, Hang clean, Clean and jerk, Power snatch, Hang power snatch, Push jerk and Split jerk are limited by technique as much as by strength (see the research on the supports of each lift, #525).

- **1RM only.** A 3RM or 5RM of a snatch or a clean is rarely tested, and power lifts are said to lose reliability with reps because form breaks down [4]. Proposed: a PR session offers these lifts at 1 rep only.
- **Ramp in singles and doubles**: 3 at 50 %, 2 at 70 %, 1 at 80 %, 1 at 88 % of R, then attempts at 94 %, 97 % and 100 % of T, 2 min between attempts. In competition a lifter has three attempts per lift, a bar in whole kilograms, an automatic 1 kg increase after a good lift and 1 to 2 min on the clock [14]. Success falls from about 86 % on the first attempt to 51 to 63 % on the third, even among world medallists [15].
- No study of jump size against success in weightlifting was found; the ramp is convention.

### Without a record

- An estimated 1RM may be several percent off. A 5RM predicts a bench press 1RM within about 3 kg [16], but the equations underestimated the deadlift by 9 to 14 % in untrained students [17], and a 5RM sits closer to 90 % of the 1RM than the 86 % of Epley in a meta-regression of 269 studies [18]. Hence T = R when R is estimated: the athlete goes up from the ramp and stops where they stop.
- With neither a record at the rep count nor a 1RM, Chalker has no load to start from and suggests nothing.

### Length of a lift

At the rest times above, one lift at 1RM takes about 20 minutes with its warm-up, one at 3RM or 5RM about 15. Three lifts fill an hour. The ADR decides whether that bounds the number of lifts or the cap of each Force part (ADR 0017 requires a cap).

## Lifts that interfere

> The owner found the shared-principal-muscle rule below too broad (2026-12-16). A rule by movement pattern, at two levels, is proposed in [Lifts that interfere: a rule by movement pattern](lift-interference.md).

### What research says

- **An exercise done later in a session does worse.** This holds whatever the size of the muscles [19][20][21]. A back squat at 85 % gave 8.0 reps first and 5.4 after a whole-body session [22]; a bench press gave less force after a military press and triceps work [23].
- **Only shared muscles matter.** Fatiguing muscles that the next lift does not use has a trivial effect on its strength (effect size 0.11) and power (−0.01) [24].
- **Fatigue also changes technique.** Prior fatigue of the chest slowed the bench press and shifted the work to the triceps [25][26]. Nothing was measured on Olympic lifts after heavy squats.
- **But maximal attempts are low in volume.** All the studies above count reps to failure at 8 to 20RM. The only 1RM after another 1RM found was a split squat 1RM before a back squat 1RM, which did not lower it (+2.1 %, not significant, 14 untrained men) [27]. A heavy single followed by minutes of rest can even help a following power effort [28][29], though this may be no more than a good warm-up [30][31].
- **The fatigue lasts.** After 3RM squat work, the thigh had lost 12 to 14 % and recovered in 33 hours [32]. Same session is the right scope for a warning.

No controlled study was found of squat and deadlift in one session, of the meet order on the deadlift, of a snatch or clean after heavy squats, of a deadlift before cleans, or of any combination of 1 to 5RM attempts on these lifts.

So the warning must say "may lower", not "lowers".

### Proposed rule

Two chosen lifts interfere when:

1. they are of the same `family` in `seed/movements.json`; or
2. they share a `principal` muscle in the seed; or
3. one contains the other and rule 1 or 2 misses it: Clean and jerk with Push jerk, Split jerk and Push press.

Rules 1 and 2 read only data Chalker already has. Rule 2 follows [24]; how much shared muscle makes a lift worse is not graded by any source, so the rule has one level, which fits a warning that only names the lifts.

What the rule gives on the 24 seeded lifts:

| Lifts | Interfere with |
| --- | --- |
| Squats (Back, Front, Overhead), Thruster | each other; every deadlift and Hip thrust; every clean and snatch (glutes, quads). Thruster also with the presses, jerks, Muscle clean and Sots press (delts) |
| Deadlifts (Deadlift, Sumo, Romanian), Hip thrust | each other; every squat; every clean and snatch (glutes, erectors) |
| Cleans, Clean and jerk | each other; every squat, deadlift and snatch (glutes). Clean and jerk also with the jerks and Push press (rule 3); Muscle clean with the presses, jerks and Sots press (delts) |
| Snatches (Snatch, Power, Hang power) | each other and Sots press; every squat, deadlift and clean |
| Presses and jerks (Bench, Strict, Push press, Push jerk, Split jerk) | each other (same family); Thruster, Muscle clean, Sots press (delts, triceps) |
| Sots press | the snatches; the presses and jerks, Thruster, Muscle clean |

Lower body and upper body do not interfere: Bench press with Deadlift, Back squat or Snatch gives no warning [24].

Where the rule is coarser than the research: the whole lower body shares the glutes, so any two lower-body lifts are warned about, from Hip thrust with Snatch to Back squat with Deadlift. The research does not say they interfere less than two squats; it does not say they interfere at all at one heavy single each [27]. Bench press and Strict press are warned about through their family, which matches the studies of pressing order [20][23].

### Order of the lifts

The owner decided Chalker only warns and never reorders (#543). If the warning gives advice, the guidance is: power and technical lifts first, then the other multi-joint lifts [33]; large before small muscle groups [34]; the lift that matters most first [19][25]. For a PR session, inferred and not tested: snatches, then cleans and jerks, then squats, then presses, deadlifts last, as in a powerlifting meet.

## What the search covered, and its limits

Two research agents searched on 2026-12-16 for 1RM, 3RM and 5RM test protocols, their reliability, attempt selection, 1RM estimation, warm-up, rest between maximal attempts, weightlifting attempts, exercise order, residual fatigue, potentiation and fatigue of non-exercised muscles. Every PubMed reference was checked against its record; most were read as abstracts, and the reading of each is given below. The NSCA textbook was not opened: its protocol comes from two pages that reproduce it. The ASEP recommendations (Brown and Weir, 2001), often quoted for warm-up percentages, could not be opened and are not used.

The search was not systematic. Most studies are small (10 to 30 people), of bench press, squat or leg press, and of trained young men. None is of CrossFit athletes. None measures interference between maximal attempts on the lifts of the catalogue.

## Sources

1. Grgic et al. (2020), test-retest reliability of the 1RM, systematic review, 32 studies, full text: https://pubmed.ncbi.nlm.nih.gov/32681399/
2. Comfort and McMahon (2015), reliability of the back squat and power clean 1RM, 44 athletes, abstract: https://pubmed.ncbi.nlm.nih.gov/25559912/
3. Haff and Triplett, eds. (2016), *Essentials of Strength Training and Conditioning*, 4th ed., not opened; protocol as reproduced by HPRC (2022), One rep max for strength: https://www.hprc-online.org/articles/one-rep-max-for-strength
4. Human Kinetics, excerpt "1RM or estimated 1RM bench press" (Coleman and Szymanski): https://us.humankinetics.com/blogs/excerpt/1rm-or-estimated-1rm-bench-press, and HPRC [3] for multiple-rep tests
5. Travis et al. (2021), weight selection of elite classic powerlifters, 109 lifters, abstract: https://pubmed.ncbi.nlm.nih.gov/33095691/
6. Darragh et al. (2026), predicting a successful attempt in raw powerlifting, 93,333 lifters, abstract: https://pubmed.ncbi.nlm.nih.gov/41160036/
7. Matuszak et al. (2003), rest interval between repeated 1RM back squats, 17 men, abstract: https://pubmed.ncbi.nlm.nih.gov/14636099/
8. de Salles et al. (2009), rest interval between sets, review of 35 studies, abstract: https://pubmed.ncbi.nlm.nih.gov/19691365/
9. Abad et al. (2011), general plus specific warm-up and leg press 1RM, 13 trained people, abstract: https://pubmed.ncbi.nlm.nih.gov/21544000/
10. Barroso et al. (2013), intensity and duration of the general warm-up and leg press 1RM, 16 men, abstract: https://pubmed.ncbi.nlm.nih.gov/22692116/
11. Ribeiro AS et al. (2014), warm-up procedures and reps at 80 %, 15 people, abstract: https://pubmed.ncbi.nlm.nih.gov/25153744/
12. Enes et al. (2025), specific warm-up protocols and 10RM sets, 29 people, abstract: https://pubmed.ncbi.nlm.nih.gov/43116191/
13. Ritti-Dias et al. (2011), training experience and reliability of the 1RM, 30 men, abstract: https://pubmed.ncbi.nlm.nih.gov/21522076/
14. IWF (2020), Technical and Competition Rules and Regulations, rules 2.1, 6.6 and 7.10, full text: https://iwlf.in/wp-content/uploads/2021/03/IWF_TCRR_2020.pdf
15. Erdağı et al. (2024), successful and missed lifts at the IWF World Championships 2011–2023, abstract and tables: https://pubmed.ncbi.nlm.nih.gov/39543189/
16. Reynolds et al. (2006), predicting the 1RM from multiple-RM tests, 70 people, abstract: https://pubmed.ncbi.nlm.nih.gov/16937972/
17. LeSuer et al. (1997), accuracy of 1RM prediction equations on bench, squat and deadlift, not in PubMed, read through Eston and Evans (2009), full text: https://pmc.ncbi.nlm.nih.gov/articles/PMC3761544/
18. Nuzzo et al. (2024), reps at percentages of the 1RM, meta-regression of 269 studies, abstract and part of the text: https://pubmed.ncbi.nlm.nih.gov/37792272/
19. Simão et al. (2012), exercise order in resistance training, review, abstract: https://pubmed.ncbi.nlm.nih.gov/22292516/
20. Simão et al. (2005), exercise order and reps, 18 people, abstract: https://pubmed.ncbi.nlm.nih.gov/15705026/
21. Simão et al. (2007), exercise order in trained women, 23 women, abstract: https://pubmed.ncbi.nlm.nih.gov/17313265/
22. Spreuwenberg et al. (2006), exercise order in a session, 9 men, abstract: https://pubmed.ncbi.nlm.nih.gov/16503673/
23. Sforzo and Touey (1996), exercise order and performance, 17 men, not in PubMed, read as a secondary summary: https://sponet.de/sponet/Record/4000768
24. Behm et al. (2021), fatigue of non-exercised muscles, meta-analysis, abstract: https://pubmed.ncbi.nlm.nih.gov/33818751/
25. Gentil et al. (2007), exercise order and upper-body activation, 13 men, abstract: https://pubmed.ncbi.nlm.nih.gov/18076251/
26. Brennecke et al. (2009), bench press with and without pre-exhaustion, 12 people, abstract: https://pubmed.ncbi.nlm.nih.gov/19855317/
27. Urquhart et al. (2015), split squat and back squat 1RM in one session, 14 men, abstract: https://pubmed.ncbi.nlm.nih.gov/26102262/
28. Seitz and Haff (2016), potentiation of jump, sprint and throw, meta-analysis, abstract: https://pubmed.ncbi.nlm.nih.gov/26508319/
29. Seitz et al. (2014), back squat and power clean before a sprint, 13 players, abstract: https://pubmed.ncbi.nlm.nih.gov/24155118/
30. Blazevich and Babault (2019), potentiation versus performance enhancement, review, abstract: https://pubmed.ncbi.nlm.nih.gov/31736781/
31. Rappelt et al. (2024), potentiation protocols beyond a warm-up, three trials, abstract: https://pubmed.ncbi.nlm.nih.gov/39206386/
32. Raastad and Hallén (2000), recovery after high- and moderate-intensity strength exercise, 10 athletes, abstract: https://pubmed.ncbi.nlm.nih.gov/10929214/
33. Sheppard and Triplett (2016), program design, in [3], as summarised by HPRC: https://www.hprc-online.org/physical-fitness/training-performance/choosing-right-exercises-optimize-your-resistance-training
34. American College of Sports Medicine (2009), progression models in resistance training, position stand, abstract: https://pubmed.ncbi.nlm.nih.gov/19204579/
