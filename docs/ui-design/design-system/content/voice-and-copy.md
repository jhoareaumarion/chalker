# Voice and copy

The interface is in French only (ADR 0009). This page is in English, like the rest of the documentation; every example is the French that is displayed. In the application every text comes from a resource file, so wording is reviewed there; these rules say how to write it.

## Voice

Chalker talks like a training partner who keeps the logbook: brief, factual, on first-name terms, never a coach and never a salesman.

- **"Tu", always.** "Tes séances apparaîtront ici." Never "vous", never "nous", never "je": the app does not speak about itself.
- **No gendered agreement of the athlete.** Write around it: "Tu n'as pas accès à Chalker", not "Tu n'es pas autorisé(e)"; "Bienvenue" is fine, "Tu es connecté" is not. No "(e)", no median point.
- **Short sentences, present or past tense.** Say the fact, then what to do, if anything. One idea per sentence.
- **No exclamation mark, except for an achievement**: "Nouveau PR !", "Ring muscle-up acquis !". Never on an error, a button or an empty state.
- **No praise, no apology, no filler.** Not "Bravo, ta séance est enregistrée", not "Oups", not "Désolé", not "Veuillez". An error says what is wrong.
- **One exception: a new level on a skill** (#15). Under the fact, one line drawn at random from a dozen (`Cheer.*` in the skill resources), as a training partner would say it: dry, short, no "Bravo" or "Continue comme ça". Each line must hold for a rep, a hold or a full unlock, whatever the date entered, without gendered agreement. The body of the two session reminders (`Reminder.*.Body.*`, #249) is drawn the same way, under a title that keeps the fact.
- **The athlete's data is theirs.** "Ton carnet", "tes PRs", "ta séance".
- **Reassure with facts where something might seem lost**: "Tes PRs ne changent pas.", "Tes séances, tes PRs et tes skills ne sont pas touchés."

## Vocabulary

One word per thing, everywhere. The product vocabulary of the stories is in English; this is what is displayed.

| Concept | Displayed |
| --- | --- |
| Session, sessions, new session, untitled session | Séance, Séances, Nouvelle séance, Séance sans titre |
| Part, add a part | Partie, Ajouter une partie |
| Part types | AMRAP, For Time, EMOM (English); Force (Strength); Libre (Free-form), « Texte libre » in the steps of « WOD libre » |
| Set, add a set | Série, Ajouter une série |
| Round, reps | Tour, reps |
| Finished, capped | Terminé, Cap atteint |
| Completed all intervals, failed (the choice); completed (the score) | Tous tenus, Échec; Tenu |
| Load | Charge |
| Rep-max record, to record one | Max ("Enregistrer un max"); a saved one is "un record" |
| Personal record, current, past | PR, PR actuel, Ancien PR |
| Lift, catalogue | Lift, Lifts, le catalogue |
| Skill; achieved, available, locked | Skill; Acquis, Disponible, Verrouillé |
| Mark as achieved | Marquer comme acquis |
| Prerequisites, leads to | Prérequis, Mène à |
| Skillsets | Tirage, Poussée et anneaux, Inversion, Gainage, Jambes, Corde |
| Profile, sign out | Profil, Se déconnecter |
| Optional | (facultatif) |

**English terms that stay English** (architecture rule 13): AMRAP, EMOM, For Time, PR, 1RM, 3RM, 5RM, time cap, WOD, and every lift and skill name. They are not italicised, not quoted and not translated. They take French articles and plurals as the gym does: "un PR", "tes PRs", "le time cap", "un skill", "les lifts".

**Verbs for actions**, always the same: Enregistrer (save), Modifier (edit), Supprimer (delete a thing the athlete created), Retirer (take out of a list without destroying a catalogue item: a part, a set, an achievement), Ajouter (add), Annuler (leave without changing), Marquer (a skill), Filtrer, Réessayer.

## Capitals

- Sentence case everywhere in the text: "Nouvelle séance", "Enregistrer un max". Only the first word and proper names take a capital.
- The stylesheet changes no letter: what is written is what is shown. The one exception is the wordmark. Never type a label in capitals.
- Accents are kept on capitals: "À corriger", "Échec".
- Lift and skill names are written as in the catalogue: "Back squat", "Chest-to-bar pull-up".

## Punctuation and spaces

French spacing, with no-break spaces so that a mark never starts a line.

| Mark | Before it | Example | Character |
| --- | --- | --- | --- |
| `!` `?` `;` | narrow no-break space | "Nouveau PR !" | U+202F |
| `:` | no-break space | "Date : la date ne peut pas être dans le futur" | U+00A0 |
| `«` … `»` | no-break space inside each | « Cap atteint » | U+00A0 |
| a number and its unit | no-break space | "97,5 kg", "10 min" | U+00A0 |
| `.` `,` | none | | |

- Quotation marks are guillemets, used to quote a label of the interface or a term the athlete typed: "choisis « Cap atteint »", "contiennent « clean »".
- The apostrophe may be typed straight (') or typographic ('); be consistent within the resource files.
- The middle dot, with a space on each side, separates two facts on one line where a sentence would be heavy: "For Time · cap 15:00", "3RM · 97,5 kg", and the page title "Séances · Chalker".
- The multiplication sign is "×" (U+00D7), never the letter x: "3 × 5 @ 80 kg".
- A label has no final colon and no final full stop. A hint, a message and any full sentence end with a full stop. A title that is a question ends with its question mark.
- No ellipsis for "loading" or "more"; no "etc.".
- In the resource files these characters are typed as themselves. The mockups write them as numeric entities (`&#8239;`, `&#160;`) so that they are visible in a review.

The no-break space between a number and its unit is a rule for the resource files and the formatting helpers; the mockups and specimens were not retrofitted for it and rely on `white-space: nowrap` where it matters.

## Dates and times

Five formats, chosen by what the date is doing. All are standard `fr-FR` patterns.

| Format | Example | Pattern | Use |
| --- | --- | --- | --- |
| Long, with weekday | "Jeudi 3 décembre 2026" | `dddd d MMMM yyyy` | The date is the subject of the page: above the title of a session, on the home page |
| Long | "4 décembre 2026" | `d MMMM yyyy` | The date is the information of the sentence or of the field: "Aujourd'hui : 4 décembre 2026.", "Membre depuis" |
| Short, with weekday | "jeu. 3 déc. 2026" | `ddd d MMM yyyy` | A session in a list: the weekday helps to find a training day |
| Short | "3 déc. 2026" | `d MMM yyyy` | The date qualifies something else: a record, an achievement, a previous PR in a sentence |
| Numeric | "14/11/2026" | `dd/MM/yyyy` | Only in the cells of the PR board, where three dates share one line |

- The year is always shown: records span years.
- The day has no "er" ("1 déc. 2026"), as the culture's format gives it.
- A time of day is "19:42" (`HH:mm`), only for "created" and "last modified": "Créée le 3 déc. 2026 à 19:42."
- No relative dates ("hier", "il y a 3 jours"): a logbook is read months later.
- Month and weekday names are lower case in a sentence; at the start of a line they take a capital.

## Numbers and units

- Decimal comma: "97,5 kg". No trailing zero: "105 kg", not "105,0 kg". The athlete may type a comma or a point; the interface always shows a comma.
- Loads are in kilograms, written "kg". There is no other unit.
- A duration is minutes and seconds with a colon, seconds on two digits, minutes unpadded: "8:42", "12:00", "120:00". In a form its two fields are labelled "min" and "s".
- Scores, as an athlete writes them on the board:

| Type | Score | Example |
| --- | --- | --- |
| AMRAP | rounds + reps | "5+12"; reps alone when there is no full round: "87 reps" |
| For Time, finished | time | "8:42" |
| For Time, capped | "Cap +" and the reps missing to finish (ADR 0053); a score saved before, with a total nobody knows, says the reps done | "Cap + 15 reps manquantes"; "Cap, 143 reps faites" |
| EMOM | intervals held of intervals, then the load if there is one; "Tenu" when all were held | "6/10 intervalles @ 60 kg", "8/10 intervalles", "Tenu @ 45 kg" |
| Strength | the lift, then sets × reps @ load, equal sets grouped | "Back squat : 3 × 5 @ 80 kg, 1 × 3 @ 90 kg" |

- A part of a whole is "13/27" where it is a figure, "5 sur 10" where it is in a sentence or a hint.
- A gain carries its sign: "+2,5 kg".
- A range is "De 0:01 à 120:00." or "entre 0 et 500 kg".

## Singular and plural

The resource format has no plural forms (ADR 0009): a text that depends on a count is two texts, and the code chooses.

- In French, 0 and 1 are singular: "0 skill acquis", "1 point à corriger", "2 points à corriger".
- Write both forms as whole sentences with a slot for the number. Never glue an "s" to a word.
- Where the count can only be large or is fixed, one form is enough ("Afficher les 20 suivantes").

## Variable text

A sentence with a variable part is one text with a slot, not fragments around a value (architecture rule 14): "« {0} » existe déjà dans le catalogue." Do not build a sentence from a label and a verb kept separately. Text that carries emphasis on one part (the gain in the PR message) is written as two texts: the emphasised value, then the sentence that follows it.

## Writing each kind of text

### Page titles

- The `h1` names the thing ("Back squat"), the list ("Séances"), the task as a verb phrase ("Enregistrer un max") or, for a confirmation, the question ("Supprimer cette séance ?").
- The browser title is the `h1`, a middle dot, "Chalker": "Enregistrer un max · Chalker".

### Buttons and links

- A verb in the infinitive and its object: "Enregistrer la séance", "Ajouter une série", "Marquer comme acquis". Creation from a list may be a noun phrase: "Nouvelle séance".
- The confirm button of a confirmation repeats the verb of the question: "Supprimer", "Retirer", "Marquer quand même". Never "Oui", "OK", "Valider" or "Confirmer".
- The way out is always "Annuler".
- A link says where it goes: "Tous les lifts", "Tout voir", "Effacer le filtre". Never "Cliquer ici" or "En savoir plus".
- A back link is the name of the parent list: "Séances", not "Retour".

### Labels and hints

- A label is a noun, one to three words, no article, no colon: "Date", "Charge", "Reps en plus", "Note".
- A hint gives the format, the bounds or the consequence, in one sentence: "De 0:01 à 120:00. Laisse vide s'il n'y a pas de cap."
- An accessible name that replaces a visible label says the group and the part, with a colon: "Durée : minutes", "Série 2 : charge en kg". The name of an icon button says the action and its object: "Retirer la partie 2".

### Error messages

Say what is wrong, with the values, then how to fix it if that is not obvious. Describe the field's rule, not the athlete's mistake.

| Kind | Form | Example |
| --- | --- | --- |
| Out of bounds | The thing, "doit être", the bounds | "La charge doit être supérieure à 0 et ne pas dépasser 500 kg." |
| Not allowed | The thing, "ne peut pas", and the reference value | "La date ne peut pas être dans le futur. Aujourd'hui : 4 décembre 2026." |
| Two fields disagree | Both values, then the ways out | "Le temps (18:42) dépasse le time cap (15:00). Corrige le temps ou le cap, ou choisis « Cap atteint »." |
| Missing | An imperative | "Choisis un lift." |
| Already exists | The fact | "« Back squat » existe déjà dans le catalogue." |

- In the error summary each line starts with where: "Partie 3 : le temps dépasse le time cap". The summary title says what was not saved and the count: "La séance n'a pas été enregistrée : 4 points à corriger".
- Never "invalide", "incorrect", "erreur" alone; never a code; never blame ("Tu as saisi…").

### Feedback

Past tense, the thing and its values: "Record enregistré : 5RM à 85 kg." Then, if useful, the consequence: "Ce n'est pas ton PR actuel, qui reste à 87,5 kg (18 sept. 2026)."

### Confirmations

The title asks; the warning says what is final and what does not change: "La suppression est définitive : la séance et ses 5 parties ne pourront pas être récupérées. Tes PRs ne changent pas."

### Empty states

A title that says what is missing, as a fact: "Aucune séance pour l'instant", "Aucun record". One sentence on what will appear or what to do: "Tes séances apparaîtront ici, la plus récente en premier." Then the button, if any. No "Oups", no "Il n'y a rien à voir ici".

### Error pages

What happened, in the title, without a code. Whether the athlete's data is safe. One way out. See [confirmation and feedback](../patterns/confirmation-and-feedback.md#when-something-is-wrong-with-the-app-not-the-input).

## Checklist for a new text

1. Is it "tu", without gendered agreement?
2. Does it use the vocabulary above, and the English terms unchanged?
3. Sentence case, accents on capitals, final punctuation as its kind requires?
4. No-break spaces before `: ; ! ?`, inside « », between number and unit?
5. Dates and numbers in the format of their context?
6. If it has a count: both forms? If it has a variable: one text with a slot?
7. Would it still be true and clear read alone, by a screen reader, six months later?
