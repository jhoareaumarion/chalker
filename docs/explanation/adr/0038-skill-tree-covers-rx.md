# 0038. The skill tree covers what CrossFit prescribes as Rx, in the order athletes unlock it

- Status: accepted by the owner on 2026-12-15
- Date: 2026-12-14

## Context

The tree is meant to unlock every movement CrossFit prescribes as Rx. A review of the prescriptions and of the literature found the gymnastics of the Open covered, and movements of the later stages and the conditioning ones missing. It found no study testing any order of progression, so every prerequisite, goal and level rests on coaching material or judgement.

## Decision

- The tree gains the Rx movements it lacked, the steps towards them, and a family `cardio` for burpees, box jumps and lunges. Running and the ergs are measured, not unlocked, and are left out.
- Kipping stays before strict: it is the order in which athletes unlock them in practice (the owner's choice). CrossFit coaching material asks for a strict repetition first.
- Keys of existing skills, their goals and their levels do not change.
- Nine existing skills gain or change a prerequisite, so that a step comes before them.

## Alternatives considered

- **Strict before kipping**, as CrossFit writes it: refused by the owner.
- **Burpees and jumps spread over the existing families**: none fits them.
- **Every movement ever prescribed**: sit-up, L pull-up, weighted pull-up, back extension, toes-to-ring, bar pull-over and obstacle handstand walks are not skills of the tree.

## Consequences

- A recorded skill is kept. One never recorded may become locked: a locked skill can still be marked, but a Renfo no longer offers it. A new athlete starts at the knee push-up, not the push-up.
- The new supporting movements are inferred, not measured ([0026](0026-movements-that-support-a-skill.md)).
- The tree is a translation of coaching practice, not a validated progression.
