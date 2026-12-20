// « WOD libre » one step at a time (#741, ADR 0053). The page holds every step; this script shows one, keeps what is
// entered in one object (the draft, the outbox and a refused post give it back as it was) and writes the fields of the
// session form when the summary is sent. Each step is an entry of the history: the back button goes back one step.
// It uses format() and isAhead() from session-form.js, searchKey() from movement-picker.js, wireTileArrows() from
// skills.js and copyOf() from outbox.js, which calls `flow` once every script has run.
// « Renfo libre » (#795) is the same page opened on a Renfo: `entry` says so, made of sets at first.
// With `data-edit` the page corrects a saved session (ADR 0054): `edit`, from steps-edit.js, says what its pages lead to.
const flow = (() => {
  const form = document.getElementById('steps-form');
  if (!form) return null;
  const text = form.dataset;
  const $ = (selector, root = form) => root.querySelector(selector);
  const $$ = (selector, root = form) => [...root.querySelectorAll(selector)];
  const section = (step) => $(`section[data-step="${step}"]`);
  const copy = (name) => document.querySelector(`template[data-copy="${name}"]`).content.firstElementChild.cloneNode(true);
  const whole = (value, min, max) => {
    const typed = String(value ?? '').trim();
    return /^\d+$/.test(typed) && Number(typed) >= min && Number(typed) <= max ? Number(typed) : null;
  };
  const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;

  // --- What is entered -------------------------------------------------------------------------------------------

  // The lines of a For Time or a Renfo are in its `blocks` (#744, #746); those of the other types in `lines`.
  // A Force part (#745) has one block per lift: `lift` is the lift chosen, with the 1RM the page gave for it, and each of its
  // lines is « 5 sets of 3 at 80 % », typed `sets`, `reps`, `pct` (maybe empty) and `load` in kg.
  const newBlock = () => ({ rounds: '1', lift: null, lines: [] });
  const newPart = (type) => ({ type, duration: type === 'strength' ? '15' : '12', times: '1', withBuyIn: false, buyIn: [], lines: [], withCap: true, cap: '15', rest: '120', text: '', blocks: [newBlock()], score: { unit: 'rounds', rounds: '0', last: 'detail', extra: '', total: '', outcome: 'finished', time: '', missing: '' } });
  const empty = () => ({ parts: [], date: null, rpe: null, notes: '', entry: null, at: { step: 'type', part: 0 } });
  let state = empty();

  // A session being corrected stays what it is: a plan has no score, a done one is not planned again. A plan whose day has
  // come follows its date, like a new session (#768).
  // A proposal of Chalker is a plan whatever its time (ADR 0056).
  const proposing = text.proposing === 'yes';
  const ahead = () => proposing || (['plan', 'done'].includes(text.edit) ? text.edit === 'plan' : isAhead(form));
  let edit = null;
  // What one set of a line is done in, as typed on the page of its figures.
  const amountOf = (line) => (line.max ? 0 : Number(line.count === 's' ? line.seconds : line.n));
  // A saved movement may have several sets (#769, SessionSteps.cs): `series` of the same one, or `rows`, each with a number
  // for every unit of `cols`. A rest among the movements has its `rests`, one per set, in seconds.
  const numberOf = (typed) => Number(String(typed).replace(',', '.'));
  const COUNTED = { cal: 1, m: 1, s: 1, min: 60 };
  const unitCounted = (line) => (line.rows ? { min: 's' }[line.cols.find((unit) => unit in COUNTED)] ?? line.cols.find((unit) => unit in COUNTED) ?? 'reps' : line.count);
  // What each set counts, as the server does (SessionInput.SetCounts).
  const setCounts = (line) => {
    if (line.rests) return [];
    if (!line.rows) return Array(Number(line.series ?? 1)).fill(amountOf(line)).filter((count) => count > 0);
    return line.rows.map(({ v }) => {
      const amount = line.cols.findIndex((unit, c) => unit in COUNTED && v[c] !== '');
      const c = amount < 0 ? line.cols.indexOf('reps') : amount;
      return c < 0 ? 0 : Math.floor(numberOf(v[c] || 0) * (COUNTED[line.cols[c]] ?? 1));
    }).filter((count) => count > 0);
  };
  // One set of each movement is one round of an AMRAP (#684): the rounds are then counted, not typed; null otherwise.
  const madeRounds = (part) => {
    const counting = part.lines.map(setCounts).filter((counts) => counts.length > 0);
    return counting.length > 0 && counting.every((counts) => counts.length > 1) ? Math.min(...counting.map((counts) => counts.length)) : null;
  };
  // What a line counts in one round of its part.
  const countOf = (part, line) => {
    const counts = setCounts(line);
    return madeRounds(part) === null ? counts.reduce((sum, count) => sum + count, 0) : counts.at(-1) ?? 0;
  };
  // #750: the lines of the buy-in, kept aside while its box is not ticked. They are in none of the figures of a round.
  const buyInOf = (part) => (part.withBuyIn ? part.buyIn : []);
  const isForTime = (part) => part?.type === 'for_time';
  const isForce = (part) => part?.type === 'strength';
  // A rest between two parts (#747) is a duration in seconds, `rest`, and nothing else; `given` once « Continuer » kept it.
  const isRest = (part) => part?.type === 'rest';
  // A part in the athlete's words (#748), « Libre » in the session form: its `text` and nothing else.
  const isText = (part) => part?.type === 'free_form';
  // The types that are one step alone, and that step.
  const soleStep = (part) => (isRest(part) ? 'rest' : isText(part) ? 'text' : null);
  // A Renfo (#746), « accessory » to the server: blocks of rounds, each line in reps or in time, no score.
  const isRenfo = (part) => part?.type === 'accessory';
  // « Renfo libre » with nothing but its Renfo: the date comes after it, with no list of parts between.
  const isFree = () => state.entry === 'renfo';
  const freeAlone = () => isFree() && state.parts.length === 1 && isRenfo(state.parts[0]);
  const newFree = () => ({ ...newPart('accessory'), bySets: true });
  // The parts made of blocks of rounds: a For Time and a Renfo.
  const inBlocks = (part) => isForTime(part) || isRenfo(part);
  // Every line of the rounds, of all the blocks of a For Time or a Renfo, or of all the lifts of a Force part.
  const linesIn = (part) => (inBlocks(part) || isForce(part) ? part.blocks.flatMap((block) => block.lines) : part.lines);
  const forceSets = (part) => linesIn(part).reduce((sum, line) => sum + Number(line.sets), 0);
  // A number as the athlete reads it: « 102,5 ».
  const kgText = (kg) => String(kg).replace('.', ',');
  const kgOf = (typed) => {
    const given = String(typed).trim().replace('.', ',');
    return /^\d{1,3}(,\d{1,2})?$/.test(given) && Number(given.replace(',', '.')) <= 500 ? given : null;
  };
  // « 4 × 5 à 75 % », or « 4 × 5 » for a line with no % (#745).
  const forceLine = (line) => `${line.pct ? format(text.textForceLine, line.sets, line.reps, line.pct) : format(text.textForcePlain, line.sets, line.reps)}${warmSaid(line)}`;
  const warmSaid = (line) => (line.warm && text.textWarmSet ? ` ${text.textWarmSet}` : '');
  // The load a % of a 1RM gives, to the nearest 2.5 kg (ADR 0053).
  const loadFrom = (max, percent) => Math.round((max * percent) / 250 + 1e-9) * 2.5;
  const maxOf = (lift) => (lift?.max ? Number(lift.max) : null);
  const lineCount = (part) => buyInOf(part).length + linesIn(part).length;
  // A single movement in max reps: the score is then a number of reps.
  const isMax = (part) => part.lines.length === 1 && part.lines[0].max === true;
  // #742: which types of part have a score to give.
  const scored = (part) => ['amrap', 'emom', 'for_time'].includes(part.type);
  // A part the athlete chose the type of, then left before giving it a movement.
  const started = (part) => (isRest(part) ? part.given === true : isText(part) ? part.text.trim() !== '' : linesIn(part).length > 0 || part.buyIn.length > 0);
  const isEmom = (part) => part?.type === 'emom';
  // #770: an older EMOM may have all its movements in each interval, and intervals of another length than a minute (`every`).
  const inTurn = (part) => isEmom(part) && part.turn !== false;
  const emomSeconds = (part) => (part.every ? Number(part.every) * Number(part.count) : Number(part.duration) * 60);
  const slotOf = (line) => Number(line.slot ?? (line.rests ? line.rests[0] || 60 : line.seconds));
  // An EMOM has one number (#743).
  const unitOf = (part) => (isMax(part) || isEmom(part) ? 'reps' : madeRounds(part) !== null ? 'rounds' : part.score.unit);
  const roundsGiven = (part) => madeRounds(part) ?? part.score.rounds;
  const roundOf = (part) => part.lines.reduce((sum, line) => sum + countOf(part, line), 0);
  const typeName = (type) => $(`[data-type="${type}"] .pick-name`).textContent;
  // « For Time · cap 15′ », « For Time », or « 2× AMRAP 12′ ».
  const titleOf = (part) => (part.warm && text.textWarm ? format(text.textWarm, plainTitle(part)) : plainTitle(part));
  const plainTitle = (part) => {
    // An attempt of a benchmark has its name (#771).
    if (part.attempt) return `${Number(part.times) > 1 ? `${Number(part.times)}× ` : ''}${part.attempt}`;
    if (isForTime(part)) return part.withCap ? format(text.textForTimeCap, `${part.cap}′`) : typeName(part.type);
    // « 3× Renfo » for a single block, as the card of the session says it (#746); the rounds of several blocks are on the tiles.
    if (isRenfo(part)) return `${soleRounds(part) > 1 ? `${soleRounds(part)}× ` : ''}${typeName(part.type)}`;
    if (isRest(part)) return `${typeName(part.type)} ${clock(Number(part.rest))}`;
    if (isText(part)) return typeName(part.type);
    return `${Number(part.times) > 1 ? `${Number(part.times)}× ` : ''}${typeName(part.type)} ${part.every ? Math.round(emomSeconds(part) / 60) : part.duration}′`;
  };
  // The movements of an EMOM follow one another (#743): how long one turn lasts, and the movements of the first minute that
  // is not filled, as the server checks them (SessionInput.FillMinutes).
  const turnOf = (part) => part.lines.reduce((sum, line) => sum + slotOf(line), 0);
  const unfilled = (part) => {
    let into = 0;
    let sharing = [];
    for (const line of part.lines) {
      const seconds = slotOf(line);
      // A whole minute takes none of the one left open before it.
      if (into > 0 && seconds % 60 === 0) return sharing;
      sharing = into > 0 ? [...sharing, line] : [line];
      if (into > 0 && into + seconds > 60) return sharing;
      into = (into + seconds) % 60;
    }
    return into === 0 ? [] : sharing;
  };
  // The rounds of a Renfo of one block that has some, saved as its count (SessionInput.BlockRounds); 1 otherwise.
  const soleRounds = (part) => {
    const filled = part.blocks.filter((block) => block.lines.length > 0);
    // A part in words alone has its rounds too.
    const full = filled.length > 0 ? filled : part.blocks;
    const rounds = whole(full[0]?.rounds, 1, 99);
    return full.length === 1 && rounds !== null && rounds <= 10 ? rounds : 1;
  };
  const reps = (count) => format(count === 1 ? text.textRepsOne : text.textRepsOther, count);

  const loadUnit = (load) => $(`[data-of="${load}"]`).dataset.loadUnit;
  // "15 reps · 9 kg" in a list, "15 · 9 kg" on a tile of the summary; "0:30 · 60 cm" in an EMOM, counted in seconds.
  const times = (count, words) => (count > 1 ? `${count} × ${words}` : words);
  const alike = (values) => values.every((value) => value === values[0]);
  // « 4 × 1:15 », or « 1:00 · 1:30 · 2:00 ».
  const restsSaid = ({ rests }) => {
    const each = rests.map((seconds) => (seconds === '' ? '–' : clock(Number(seconds))));
    return alike(each) ? times(each.length, each[0]) : each.join(' · ');
  };
  // « 4 × 10 reps · 17,5 kg ×2 » (« 4 × 10 » on a tile), or « 10 · 8 · 10 · 12 reps · 20 à 40 kg » when the sets differ.
  const rowsSaid = ({ cols, rows }, dashed, short) => cols.map((unit, c) => {
    const values = rows.map(({ v }) => v[c]);
    const given = values.filter((value) => value !== '');
    if (given.length === 0) return '';
    const pair = unit === 'kg' && rows.some((row) => row.pair) ? ' ×2' : '';
    if (['kg', 'cm'].includes(unit)) {
      given.sort((one, other) => numberOf(one) - numberOf(other));
      return `${given[0] === given.at(-1) ? given[0] : format(text.textRange, given[0], given.at(-1))} ${unit}${pair}`;
    }
    const inTime = unit === 's' && given.every((value) => /^\d+$/.test(value));
    // « 21-15-9 », as the page of a benchmark says it.
    if (dashed && unit === 'reps' && given.length === values.length && !alike(values)) return values.join('-');
    const measure = (value) => (value === '' ? '–' : inTime ? clock(Number(value)) : value);
    if (alike(values)) return times(values.length, unit === 'reps' ? (short ? values[0] : reps(Number(values[0]))) : inTime ? measure(values[0]) : `${values[0]} ${unit}`);
    return `${values.map(measure).join(' · ')}${inTime ? '' : ` ${unit}`}`;
  }).filter(Boolean).join(' · ');
  const said = (line, short = false, dashed = false) => (line.rests ? restsSaid(line) : line.rows ? [line.hold ? times(line.rows.length, text.textHold) : '', rowsSaid(line, dashed || short, short)].filter(Boolean).join(' · ') : times(Number(line.series ?? 1), oneSaid(line, short)));
  const oneSaid = (line, short) => [
    line.max ? text.textMax : line.count === 's' ? clock(Number(line.seconds)) : line.count === 'reps' ? (short ? line.n : reps(Number(line.n))) : `${line.n} ${line.count}`,
    line.load && line.value ? `${line.value} ${loadUnit(line.load)}${line.pair ? ' ×2' : ''}` : '',
    // A movement of a Renfo held for a time, with its load (#746).
    line.count === 's' && line.kg ? `${line.kg} kg${line.kgPair ? ' ×2' : ''}` : '',
  ].filter(Boolean).join(' · ');

  // A time typed as digits (#744): « 13:42 » is 822 seconds, and « 1:75 » 135. Without a cap there is only a time.
  const secondsOf = (time) => {
    const digits = time.replace(/\D/g, '');
    return Number(digits.slice(0, -2)) * 60 + Number(digits.slice(-2));
  };
  const isCapped = (part) => part.withCap && part.score.outcome === 'capped';

  const extraOf = (part) => (part.score.last === 'total' ? whole(part.score.extra || '0', 0, 99999) ?? 0
    : part.lines.reduce((sum, line) => sum + (whole(line.done, 0, countOf(part, line)) ?? 0), 0));
  // The reps done when the cap rang are another number than those left (#749): an older score keeps its meaning.
  const cappedSaid = ({ done, missing }) => (done == null ? format(text.textCapped, missing || '0') : format(done === '1' ? text.textCappedDoneOne : text.textCappedDone, done || '0'));
  const scoreOf = (part) => {
    if (isForTime(part)) return isCapped(part) ? cappedSaid(part.score) : clock(secondsOf(part.score.time));
    const inReps = unitOf(part) === 'reps';
    const extra = inReps ? whole(part.score.total, 0, 99999) ?? 0 : extraOf(part);
    const rounds = inReps ? 0 : whole(roundsGiven(part), 0, 999) ?? 0;
    if (rounds === 0) return reps(extra);
    return extra === 0 ? format(text.textRounds, rounds) : format(text.textExtra, rounds, extra);
  };

  // The sets of a line as the session form has them: its reps, or the time of a rest, then a quantity, and in a Renfo the one
  // beside it: the load is the quantity of the line, and the time is beside it (#746).
  const setsOf = (part, line) => {
    if (line.rests) return line.rests.map((seconds) => ({ reps: seconds === '' ? '' : clock(Number(seconds)), quantities: [] }));
    if (line.rows) {
      return line.rows.map(({ v, pair, was, warm }) => ({
        warm,
        reps: v[line.cols.indexOf('reps')] ?? '',
        quantities: line.cols.map((unit, c) => ({ unit, value: v[c], pair: unit === 'kg' && pair, was: was?.[c] }))
          .filter(({ unit, value }) => unit !== 'reps' && value !== '')
          .sort((one, other) => (other.unit === 'kg') - (one.unit === 'kg')),
      }));
    }
    const counted = line.count !== 'reps' && !inTurn(part);
    const held = counted && isRenfo(part) && line.count === 's' && line.kg;
    const set = {
      reps: line.count === 'reps' && !line.max ? line.n : '',
      quantities: held ? [{ unit: 'kg', value: line.kg, pair: line.kgPair }, { unit: 's', value: amountOf(line) }]
        : counted ? [{ unit: line.count, value: amountOf(line) }]
          : line.value ? [{ unit: loadUnit(line.load), value: line.value, pair: line.pair }] : [],
    };
    return Array(Number(line.series ?? 1)).fill(set);
  };

  // The fields of the session form (SessionForm.cs).
  const shapeOf = (part) => {
    const fields = [];
    const add = (name, value) => fields.push([name, String(value ?? '')]);
    const emom = isEmom(part);
    add('Type', part.type);
    if (isRest(part)) {
      add('Rest', clock(Number(part.rest)));
      return fields;
    }
    if (isText(part)) {
      for (const [name, value] of part.marks ?? []) add(name, value);
      add('Description', part.text);
      return fields;
    }
    // What an older part was saved with (#770).
    if (part.words) add(isForce(part) ? 'Note' : 'Description', part.words);
    if (part.warm) add('Warmup', 'true');
    // The fields of the session form for a Force part: its time, its lifts, and one set per set of each line (#745).
    if (isForce(part)) {
      for (const [name, value] of part.marks ?? []) add(name, value);
      add('ForceCapMin', part.duration);
      let set = 0;
      part.blocks.forEach((block, l) => {
        add(`Lifts[${l}]`, block.lift?.id);
        for (const line of block.lines) {
          for (let i = 0; i < Number(line.sets); i += 1, set += 1) {
            add(`Sets[${set}].Lift`, l);
            add(`Sets[${set}].Reps`, line.reps);
            add(`Sets[${set}].Load`, line.load);
            if (line.pct) add(`Sets[${set}].Percent`, line.pct);
            // Said in the run, and shown nowhere here.
            if (line.warm) add(`Sets[${set}].Warmup`, 'true');
            if (line.failed) add(`Sets[${set}].Failed`, 'true');
            if (line.reserve) add(`Sets[${set}].Reserve`, line.reserve);
          }
        }
      });
      return fields;
    }
    // What it was made from or for (#771).
    for (const [name, value] of part.marks ?? []) add(name, value);
    if (inBlocks(part)) {
      if (isForTime(part)) add('CapMin', part.withCap ? part.cap : '');
    }
    // A For Time that is an attempt has no block of rounds, which no benchmark has: it would no longer be one.
    if (inBlocks(part) && !part.attempt) {
      part.blocks.forEach((block, b) => add(`BlockRounds[${b}]`, block.rounds));
      part.blocks.flatMap((block, b) => block.lines.map(() => b)).forEach((b, i) => add(`BlockOf[${i}]`, b));
    } else if (!inBlocks(part)) {
      add(emom ? 'IntervalCount' : 'DurationMin', part.every ? part.count : part.duration);
      if (emom) add('IntervalSeconds', part.every ?? 60);
    }
    add('Times', part.times);
    const buyIn = buyInOf(part);
    let more = 0;
    [...buyIn, ...linesIn(part)].forEach((line, i) => {
      const [first, ...others] = setsOf(part, line);
      if (i < buyIn.length) add('BuyIn', i);
      add(`Movements[${i}]`, line.id);
      add(`Reps[${i}]`, first.reps);
      if (inTurn(part) && !line.rests) {
        add(`Intervals[${i}].Line`, i);
        add(`Intervals[${i}].Value`, clock(slotOf(line)));
      }
      add(`Qty[${i}].Line`, i);
      const quantitiesOf = (name, { warm, quantities: [own, beside] }) => {
        add(`${name}.Unit`, own?.unit);
        add(`${name}.Value`, own?.value);
        if (warm) add(`${name}.Warmup`, 'true');
        if (own?.pair) add(`${name}.Pair`, 'true');
        if (own?.was) add(`${name}.Original`, own.was);
        if (!beside) return;
        add(`${name}.ExtraUnit`, beside.unit);
        add(`${name}.ExtraValue`, beside.value);
      };
      quantitiesOf(`Qty[${i}]`, first);
      for (const set of others) {
        add(`MoreSets[${more}].Line`, i);
        add(`MoreSets[${more}].Reps`, set.reps);
        quantitiesOf(`MoreSets[${more}]`, set);
        more += 1;
      }
    });
    return fields;
  };
  const scoreFieldsOf = (part) => {
    if (ahead() || !scored(part)) return [];
    const fields = [];
    const add = (name, value) => fields.push([name, String(value ?? '')]);
    const buyIn = buyInOf(part);
    const { last, extra, total } = part.score;
    if (isEmom(part)) {
      add('TotalReps', total);
      return fields;
    }
    if (isForTime(part)) {
      const { time, missing, done } = part.score;
      const seconds = secondsOf(time);
      add('Outcome', isCapped(part) ? 'capped' : 'finished');
      if (isCapped(part)) add(done == null ? 'RepsMissing' : 'RepsAtCap', done ?? missing);
      else {
        add('TimeMin', time ? Math.floor(seconds / 60) : '');
        add('TimeSec', time ? seconds % 60 : '');
      }
      return fields;
    }
    const unit = unitOf(part);
    add('Rounds', unit === 'reps' ? '0' : roundsGiven(part));
    if (unit === 'reps' || last === 'total') {
      add('LastRoundState', 'total');
      add('ExtraReps', (unit === 'reps' ? total : extra) || '0');
    } else {
      add('LastRoundState', 'partial');
      [...buyIn.map(() => ''), ...part.lines.map((line) => line.done)].forEach((done, i) => add(`LastRound[${i}]`, done));
    }
    return fields;
  };

  const partFields = (part) => (edit ? edit.fieldsOf(part) : [...shapeOf(part), ...scoreFieldsOf(part)]);
  const fieldsOf = () => state.parts.flatMap((part, p) => partFields(part).map(([name, value]) => [`Parts[${p}].${name}`, value]));

  form.addEventListener('formdata', (event) => {
    for (const [name, value] of fieldsOf()) event.formData.append(name, value);
    if (ahead()) event.formData.delete('Rpe');
    // The radios that only choose what a step shows.
    for (const name of [...event.formData.keys()]) if (name.startsWith('st-')) event.formData.delete(name);
    event.formData.append('Steps', JSON.stringify({ ...state, date: $('#date').value }));
  });

  // --- The draft -------------------------------------------------------------------------------------------------

  // Its own key: it never opens in the long form, nor that form's here. forgetDrafts() takes both away.
  const KEY = `${DRAFTS}steps:${document.body.dataset.athlete}${text.sessionId ? `:${text.sessionId}` : ''}`;
  // What was typed in the session form and not saved, as keepDraft() left it.
  const longDraft = () => {
    try {
      return JSON.parse(localStorage.getItem(draftKey()))?.parts?.length > 0;
    } catch {
      return false;
    }
  };
  // A new session that opens already filled (#796) is found again at its own address only.
  const own = new URLSearchParams(location.search);
  // Where the arrow of the first pages leads says nothing of the session.
  if (own.get('from') === 'sessions') own.delete('from');
  const address = text.edit === 'new' ? `${location.pathname}?${own}`.replace(/\?$/, '') : null;
  const todayHere = () => localMinute($('#date').dataset.zone, Date.now()).slice(0, 10);
  let timer = null;
  // False while the page shows something else than the draft: a change of the outbox being corrected.
  let drafting = true;
  const write = () => {
    if (timer === null) return;
    clearTimeout(timer);
    timer = null;
    if (!drafting) return;
    // A proposal is for its day: its loads are not those of another (ADR 0056).
    if (proposing) state.day ??= todayHere();
    // A draft goes on from the state of the session it was made from (#200).
    if (text.sessionId) state.version = $('input[name="Version"]').value;
    // A session with no part left keeps no draft, nor does one corrected back to what it was.
    if (edit ? edit.dirty() : isFree() ? state.parts.some(started) : state.parts.length > 0) localStorage.setItem(KEY, JSON.stringify(state));
    else localStorage.removeItem(KEY);
  };
  const changed = () => {
    clearTimeout(timer);
    timer = setTimeout(write, 300);
  };
  window.addEventListener('pagehide', write);
  document.addEventListener('visibilitychange', write);

  // --- Errors, each on its step -----------------------------------------------------------------------------------

  const fail = (id, message) => {
    const error = document.getElementById(`${id}-err`);
    error.querySelector('span').textContent = message;
    error.hidden = false;
    const field = document.getElementById(id);
    field?.setAttribute('aria-invalid', 'true');
    if (field && field.type !== 'hidden') field.focus();
    error.scrollIntoView({ block: 'nearest' });
    return false;
  };
  const clear = (root) => {
    for (const error of $$('[id$="-err"]', root)) error.hidden = true;
    for (const field of $$('[aria-invalid]', root)) field.removeAttribute('aria-invalid');
  };

  // --- Durations: tiles of the usual ones and a wheel, always on the same value ------------------------------------

  const put = (id, value) => {
    const field = document.getElementById(id);
    field.value = String(value);
    field.dispatchEvent(new Event('change', { bubbles: true }));
  };
  for (const tile of $$('input[data-fill]')) tile.addEventListener('change', () => put(tile.dataset.fill, tile.value));
  for (const column of $$('[data-wheel]')) {
    const { wheel, part, by, text: words } = column.dataset;
    const field = document.getElementById(wheel);
    const from = Number(column.getAttribute('aria-valuemin'));
    const last = (Number(column.getAttribute('aria-valuemax')) - from) / Number(by);
    const list = document.createElement('ul');
    list.setAttribute('role', 'presentation');
    for (let i = 0; i <= last; i += 1) {
      const item = document.createElement('li');
      item.setAttribute('aria-hidden', 'true');
      item.textContent = String(from + i * Number(by)).padStart(part === 'sec' ? 2 : 1, '0');
      list.append(item);
    }
    column.append(list);
    const height = () => list.firstChild.offsetHeight;
    const bound = (i) => Math.max(0, Math.min(last, i));
    const shown = () => {
      const value = Number(field.value);
      return part === 'min' ? Math.floor(value / 60) : part === 'sec' ? value % 60 : value;
    };
    const index = () => bound(Math.round((shown() - from) / Number(by)));
    const paint = (at) => [...list.children].forEach((item, i) => item.classList.toggle('is-on', i === at));
    const show = () => {
      const at = index();
      const value = from + at * Number(by);
      paint(at);
      column.setAttribute('aria-valuenow', String(value));
      column.setAttribute('aria-valuetext', format(words, value));
      if (height() > 0) column.scrollTop = at * height();
    };
    const set = (at) => {
      const value = from + bound(at) * Number(by);
      const now = Number(field.value);
      const total = part === 'min' ? value * 60 + (now % 60) : part === 'sec' ? now - (now % 60) + value : value;
      // The bounds of a movement's duration follow the type of its part.
      const { least, most } = column.closest('.wheel').dataset;
      put(wheel, least ? Math.max(Number(least), Math.min(Number(most), total)) : total);
    };
    let settled;
    column.addEventListener('scroll', () => {
      if (height() === 0) return;
      const at = bound(Math.round(column.scrollTop / height()));
      paint(at);
      clearTimeout(settled);
      settled = setTimeout(() => { if (height() > 0 && at !== index()) set(at); }, 120);
    }, { passive: true });
    list.addEventListener('click', (event) => {
      const at = [...list.children].indexOf(event.target);
      if (at >= 0) set(at);
    });
    column.addEventListener('keydown', (event) => {
      const move = { ArrowUp: 1, ArrowDown: -1, PageUp: 5, PageDown: -5 }[event.key];
      if (move) set(index() + move);
      else if (event.key === 'Home' || event.key === 'End') set(event.key === 'Home' ? 0 : last);
      else return;
      event.preventDefault();
    });
    field.addEventListener('change', () => {
      show();
      for (const tile of $$(`input[data-fill="${wheel}"]`)) tile.checked = tile.value === field.value;
    });
    // Nothing is measured while the step is hidden.
    new ResizeObserver(show).observe(column);
  }

  // − and + around a count.
  form.addEventListener('click', (event) => {
    const button = event.target.closest('[data-less], [data-more]');
    if (!button) return;
    const stepper = button.closest('[data-stepper]');
    const input = $('input', stepper);
    const by = Number(stepper.dataset.by) * ('less' in button.dataset ? -1 : 1);
    const now = whole(input.value, 0, 99999) ?? 0;
    input.value = String(Math.max(Number(stepper.dataset.min), Math.min(Number(stepper.dataset.max), now + by)));
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });

  // --- The steps --------------------------------------------------------------------------------------------------

  let at = state.at;
  const part = () => state.parts[at.part];
  // The steps of the movements are those of a round, or of the buy-in: `list` says which. In a For Time or a Renfo, `block` says the block.
  const blockOf = (to) => state.parts[to.part].blocks[to.block ?? 0];
  const linesOf = (to) => (inBlocks(state.parts[to.part]) || isForce(state.parts[to.part]) ? blockOf(to).lines : state.parts[to.part][to.list ?? 'lines']);
  // The place the athlete is at, for a step that stays on the same movements.
  const here = (to) => ({ part: at.part, list: at.list, block: at.block, ...to });
  // The 1RM of a lift, as the page gave it, said above its sets.
  const drawMax = (root, lift) => sayMax($('[data-lift-max]', root), lift);
  const sayMax = (line, lift) => {
    const max = maxOf(lift);
    line.hidden = max === null;
    if (max !== null) line.textContent = `${text.textOneRm} ${lift.estimated ? `${text.textApprox} ` : ''}${format(text.textKg, kgText(max))}`;
  };
  // The title of a step when a type says it in its own words, or the one of the page.
  const entitle = (step, words) => {
    const title = $('h1', section(step));
    title.dataset.first ??= title.textContent;
    title.textContent = words ?? title.dataset.first;
  };
  const entitleRound = () => {
    const blocks = part().blocks.filter((block, b) => b === (at.block ?? 0) || block.lines.length > 0).length;
    entitle('round', isEmom(part()) ? text.textEmom : isRenfo(part()) && blocks === 1 && text.textFreeTitle ? text.textFreeTitle : inBlocks(part()) ? text.textBlocks : undefined);
  };
  const stepOf = (to) => (to.list === 'buyIn' ? 'buyIn' : 'round');
  // The page a movement is given its figures on: a rest, sets of its own (#769), or one set.
  const pageOf = (to) => {
    const line = to.line === undefined ? null : linesOf(to)[to.line];
    return (line ? line.rests : to.rest) ? 'rest' : (line ? line.rows : state.parts[to.part].bySets) ? 'sets' : 'figures';
  };
  const draw = (root, line) => {
    // A figure this page does not hold is the neutral one.
    $('use', root).setAttribute('href', document.getElementById(`fig-${line.figure}`) ? `#fig-${line.figure}` : '#fig-neutral');
  };
  const fill = (kind, line, name, note, words) => {
    const item = copy(kind);
    draw(item, line);
    $(name, item).textContent = line.name;
    if (note) $(note, item).textContent = words;
    return item;
  };

  // The choice of movements: tiles, a search, and at the top what is already in the round.
  const search = $('#st-q');
  const filter = () => {
    const asked = search.value.trim();
    const words = asked.split(/\s+/).map(searchKey).filter(Boolean);
    let found = 0;
    for (const group of $$('[data-group]')) {
      let any = false;
      for (const tile of $$('a.pick', group)) {
        // A Force part takes lifts only.
        const fits = words.every((word) => tile.dataset.key.includes(word)) && (!isForce(part()) || tile.dataset.lift === '1') && (tile.dataset.rest === undefined || isRenfo(part()));
        // A rest is among the movements of a Renfo only (#795).
        tile.parentElement.hidden = !fits;
        any ||= fits;
        found += fits ? 1 : 0;
      }
      group.hidden = !any;
    }
    const status = $('[data-found]');
    status.hidden = asked === '';
    status.textContent = found === 0 ? format(status.dataset.none, asked) : found === 1 ? status.dataset.one : format(status.dataset.other, found);
    $('[data-groups]').hidden = asked !== '' || isForce(part());
    $('[data-missing]').hidden = !(asked !== '' && found === 0) || isForce(part());
    const create = $('[data-create] span');
    create.textContent = format(create.dataset.text, asked);
    $('[data-chosen]').hidden = asked !== '' || linesOf(at).length === 0 || isForce(part());
  };
  search.addEventListener('input', () => {
    clear(section('moves'));
    filter();
  });

  // The figures of one movement: only the fields it takes. `figure` is the line as it will be, kept on « Ajouter ».
  let figure = null;
  const followCount = () => {
    for (const tile of $$('input[data-fill="st-n"]')) tile.checked = tile.value === $('#st-n').value.trim();
  };
  for (const type of ['input', 'change']) $('#st-n').addEventListener(type, followCount);
  const alone = () => part().type === 'amrap' && at.list !== 'buyIn' && part().lines.every((_, i) => i === at.line);
  // A movement held for a time in a Renfo has its own optional load, typed, apart from the tiles of the reps (#746).
  const loaded = () => !(isRenfo(part()) && figure.count === 's');
  const held = () => !loaded() && figure.load !== 'box';
  const pairable = () => Boolean(figure.load) && $(`[data-of="${figure.load}"] [data-pair]`) !== null;
  const showFigures = () => {
    const unit = { cal: 'cal', m: 'm' }[figure.count];
    const on = (name, shown) => { $(`[data-of="${name}"]`).hidden = !shown; };
    on('unit', figure.machine);
    // The same set done several times, in a session saved so (#769).
    on('series', figure.many === true);
    // Max reps is for a movement alone in the rounds (#750).
    on('goal', figure.count === 'reps' && alone());
    on('max', figure.max);
    // A movement of a Renfo that takes reps is done in reps or in time; the others in time (#746).
    on('kind', isRenfo(part()) && figure.takesReps);
    $('[data-of="max"]').textContent = $('[data-of="max"]').dataset[buyInOf(part()).length > 0 ? 'after' : 'alone'];
    on('seconds', figure.count === 's');
    for (const item of $$('[data-of="seconds"] [data-renfo]')) item.hidden = item.dataset.renfo !== 'all' && (item.dataset.renfo === 'renfo') !== isRenfo(part());
    on('n', figure.count !== 's' && !figure.max);
    on('quick', (figure.count === 'reps' && !figure.max) || figure.count === 'cal');
    on('quick-m', figure.count === 'm');
    followCount();
    const { dataset } = $('[data-of="seconds"] .wheel');
    const [least, most] = inTurn(part()) ? [dataset.emomLeast, dataset.emomMost] : [dataset.setLeast, dataset.setMost];
    Object.assign(dataset, { least, most });
    $('[data-wheel="st-seconds"][data-part="min"]').setAttribute('aria-valuemax', String(Number(most) / 60));
    on('held', held());
    $('[data-held-pair]').hidden = !pairable();
    for (const load of ['dumbbell', 'kettlebell', 'ball', 'box', 'barbell']) on(load, loaded() && figure.load === load);
    const box = $('[data-of="n"]');
    const stepper = $('[data-stepper]', box);
    $('label', box).textContent = box.dataset[unit ?? 'reps'];
    $('[data-unit-of]', box).textContent = unit ?? box.dataset.repsUnit;
    [stepper.dataset.max, stepper.dataset.by] = unit ? ['9999', unit === 'm' ? '100' : '1'] : ['999', '1'];
  };
  const openFigures = () => {
    const root = section('figures');
    if (at.line !== undefined) {
      figure = { ...linesOf(at)[at.line] };
    } else {
      const tile = at.id ? $(`[data-group] a[data-id="${CSS.escape(at.id)}"]`) : null;
      const { count = 'reps', load = '', figure: symbol = 'neutral', name = at.name } = tile?.dataset ?? {};
      const start = load ? $(`[data-of="${load}"]`).dataset.start ?? '' : '';
      // In an EMOM a movement is given its duration alone; what it is counted in says the unit of the score (#743).
      const emom = inTurn(part());
      const renfo = isRenfo(part());
      figure = { id: at.id ?? `new:${at.name}`, name, figure: symbol, count: emom || (renfo && count !== 'reps') ? 's' : count, countedIn: count, takesReps: count === 'reps', machine: count === 'cal' && !emom && !renfo, n: count === 'm' ? '400' : '10', seconds: renfo ? '45' : '60', load, value: start, pair: false, done: '', max: false };
    }
    // With another movement, a movement in max reps is given its reps.
    figure.max = figure.max === true && alone();
    for (const radio of $$('input[name="st-goal"]', root)) radio.checked = (radio.value === 'max') === figure.max;
    $('[data-movement]', root).textContent = figure.name;
    $('[data-movement-figure]', root).replaceChildren($('svg', fill('pick', figure, '.pick-name')));
    $('#st-n').value = figure.n;
    figure.many ||= Number(figure.series ?? 1) > 1;
    $('#st-series').value = figure.series ?? '1';
    figure.kg ??= '';
    figure.kgPair ??= false;
    $('#st-held').value = figure.kg;
    $('#st-held-pair').checked = figure.kgPair;
    put('st-seconds', figure.seconds);
    for (const radio of $$('input[name="st-unit"]', root)) radio.checked = radio.value === figure.count;
    for (const radio of $$('input[name="st-kind"]', root)) radio.checked = radio.value === figure.count;
    if (figure.load === 'barbell') $('#st-barbell').value = figure.value;
    else if (figure.load) {
      const box = $(`[data-of="${figure.load}"]`);
      // A value saved off the list is offered beside the others, as in the session form (#97).
      $('[data-own]', box)?.remove();
      const tiles = $$('input[type="radio"]', box);
      if (figure.value && !tiles.some((radio) => radio.value === figure.value)) {
        const own = tiles[0].parentElement.cloneNode(true);
        own.dataset.own = '';
        const radio = $('input', own);
        [radio.id, radio.value] = [`${radio.id}-own`, figure.value];
        [$('label', own).htmlFor, $('label', own).textContent] = [radio.id, figure.value];
        tiles.at(-1).parentElement.after(own);
      }
      for (const radio of $$('input[type="radio"]', box)) radio.checked = radio.value === figure.value;
      const pair = $('[data-pair]', box);
      if (pair) pair.checked = figure.pair;
    }
    const next = $('[data-next]', root);
    next.textContent = at.line === undefined ? next.dataset.add : next.dataset.save;
    showFigures();
  };
  for (const radio of $$('input[name="st-unit"]')) {
    radio.addEventListener('change', () => {
      figure.count = radio.value;
      $('#st-n').value = radio.value === 'm' ? '400' : '10';
      clear(section('figures'));
      showFigures();
    });
  }
  for (const radio of $$('input[name="st-kind"]')) {
    radio.addEventListener('change', () => {
      figure.count = radio.value;
      clear(section('figures'));
      showFigures();
    });
  }
  for (const radio of $$('input[name="st-goal"]')) {
    radio.addEventListener('change', () => {
      figure.max = radio.value === 'max';
      clear(section('figures'));
      showFigures();
    });
  }
  const keepFigures = () => {
    if (figure.many) {
      const series = whole($('#st-series').value, 1, Number(text.maxSets));
      if (series === null) return fail('st-series', text.textSetCount);
      figure.series = String(series);
    }
    if (figure.max) {
      // No number to give.
    } else if (figure.count === 's') {
      figure.seconds = $('#st-seconds').value;
    } else {
      const n = whole($('#st-n').value, 1, figure.count === 'reps' ? 999 : 9999);
      if (n === null) return fail('st-n', figure.count === 'reps' ? text.textBadReps : text.textBadVolume);
      figure.n = String(n);
    }
    if (!loaded()) {
      figure.value = '';
      figure.pair = false;
      figure.kg = '';
      figure.kgPair = false;
      if (held()) {
        const typed = $('#st-held').value.trim().replace('.', ',');
        const kg = Number(typed.replace(',', '.'));
        if (typed !== '' && !(/^\d{1,3}(,\d{1,2})?$/.test(typed) && kg > 0 && kg <= 500)) return fail('st-held', text.textBadLoad);
        figure.kg = typed;
        figure.kgPair = typed !== '' && pairable() && $('#st-held-pair').checked;
      }
    } else if (figure.load === 'barbell') {
      const typed = $('#st-barbell').value.trim().replace('.', ',');
      const kg = Number(typed.replace(',', '.'));
      if (typed !== '' && !(/^\d{1,3}(,\d{1,2})?$/.test(typed) && kg > 0 && kg <= 500)) return fail('st-barbell', text.textBadLoad);
      figure.value = typed;
    } else if (figure.load) {
      const box = $(`[data-of="${figure.load}"]`);
      figure.value = $('input[type="radio"]:checked', box)?.value ?? '';
      figure.pair = $('[data-pair]', box)?.checked ?? false;
    }
    if (at.line === undefined) linesOf(at).push(figure);
    else linesOf(at)[at.line] = figure;
    return true;
  };

  // The sets of a lift (#745): one line is « 4 × 5 à 75 % » with its load. The load follows the % until the athlete types one.
  const hintOf = () => {
    const lift = blockOf(at).lift;
    const max = maxOf(lift);
    const percent = whole($('#st-pct').value, Number(text.minPercent), Number(text.maxPercent));
    $('#st-load-hint').textContent = max === null ? text.textForceNoMax
      : percent === null ? '' : format(lift.estimated ? text.textForceHintEstimated : text.textForceHint, percent, format(text.textKg, kgText(max)));
  };
  const followPercent = () => {
    const max = maxOf(blockOf(at).lift);
    const percent = whole($('#st-pct').value, Number(text.minPercent), Number(text.maxPercent));
    if (max !== null && percent !== null) $('#st-load').value = kgText(loadFrom(max, percent));
    hintOf();
  };
  $('#st-pct').addEventListener('input', () => {
    if (at.step === 'series') followPercent();
  });
  const openSeries = () => {
    const block = blockOf(at);
    const line = at.line === undefined ? null : block.lines[at.line];
    $('#st-sets').value = line?.sets ?? '5';
    $('#st-reps').value = line?.reps ?? '5';
    $('#st-pct').value = line ? line.pct : '75';
    $('#st-load').value = line?.load ?? '';
    const warm = $('#st-warm-set');
    if (warm) {
      // On a part that had a warm-up set (#770).
      warm.closest('label').hidden = !part().warmSets;
      warm.checked = line?.warm === true;
    }
    drawMax(section('series'), block.lift);
    if (!line) followPercent();
    else hintOf();
  };
  const keepSeries = () => {
    const { lines } = blockOf(at);
    const most = Number(text.maxSets);
    const sets = whole($('#st-sets').value, 1, most);
    const others = forceSets(part()) - (at.line === undefined ? 0 : Number(lines[at.line].sets));
    if (sets === null || others + sets > most) return fail('st-sets', text.textSetCount);
    const reps = whole($('#st-reps').value, 1, Number(text.maxSetReps));
    if (reps === null) return fail('st-reps', text.textSetReps);
    // The % may be left out; the load may not.
    const typed = $('#st-pct').value.trim();
    const percent = typed === '' ? '' : whole(typed, Number(text.minPercent), Number(text.maxPercent));
    if (percent === null) return fail('st-pct', text.textSetPercent);
    const given = $('#st-load').value.trim();
    if (given === '') return fail('st-load', text.textSetLoad);
    const load = kgOf(given);
    if (load === null) return fail('st-load', text.textBadLoad);
    const line = { ...lines[at.line], sets: String(sets), reps: String(reps), pct: String(percent), load };
    const warm = $('#st-warm-set');
    if (warm) line.warm = warm.checked;
    if (at.line === undefined) lines.push(line);
    else lines[at.line] = line;
    return true;
  };
  const drawSets = () => {
    const root = section('lift');
    const { lines } = blockOf(at);
    $('[data-sets]', root).replaceChildren(...lines.map((line, i) => {
      const item = copy('set-line');
      const words = forceLine(line);
      $('.row-title', item).textContent = words;
      $('.mv-sum', item).textContent = format(text.textKg, line.load);
      const menu = $('summary', item);
      menu.setAttribute('aria-label', format(menu.dataset.label, words));
      $('[data-edit]', item).addEventListener('click', (event) => {
        event.preventDefault();
        go(here({ step: 'series', line: i, back: true, from: at.from }));
      });
      for (const button of $$('[data-move]', item)) {
        const to = i + Number(button.dataset.move);
        button.disabled = to < 0 || to >= lines.length;
        button.addEventListener('click', () => {
          lines.splice(to, 0, ...lines.splice(i, 1));
          relistSets(to);
        });
      }
      $('[data-remove]', item).addEventListener('click', () => {
        lines.splice(i, 1);
        relistSets(Math.min(i, lines.length - 1));
      });
      return item;
    }));
    $('[data-add-series]', root).disabled = forceSets(part()) >= Number(text.maxSets);
    $('[data-add-lift]', root).disabled = forceSets(part()) >= Number(text.maxSets) || part().blocks.length >= Number(text.maxLines);
  };
  const relistSets = (focus) => {
    clear(section('lift'));
    drawSets();
    changed();
    ($$('[data-sets] summary')[focus] ?? $('[data-add-series]')).focus();
  };
  // The lift of a Force part is chosen among the tiles: its sets come next, or those it has already.
  const pickLift = (tile) => {
    const { blocks } = part();
    const b = at.block ?? 0;
    const other = blocks.findIndex((block, i) => i !== b && block.lift?.id === tile.dataset.id);
    if (edit) {
      const { id, name, figure = 'neutral', max = '', estimated = '' } = tile.dataset;
      edit.pickLift(at.part, b, { id, name, figure, max, estimated: estimated === '1' });
      return;
    }
    // A lift already entered is not entered twice: its sets are shown again.
    if (other >= 0) {
      go({ step: 'lift', part: at.part, block: other, from: at.from });
      return;
    }
    const { id, name, figure = 'neutral', max = '', estimated = '' } = tile.dataset;
    blocks[b].lift = { id, name, figure, max, estimated: estimated === '1' };
    go({ step: blocks[b].lines.length > 0 ? 'lift' : 'series', part: at.part, block: b, from: at.from });
  };

  const drawLines = () => {
    const root = section(at.step);
    const lines = linesOf(at);
    $('[data-lines]', root).replaceChildren(...lines.map((line, i) => {
      const item = fill('line', line, '.row-title', '.mv-sum', said(line));
      const menu = $('summary', item);
      menu.setAttribute('aria-label', format(menu.dataset.label, line.name));
      $('[data-edit]', item).addEventListener('click', (event) => {
        event.preventDefault();
        go(here({ step: 'figures', line: i }));
      });
      for (const button of $$('[data-move]', item)) {
        const to = i + Number(button.dataset.move);
        button.disabled = to < 0 || to >= lines.length;
        button.addEventListener('click', () => {
          lines.splice(to, 0, ...lines.splice(i, 1));
          relist(to);
        });
      }
      $('[data-remove]', item).addEventListener('click', () => {
        lines.splice(i, 1);
        relist(Math.min(i, lines.length - 1));
      });
      return item;
    }));
    $('[data-lines]', root).hidden = lines.length === 0;
    const add = $('[data-add-move]', root);
    add.disabled = lineCount(part()) >= Number(text.maxLines);
    $('[data-max-hint]').hidden = !isMax(part());
    if (at.step !== 'round') return;
    if (inBlocks(part())) drawBlocks();
    drawFree(add, lines);
    // How many turns of the movements an EMOM holds: « 4 fois », or « 3 fois, puis 1:00 ».
    const turns = $('[data-turn]', root);
    turns.hidden = !isEmom(part()) || problemOf(part()) !== null;
    if (turns.hidden) return;
    const [total, turn] = [Number(part().duration) * 60, turnOf(part())];
    const left = total % turn;
    $('span', turns).textContent = format(turns.dataset.turn, clock(turn));
    $('output', turns).value = left === 0 ? format(turns.dataset.whole, total / turn) : format(turns.dataset.rest, Math.floor(total / turn), clock(left));
  };
  // A Renfo goes by sets, each movement saying its own, or in a superset: by rounds of them all (#795, #811). Blocks of
  // rounds are a superset only, so that going to sets never drops the movements of another block.
  const drawWay = (root, given, b, offered) => {
    const choice = $('[data-free]', root);
    // A copy of the page kept before #811 has no such choice.
    if (!choice) return;
    const several = given.blocks.some((block, i) => i !== b && block.lines.length > 0);
    choice.hidden = !offered || several || b > 0;
    const note = $('[data-by-rounds]', root);
    if (note) note.hidden = !offered || !several || b > 0;
    const by = given.bySets ? 'sets' : 'rounds';
    for (const radio of $$('input[name="st-by"]', choice)) radio.checked = radio.value === by;
    const hint = $('#st-by-hint');
    hint.textContent = hint.dataset[by];
  };
  const drawFree = (add, lines) => {
    if (!$('[data-free-moves]')) return;
    const renfo = isRenfo(part());
    const free = isFree() && renfo;
    drawWay(section('round'), part(), at.block ?? 0, renfo);
    $('[data-free-moves]').hidden = !(free || (renfo && part().bySets)) || lines.length === 0;
    add.classList.toggle('btn-primary', free && lines.length === 0);
    $('[data-add-part]', section('round')).hidden = !freeAlone();
    $('[data-add-block]').hidden = free || !inBlocks(part()) || part().bySets === true;
    if (renfo) $('#st-rounds').closest('[data-for]').hidden = part().bySets === true;
  };
  // The movements said the other way. What the change leaves out, such as sets that differ, comes back with the choice
  // before it as long as nothing was touched since.
  const sayBy = (bySets) => {
    const given = part();
    const [block] = given.blocks;
    const now = JSON.stringify(block);
    const before = given.before;
    if (before?.made === now) given.blocks = [before.block];
    else if (bySets) {
      const count = Math.min(whole(block.rounds, 1, 99) ?? 1, Number(text.maxSets));
      given.blocks = [{ ...block, rounds: '1', lines: block.lines.map((line) => (line.rests ? { ...line, rests: Array(count).fill(line.rests[0]) } : sets.rowsOf(line, count))) }];
    } else {
      const count = Math.max(1, ...block.lines.filter((line) => line.rows).map((line) => line.rows.length));
      given.blocks = [{ ...block, rounds: String(count), lines: block.lines.map((line) => (line.rests ? { ...line, rests: [line.rests[0]] } : sets.lineOf(line))) }];
    }
    given.bySets = bySets;
    given.before = { block, made: JSON.stringify(given.blocks[0]) };
    clear(section(at.step));
    if (edit) edit.redraw();
    else {
      entitleRound();
      $('#st-rounds').value = given.blocks[0].rounds;
      drawLines();
    }
    changed();
  };
  for (const radio of $$('input[name="st-by"]')) radio.addEventListener('change', () => sayBy(radio.value === 'sets'));
  // The other blocks of a For Time or a Renfo that have movements, each opened again by its row.
  const drawBlocks = () => {
    const others = part().blocks.map((block, b) => [block, b]).filter(([block, b]) => b !== (at.block ?? 0) && block.lines.length > 0);
    const list = $('[data-blocks]');
    list.hidden = others.length === 0;
    list.replaceChildren(...others.map(([block, b]) => {
      const row = copy('block');
      const rounds = whole(block.rounds, 1, 99);
      $('.row-title', row).textContent = [format(text.textBlock, b + 1), ...(rounds ? [format(rounds === 1 ? text.textBlockOne : text.textBlockOther, rounds)] : [])].join(' · ');
      $('[data-block-lines]', row).textContent = block.lines.map((line) => `${line.rests ? clock(Number(line.rests[0])) : line.count === 's' ? clock(Number(line.seconds)) : line.count === 'reps' ? line.n : `${line.n} ${line.count}`} ${line.name}`).join(', ');
      $('a', row).addEventListener('click', (event) => {
        event.preventDefault();
        go({ step: 'round', part: at.part, block: b, from: at.from });
      });
      return row;
    }));
    $('[data-add-block]').disabled = lineCount(part()) >= Number(text.maxLines);
  };
  // What is wrong with the movements of a part, as the id of the place that says it and the message, then the block of a
  // For Time or a Renfo it is in; null when nothing is.
  const problemOf = (given) => {
    if (isRest(given)) return null;
    if (isText(given)) return given.text.trim() === '' ? ['st-text', text.textNoText] : null;
    if (isForce(given)) {
      if (linesIn(given).length === 0) return ['st-lift', text.textForceEmpty, 0];
      return forceSets(given) > Number(text.maxSets) ? ['st-lift', text.textSetCount, given.blocks.length - 1] : null;
    }
    // Rests alone do not describe a part (#95).
    if (linesIn(given).every((line) => line.rests) && !given.words?.trim()) return ['st-round', text.textEmpty];
    if (inBlocks(given)) {
      const wrong = given.blocks.findIndex((block) => block.lines.length > 0 && whole(block.rounds, 1, 99) === null);
      return wrong < 0 ? null : ['st-rounds', text.textBadBlock, wrong];
    }
    if (isEmom(given)) {
      if (!inTurn(given)) return null;
      const sharing = unfilled(given);
      if (sharing.length > 0) {
        const words = { 1: text.textMinuteOne, 2: text.textMinuteTwo }[sharing.length] ?? text.textMinuteOther;
        return ['st-minute', format(words, new Intl.ListFormat('fr').format(sharing.map((line) => line.name)), turnOf({ lines: sharing }))];
      }
      const [turn, total] = [turnOf(given), emomSeconds(given)];
      return turn > total ? ['st-minute', format(text.textTooLong, clock(turn), clock(total))] : null;
    }
    const max = given.lines.find((line) => line.max);
    return max && !isMax(given) ? ['st-round', format(text.textMaxAlone, max.name)] : null;
  };
  const relist = (focus) => {
    clear(section(at.step));
    drawLines();
    changed();
    ($$('[data-lines] summary', section(at.step))[focus] ?? $('[data-add-move]', section(at.step))).focus();
  };

  // The score of each part done, under the date.
  const drawScore = (given, p) => {
    const box = copy(given.type);
    for (const element of [box, ...box.querySelectorAll('*')]) {
      for (const attribute of [...element.attributes]) {
        if (attribute.value.includes('{p}')) attribute.value = attribute.value.replaceAll('{p}', `p${p + 1}`);
      }
    }
    // With several parts, each score is a card that names its part.
    if (state.parts.length > 1) {
      box.classList.add('card');
      $('h2', box).textContent = titleOf(given);
    }
    const { score } = given;
    const field = (name) => $(`#st-p${p + 1}-${name}`, box);
    if (isEmom(given)) {
      field('total').value = score.total;
      field('total').addEventListener('input', () => { score.total = field('total').value.trim(); });
      const unit = $('[data-cal]', box);
      if (given.lines.every((line) => line.countedIn === 'cal')) unit.textContent = unit.dataset.cal;
      return box;
    }
    if (isForTime(given)) {
      drawTime(given, box, field);
      return box;
    }
    const round = roundOf(given);
    const made = madeRounds(given);
    if (made !== null) {
      // The rounds follow the sets (#684).
      score.rounds = String(made);
      field('rounds').readOnly = true;
      for (const button of $$('[data-less], [data-more]', field('rounds').closest('[data-stepper]'))) button.disabled = true;
    }
    field('rounds').value = score.rounds;
    field('extra').value = score.extra;
    field('total').value = score.total;
    field(`in-${unitOf(given)}`).checked = true;
    $('[data-units]', box).hidden = isMax(given) || made !== null;
    field('total-hint').hidden = buyInOf(given).length === 0;
    field(`last-${score.last}`).checked = true;
    const hint = field('extra-hint');
    // A part in words alone has no round to measure the last one by (#770).
    hint.textContent = round > 0 ? format(hint.dataset.text, round) : '';
    field('extra').closest('[data-stepper]').dataset.max = String(round > 0 ? round - 1 : 999);
    $('[data-last="detail"] .tiles', box).replaceChildren(...given.lines.map((line, i) => {
      const tile = fill('entry', line, '.tile-name');
      const input = $('input', tile);
      const unit = $('.unit', tile);
      input.id = `st-p${p + 1}-lr${i + 1}`;
      unit.id = `${input.id}-of`;
      $('label', tile).htmlFor = input.id;
      input.setAttribute('aria-describedby', `${unit.id} st-p${p + 1}-tiles-err`);
      input.value = line.done ?? '';
      const counted = unitCounted(line);
      unit.textContent = format(unit.dataset.text, `${countOf(given, line)}${counted === 'reps' ? '' : ` ${counted}`}`);
      // A rest, or a movement that counts nothing.
      tile.hidden = countOf(given, line) === 0;
      input.addEventListener('input', () => { line.done = input.value.trim(); });
      return tile;
    }));
    const follow = () => {
      // The choice made for a round comes back with one.
      if (!isMax(given) && made === null) score.unit = field('in-reps').checked ? 'reps' : 'rounds';
      score.last = field('last-total').checked ? 'total' : 'detail';
      for (const name of ['rounds', 'extra', 'total']) score[name] = field(name).value.trim();
      for (const element of $$('[data-in]', box)) element.hidden = element.dataset.in !== unitOf(given);
      for (const element of $$('[data-last]', box)) element.hidden = element.dataset.last !== score.last;
      $('[data-score]', box).value = scoreOf(given);
    };
    box.addEventListener('input', follow);
    box.addEventListener('change', follow);
    follow();
    return box;
  };
  // A time, or with a cap what was left when it rang (#744).
  const drawTime = (given, box, field) => {
    const { score } = given;
    const time = field('time');
    const write = (digits) => { time.value = digits ? `${digits.slice(0, -2) || '0'}:${digits.slice(-2).padStart(2, '0')}` : ''; };
    time.value = score.time;
    // Typed as digits, filled from the right: 1, 13, 134 then 1342 read 0:01, 0:13, 1:34 then 13:42.
    time.addEventListener('input', () => {
      write(time.value.replace(/\D/g, '').replace(/^0+/, '').slice(0, 5));
      time.setSelectionRange(time.value.length, time.value.length);
    });
    // 75 seconds are allowed while typing, and are a minute more once the field is left.
    time.addEventListener('change', () => {
      if (time.value !== '') time.value = clock(secondsOf(time.value));
    });
    const older = score.done != null;
    field('missing').value = older ? score.done : score.missing;
    const hint = field('missing-hint');
    hint.textContent = older ? text.textDoneHint : hint.dataset.text;
    if (older) {
      $(`label[for="${field('missing').id}"]`, box).textContent = text.textDoneLabel;
      field('missing').closest('[data-stepper]').dataset.min = '0';
    }
    $('[data-outcomes]', box).hidden = !given.withCap;
    field(`out-${isCapped(given) ? 'capped' : 'finished'}`).checked = true;
    const follow = () => {
      // The outcome chosen comes back with a cap.
      if (given.withCap) score.outcome = field('out-capped').checked ? 'capped' : 'finished';
      score.time = time.value;
      score[older ? 'done' : 'missing'] = field('missing').value.trim();
      for (const element of $$('[data-outcome]', box)) element.hidden = (element.dataset.outcome === 'capped') !== isCapped(given);
      $('[data-score]', box).value = scoreOf(given);
    };
    box.addEventListener('input', follow);
    box.addEventListener('change', follow);
    follow();
  };
  const checkScore = (given, p) => {
    const id = (name) => `st-p${p + 1}-${name}`;
    if (isForTime(given)) {
      const { time, missing, done } = given.score;
      if (isCapped(given) && done != null) return whole(done, 0, 99999) !== null || fail(id('missing'), text.textBadDone);
      if (isCapped(given)) return whole(missing, 1, 99999) !== null || fail(id('missing'), missing === '' ? text.textNoMissing : text.textBadMissing);
      if (time === '') return fail(id('time'), text.textNoTime);
      if (secondsOf(time) > Number(text.maxTime)) return fail(id('time'), text.textBadTime);
      return !given.withCap || secondsOf(time) <= Number(given.cap) * 60 || fail(id('time'), text.textOverCap);
    }
    const { last, extra, total } = given.score;
    const rounds = roundsGiven(given);
    if (isEmom(given)) return whole(total, 1, 99999) !== null || fail(id('total'), total === '' ? text.textNoResult : text.textBadResult);
    if (unitOf(given) === 'reps') return whole(total, 1, 99999) !== null || fail(id('total'), total === '' ? text.textNoScore : text.textBadExtra);
    if (whole(rounds, 0, 999) === null) return fail(id('rounds'), text.textBadRounds);
    if (last === 'total') {
      const round = roundOf(given);
      const typed = whole(extra || '0', 0, 99999);
      if (typed === null) return fail(id('extra'), text.textBadExtra);
      if (round > 0 && typed >= round) return fail(id('extra'), text.textOverRound);
    } else {
      for (const [i, line] of given.lines.entries()) {
        const most = countOf(given, line);
        if (most === 0 || whole(line.done || '0', 0, most) !== null) continue;
        fail(id('tiles'), format(text.textBadTile, line.name, most));
        const input = document.getElementById(id(`lr${i + 1}`));
        input.setAttribute('aria-invalid', 'true');
        input.focus();
        return false;
      }
    }
    return Number(rounds) > 0 || extraOf(given) > 0 || fail(id('rounds'), text.textNoScore);
  };

  const followAhead = () => {
    const plan = ahead();
    edit?.followAhead(plan);
    for (const element of $$('[data-when]')) element.hidden = (element.dataset.when === 'ahead') !== plan;
    // With no part that has a score to give, the step asks the date only, as for a date to come (#745).
    const dateOnly = plan || !state.parts.some(scored);
    for (const element of $$('h1 [data-when]', section('end'))) element.hidden = (element.dataset.when === 'ahead') !== dateOnly;
    // The row of the date on the summary names the score only when there is one.
    for (const element of edit ? [] : $$('.row-title [data-when]', section('summary'))) element.hidden = (element.dataset.when === 'ahead') !== dateOnly;
  };

  // The duration of a movement is left out when every one of the EMOM lasts a minute, as on the card of the session.
  const onTile = (given, line) => said(isEmom(given) && given.lines.every((each) => each.seconds === '60') ? { ...line, count: '' } : line, true);
  // A number stays with its unit: a tile is narrow.
  const unbroken = (words) => words.replace(/(\d) (?=[a-z])/g, '$1\u00a0');
  // The tiles of a part: its buy-in first, then one round; « 3 × 10 » for a line of a block of 3 rounds.
  // One tile per lift of a Force part: its heaviest line, « 5 × 3 ».
  const liftTiles = (given) => given.blocks.filter((block) => block.lift && block.lines.length > 0).map((block) => {
    const heaviest = block.lines.reduce((top, line) => (Number(line.load.replace(',', '.')) > Number(top.load.replace(',', '.')) ? line : top));
    return fill('tile', block.lift, '.tile-name', '.tile-scheme', `${heaviest.sets}\u00a0×\u00a0${heaviest.reps}`);
  });
  const tilesOf = (given) => isForce(given) ? liftTiles(given) : [
    ...buyInOf(given).map((line) => fill('tile', line, '.tile-name', '.tile-scheme', format(text.textBuyIn, unbroken(said(line, true))))),
    ...(inBlocks(given) ? given.blocks : [{ rounds: '1', lines: given.lines }]).flatMap((block) =>
      block.lines.map((line) => fill('tile', line, '.tile-name', '.tile-scheme', `${Number(block.rounds) > 1 ? `${block.rounds}\u00a0×\u00a0` : ''}${unbroken(onTile(given, line))}`))),
  ];

  // A rest has no movement to show (#747); a text is shown as it was written, line by line (#748).
  const drawTiles = (card, given) => {
    if (isRest(given)) $('.part-tiles', card).remove();
    else if (isText(given)) {
      const lines = document.createElement('ul');
      lines.className = 'movement-lines';
      lines.append(...given.text.split('\n').filter((line) => line.trim() !== '').map((line) => {
        const item = document.createElement('li');
        item.textContent = line.trim();
        return item;
      }));
      $('.part-tiles', card).replaceWith(lines);
    }
    else $('.tiles', card).replaceChildren(...tilesOf(given));
  };

  const dayOf = (date) => {
    const day = date ? new Intl.DateTimeFormat('fr-FR', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }).format(new Date(date)) : '';
    return day.charAt(0).toUpperCase() + day.slice(1);
  };
  const drawSummary = () => {
    $('[data-date]').textContent = dayOf($('#date').value);
    const list = $('[data-parts]');
    list.replaceChildren(...state.parts.map((given, p) => {
      const card = copy('part');
      const link = $('a.stretched', card);
      link.textContent = titleOf(given);
      link.addEventListener('click', (event) => {
        event.preventDefault();
        go(firstOf(p, 'summary'));
      });
      $('.session-head-chev strong', card).textContent = ahead() || !scored(given) ? '' : scoreOf(given);
      drawTiles(card, given);
      return card;
    }));
    wireTileArrows(list);
    // A run counts a rest down between two parts only. A copy of the page kept before #748 has no such line.
    const passed = $('[data-rest-hint]');
    if (passed) passed.hidden = !(ahead() && (isRest(state.parts[0]) || isRest(state.parts.at(-1))));
    const words = $('[data-rpe-words]');
    words.textContent = state.rpe ? words.getAttribute(`data-rpe-${state.rpe}`) : words.dataset.none;
    $('[data-rpe-level]').textContent = state.rpe ?? '';
  };

  // Each step: what it draws when shown, what it checks when left with « Continuer », where that leads, and the step
  // before it when the history has none.
  // The number of rounds of a For Time comes before its movements.
  const toRound = () => (isForce(part())
    ? { step: part().blocks[0].lift ? 'lift' : 'moves', part: at.part, block: 0, from: at.from }
    : { step: inBlocks(part()) || part().lines.length > 0 ? 'round' : 'moves', part: at.part, from: at.from });
  // A Renfo has no step of its duration: it begins with its rounds (#746).
  const beforeRound = () => (at.block > 0 ? { step: isForce(part()) ? 'lift' : 'round', part: at.part, block: at.block - 1 } : isRenfo(part()) ? (isFree() && at.part === 0 ? null : { step: 'type', part: at.part }) : part().withBuyIn ? { step: 'buyIn', part: at.part, list: 'buyIn' } : { step: 'time', part: at.part });
  // The first step of a part, to correct it from the summary or the list of parts.
  const firstOf = (p, from) => (soleStep(state.parts[p]) ? { step: soleStep(state.parts[p]), part: p, from } : isRenfo(state.parts[p]) ? { step: 'round', part: p, block: 0, from } : { step: 'time', part: p, from });
  // A block left without a movement is dropped, unless its part has no other.
  const dropEmptyBlocks = () => {
    for (const given of state.parts) {
      const full = given.blocks.filter((block) => block.lines.length > 0);
      if (full.length > 0) given.blocks = full;
    }
  };
  const STEPS = {
    type: {
      show: () => {
        entitle('type', at.part > 0 ? text.textThen : undefined);
        // Only where the entry begins; a copy of the page kept before #748 has no such notice.
        const left = $('[data-long-draft]');
        if (left) left.hidden = state.parts.length > 0 || !longDraft();
      },
      // The first part leaves the flow; the next ones come from « Une autre partie ? ».
      before: () => (at.part > 0 ? { step: 'parts' } : null),
    },
    time: {
      show: () => {
        const capped = isForTime(part());
        entitle('time', capped ? text.textCap : undefined);
        const wheel = $('[data-wheel="st-duration"]');
        wheel.setAttribute('aria-label', capped ? wheel.dataset.ofCap : wheel.dataset.ofDuration);
        const { dataset } = wheel.closest('.wheel');
        wheel.closest('.wheel').setAttribute('aria-label', capped ? dataset.ofCap : dataset.ofDuration);
        // The duration last: its change reads the whole step.
        $('#st-times').value = part().times;
        $('#st-buy-in').checked = part().withBuyIn;
        // A benchmark has no buy-in, and its For Time may have been done several times (#771).
        $('#st-buy-in').closest('label').hidden = Boolean(part().attempt);
        if (part().attempt && isForTime(part())) $('#st-times').closest('[data-for]').hidden = false;
        put('st-duration', capped ? part().cap : part().duration);
        followCap();
      },
      // « Continuer » takes the cap shown; the button beside it goes on without one.
      leave: () => {
        const times = whole($('#st-times').value, 1, 10);
        if ((!isForTime(part()) || part().attempt) && times === null) return fail('st-times', text.textTimes);
        if (isForTime(part())) part().withCap = true;
        if (!isForTime(part()) || part().attempt) part().times = String(times);
        return true;
      },
      next: () => (part().withBuyIn ? { step: 'buyIn', part: at.part, list: 'buyIn', from: at.from } : toRound()),
      before: () => ({ step: 'type', part: at.part }),
    },
    // #747: the one step of a rest between two parts.
    rest: {
      show: () => {
        // A rest between two parts, or one among the movements of a part (#769), taken after each set.
        const among = isAmong(at) ? linesOf(at)[at.line] ?? { rests: ['60'] } : null;
        put('st-rest', among ? among.rests[0] || '60' : part().rest);
        // By rounds, the rest is taken once in each.
        const of = among === null ? 'parts' : isRenfo(part()) && !part().bySets ? 'round' : 'sets';
        for (const hint of $$('[data-rest-note]', section('rest'))) hint.hidden = hint.dataset.restNote !== of;
      },
      leave: () => {
        if (at.line !== undefined) {
          const line = linesOf(at)[at.line];
          const given = $('#st-rest').value;
          // Rests that differ keep their times until another is chosen.
          if (given !== (line.rests[0] || '60')) line.rests = line.rests.map(() => given);
          return true;
        }
        if (isAmong(at)) {
          const { id, name, figure: symbol = 'neutral' } = $(`[data-group] a[data-id="${CSS.escape(at.id)}"]`).dataset;
          linesOf(at).push({ id, name, figure: symbol, count: 'rest', n: '0', load: '', value: '', rests: [$('#st-rest').value] });
          sets.follow(part());
          return true;
        }
        part().given = true;
        return true;
      },
      next: () => (isAmong(at) ? null : { step: at.from ?? 'parts' }),
      before: () => (isAmong(at) ? here({ step: 'round' }) : { step: 'type', part: at.part }),
    },
    // #748: the one step of a part in the athlete's words.
    text: {
      show: () => { $('#st-text').value = part().text; },
      leave: () => {
        const problem = problemOf(part());
        return problem === null || fail(...problem);
      },
      next: () => ({ step: at.from ?? 'parts' }),
      before: () => ({ step: 'type', part: at.part }),
    },
    buyIn: {
      show: drawLines,
      leave: () => part().buyIn.length > 0 || fail('st-buyIn', text.textEmpty),
      next: () => toRound(),
      before: () => ({ step: 'time', part: at.part }),
    },
    moves: {
      show: () => {
        search.value = '';
        entitle('moves', isForce(part()) ? text.textForceTitle : undefined);
        const { linesText, buyInText, emomText, blockText } = $('#st-chosen-h').dataset;
        $('#st-chosen-h').textContent = isEmom(part()) ? emomText : inBlocks(part()) ? blockText : at.list === 'buyIn' ? buyInText : linesText;
        $('[data-chosen] ul').replaceChildren(...linesOf(at).map((line, i) => {
          const item = fill('pick', line, '.pick-name', '.pick-note', said(line));
          $('a', item).addEventListener('click', (event) => {
            event.preventDefault();
            go(here({ step: 'figures', line: i }));
          });
          return item;
        }));
        $('[data-chosen-next]').hidden = linesOf(at).length === 0 || isForce(part());
        filter();
      },
      // From the list, back to it; else on to it.
      next: () => (at.back ? null : here({ step: stepOf(at), from: at.from })),
      before: () => (isForce(part()) ? (blockOf(at).lines.length > 0 ? here({ step: 'lift' }) : beforeRound())
        : at.list === 'buyIn' || inBlocks(part()) || part().lines.length > 0 ? here({ step: stepOf(at) }) : beforeRound()),
    },
    // #745: the sets of one lift of a Force part, then the figures of one line of them.
    lift: {
      show: () => {
        const { lift } = blockOf(at);
        entitle('lift', lift.name);
        drawMax(section('lift'), lift);
        drawSets();
      },
      leave: () => {
        const problem = problemOf(part());
        if (problem === null) return true;
        // What is wrong in another lift is said there: the next step leads to it.
        const [id, message, block = at.block ?? 0] = problem;
        return block !== (at.block ?? 0) || fail(id, message);
      },
      next: () => ({ step: at.from ?? 'parts' }),
      before: () => beforeRound(),
    },
    series: {
      show: openSeries,
      leave: keepSeries,
      // From the lift, back to it; else on to it.
      next: () => (at.back ? null : { step: 'lift', part: at.part, block: at.block, from: at.from }),
      before: () => (blockOf(at).lines.length > 0 ? { step: 'lift', part: at.part, block: at.block, from: at.from } : { step: 'moves', part: at.part, block: at.block, from: at.from }),
    },
    figures: { show: openFigures, leave: keepFigures, next: () => null, before: () => here({ step: 'moves' }) },
    // A copy of the page kept before #795 has no such step.
    sets: {
      show: () => sets.show(),
      leave: () => {
        if (sets.leave() !== true) return false;
        sets.follow(part());
        return true;
      },
      next: () => null,
      before: () => here({ step: 'moves' }),
    },
    round: {
      show: () => {
        entitleRound();
        if (inBlocks(part())) $('#st-rounds').value = blockOf(at).rounds;
        drawLines();
      },
      leave: () => {
        const problem = problemOf(part());
        if (problem === null) return true;
        // What is wrong in another block is said there: the next step leads to it.
        const [id, message, block = at.block ?? 0] = problem;
        return block !== (at.block ?? 0) || fail(id, message);
      },
      next: () => ({ step: at.from ?? (freeAlone() ? 'end' : 'parts') }),
      before: () => beforeRound(),
    },
    // Every part entered, in order, as in « Séances »: each is corrected, moved or removed.
    parts: {
      show: () => {
        const list = $('[data-listed]');
        list.replaceChildren(...state.parts.map((given, p) => {
          const card = copy('listed');
          const link = $('a.stretched', card);
          link.textContent = titleOf(given);
          link.addEventListener('click', (event) => {
            event.preventDefault();
            go(firstOf(p, 'parts'));
          });
          const menu = $('summary', card);
          menu.setAttribute('aria-label', format(menu.dataset.label, titleOf(given)));
          for (const button of $$('[data-move]', card)) {
            const to = p + Number(button.dataset.move);
            button.disabled = to < 0 || to >= state.parts.length;
            button.addEventListener('click', () => {
              state.parts.splice(to, 0, ...state.parts.splice(p, 1));
              relistParts(to);
            });
          }
          $('[data-remove]', card).addEventListener('click', () => {
            state.parts.splice(p, 1);
            // With nothing left, the choice of a type starts again.
            if (state.parts.length === 0) {
              replace(begun());
              changed();
            } else relistParts(Math.min(p, state.parts.length - 1));
          });
          drawTiles(card, given);
          return card;
        }));
        wireTileArrows(list);
        $('[data-add-part]', section('parts')).hidden = state.parts.length >= Number(text.maxParts);
      },
      // A session has a part that is not a rest (#747), as the server checks.
      leave: () => !onlyRests() || fail('st-parts', text.textOnlyRests),
      next: () => ({ step: 'end' }),
      before: () => soleStep(state.parts.at(-1)) ? { step: soleStep(state.parts.at(-1)), part: state.parts.length - 1 } : ({ step: isForce(state.parts.at(-1)) ? 'lift' : 'round', part: state.parts.length - 1, block: state.parts.at(-1).blocks.length - 1 }),
    },
    end: {
      show: () => {
        $('[data-scores]').replaceChildren(...state.parts.flatMap((given, p) => (scored(given) ? [drawScore(given, p)] : [])));
        wireTileArrows($('[data-scores]'));
      },
      leave: () => {
        if ($('#date').value === '') return fail('date', text.textNoDate);
        if (proposing && $('#date').value < $('#date').min) return fail('date', text.textPastDate);
        return ahead() || state.parts.every((given, p) => !scored(given) || checkScore(given, p));
      },
      next: () => ({ step: at.from ?? (ahead() ? 'summary' : 'rpe') }),
      before: () => (freeAlone() ? { step: 'round', part: 0 } : { step: 'parts' }),
    },
    rpe: { next: () => ({ step: 'summary' }), before: () => ({ step: 'end' }) },
    summary: { show: drawSummary, before: () => ({ step: ahead() ? 'end' : 'rpe' }) },
  };

  const onlyRests = () => state.parts.every(isRest);
  // A rest among the movements of a part, saved or being added, not one between two parts.
  const isAmong = (to) => to.line !== undefined || to.id !== undefined || to.name !== undefined;
  // Where a new session begins: the type of its first part, which « Renfo libre » knows.
  const begun = () => {
    if (isFree()) state.parts = [newFree()];
    return { step: isFree() ? 'round' : 'type', part: 0 };
  };
  const relistParts = (focus) => {
    clear(section('parts'));
    STEPS.parts.show();
    changed();
    ($$('[data-listed] summary')[focus] ?? $('[data-add-part]', section('parts'))).focus();
  };

  // A For Time left without a cap keeps none unless the athlete gives it one (#748): « Pas de time cap » is then the main
  // button, the one of Enter too, and the other says the cap it would set.
  const uncapped = () => at.step === 'time' && isForTime(part()) && !part().withCap;
  const followCap = () => {
    const root = section('time');
    const go = $('[data-next]', root);
    go.dataset.first ??= go.textContent;
    go.textContent = uncapped() && text.textCapOf ? format(text.textCapOf, part().cap) : go.dataset.first;
    go.classList.toggle('btn-primary', !uncapped());
    $('[data-no-cap]', root).classList.toggle('btn-primary', uncapped());
  };

  // The place of a step of a Force part that speaks of a lift or a line that is gone (#745).
  const forcePlace = (to) => {
    const { blocks } = state.parts[to.part];
    const block = Math.min(to.block ?? 0, blocks.length - 1);
    const there = blocks[block];
    const place = { part: to.part, block, from: to.from };
    if (!there.lift || to.step === 'moves') return { step: 'moves', ...place };
    if (there.lines.length === 0) return { step: 'series', ...place };
    if (to.step === 'series' && to.line !== undefined && !there.lines[to.line]) return { step: 'lift', ...place };
    return { ...to, ...place };
  };
  // The steps that ask something of one part.
  const OF_A_PART = ['time', 'rest', 'text', 'buyIn', 'moves', 'figures', 'round', 'lift', 'series', 'sets'];
  // A step of the history may speak of a part or a line that is gone.
  const possible = (to) => {
    if (!STEPS[to?.step] || (to.step !== 'type' && state.parts.length === 0)) return { step: 'type', part: 0 };
    // A rest and a text have one step, which is their own (#747, #748).
    const sole = soleStep(state.parts[to.part]);
    if (OF_A_PART.includes(to.step) && sole && to.step !== sole) return { step: sole, part: to.part, from: to.from };
    if (['figures', 'sets', 'rest'].includes(to.step) && isRenfo(state.parts[to.part]) && isAmong(to)) {
      return to.line !== undefined && !linesOf(to)[to.line] ? { step: 'round', part: to.part, block: to.block, from: to.from } : { ...to, step: pageOf(to) };
    }
    if (['rest', 'text'].includes(to.step) && state.parts[to.part] && !sole) return possible({ step: 'time', part: to.part });
    // A Renfo has no step of its duration nor of a buy-in (#746).
    if (['time', 'buyIn'].includes(to.step) && isRenfo(state.parts[to.part])) return { step: 'round', part: to.part, from: to.from };
    // The type of a part to come is asked for the next place only.
    if (to.step === 'type') return { step: 'type', part: Math.min(to.part ?? 0, state.parts.length) };
    // A part that is gone: the next one is the part to add.
    if (OF_A_PART.includes(to.step) && !state.parts[to.part]) return { step: 'type', part: state.parts.length };
    // The steps of a Force part are its own; a part changed to another type leaves them.
    if (['moves', 'lift', 'series', 'round', 'buyIn', 'figures'].includes(to.step) && isForce(state.parts[to.part])) return forcePlace({ ...to, step: ['moves', 'lift', 'series'].includes(to.step) ? to.step : 'lift' });
    if (['lift', 'series'].includes(to.step)) return { step: 'time', part: to.part };
    if (to.block > state.parts[to.part]?.blocks.length - 1) return { step: 'round', part: to.part, block: state.parts[to.part].blocks.length - 1, from: to.from };
    if (to.list === 'buyIn' && !state.parts[to.part].withBuyIn) return { step: 'time', part: to.part };
    if (to.step === 'figures' && to.line !== undefined && !linesOf(to)[to.line]) return { step: stepOf(to), part: to.part, list: to.list, block: to.block };
    if (['parts', 'end', 'rpe', 'summary'].includes(to.step)) {
      if (onlyRests()) return { step: 'parts' };
      for (const [p, each] of state.parts.entries()) {
        if (each.withBuyIn && each.buyIn.length === 0) return { step: 'buyIn', part: p, list: 'buyIn' };
        const problem = problemOf(each);
        if (problem !== null) return isText(each) ? { step: 'text', part: p } : isForce(each) ? forcePlace({ step: 'lift', part: p, block: problem[2] }) : { step: 'round', part: p, block: problem[2] };
      }
    }
    return to;
  };

  const eyebrow = () => {
    if (edit) return edit.eyebrow();
    const given = part();
    if (freeAlone() && at.step !== 'type') return ['round', 'end'].includes(at.step) ? text.textFreeStart : text.textFree;
    // The sets of a lift are asked under its name (#745).
    if (at.step === 'series') return [typeName(given.type), blockOf(at).lift.name].join(' · ');
    const count = state.parts.length === 1 ? text.textPartsOne : format(text.textPartsOther, state.parts.length);
    const last = at.step === 'parts' || (at.step === 'end' && state.parts.length > 1) ? [count] : at.step === 'end' ? state.parts.map(titleOf) : at.step === 'summary' ? [] : [format(text.textPart, at.part + 1), ...(at.step !== 'type' && given ? [typeName(given.type)] : []), ...(inBlocks(given) && ['round', 'moves', 'figures'].includes(at.step) && given.blocks.length > 1 ? [format(text.textBlock, (at.block ?? 0) + 1)] : [])];
    return [isFree() ? text.textFree : text.textFlow, ...last].join(' · ');
  };

  const show = (to, focus = true) => {
    // A part given a type and nothing more, then left, is not kept.
    if (to?.step === 'parts') while (state.parts.length > 0 && !started(state.parts.at(-1))) state.parts.pop();
    if (isFree() && to?.step === 'round') while (state.parts.length - 1 > to.part && !started(state.parts.at(-1))) state.parts.pop();
    if (!edit && ['parts', 'end', 'rpe', 'summary'].includes(to?.step)) dropEmptyBlocks();
    at = edit ? edit.place(to) : possible(to);
    edit?.tidy(at.step);
    // The figures belong to the tiles they were opened from.
    state.at = ['figures', 'sets'].includes(at.step) || (at.step === 'rest' && isAmong(at)) ? here({ step: at.line === undefined ? 'moves' : stepOf(at) }) : at.step === 'series' ? here({ step: blockOf(at).lines.length > 0 ? 'lift' : 'moves' }) : at;
    const now = section(at.step);
    for (const each of $$(':scope > section[data-step]')) each.hidden = each !== now;
    const line = $('[data-eyebrow]', now);
    if (line && at.step !== 'rpe') line.textContent = eyebrow();
    clear(now);
    followAhead();
    // What a step shows for some types only.
    for (const element of $$('[data-for]', now)) element.hidden = !element.dataset.for.split(' ').includes(part()?.type);
    STEPS[at.step].show?.();
    window.scrollTo(0, 0);
    if (focus) $('h1', now).focus({ preventScroll: true });
    if (edit || state.parts.length > 0) changed();
  };
  const depth = () => history.state?.depth ?? 0;
  const go = (to) => {
    // The page of a session or of a part is where the pages opened from it come back to.
    const home = ['edit', 'part'].includes(at.step) ? depth() : history.state?.home;
    history.pushState({ flow: to, depth: depth() + 1, home }, '');
    show(to);
  };
  const replace = (to, focus) => {
    history.replaceState({ flow: to, depth: depth(), home: history.state?.home }, '');
    show(to, focus);
  };
  window.addEventListener('popstate', (event) => {
    if (event.state?.flow) show(event.state.flow);
  });
  const goBack = () => {
    if (depth() > 0) history.back();
    else if (edit) edit.home();
    else replace(STEPS[at.step].before());
  };

  // Only « Continuer » checks: going back never asks for anything.
  const next = () => {
    clear(section(at.step));
    if (STEPS[at.step].leave && STEPS[at.step].leave() !== true) return;
    advance();
  };
  const advance = () => {
    write();
    if (edit) {
      edit.finish();
      return;
    }
    const to = STEPS[at.step].next();
    changed();
    if (to) go(to);
    else goBack();
  };

  form.addEventListener('click', (event) => {
    const on = (selector) => event.target.closest(selector);
    if (on('[data-back]')) {
      // From the first step, the arrow leaves the flow by its link.
      if (depth() === 0 && (edit ? edit.leaves() : STEPS[at.step].before() === null)) return;
      event.preventDefault();
      goBack();
    } else if (on('[data-next]')) {
      next();
    } else if (on('[data-skip]')) {
      for (const radio of $$('input[name="Rpe"]')) radio.checked = false;
      state.rpe = null;
      next();
    } else if (on('[data-no-cap]')) {
      part().withCap = false;
      advance();
    } else if (on('[data-type]')) {
      event.preventDefault();
      const { type } = on('[data-type]').dataset;
      if (state.parts[at.part]?.type !== type) state.parts[at.part] = isFree() && type === 'accessory' ? newFree() : newPart(type);
      if (edit) edit.chosen(part(), at.part);
      else if (soleStep(part())) go({ step: soleStep(part()), part: at.part });
      else go(isRenfo(part()) ? toRound() : { step: 'time', part: at.part });
    } else if (on('[data-add-part]')) {
      // From the Renfo of « Renfo libre », its movements first.
      if (at.step === 'round') {
        clear(section('round'));
        if (STEPS.round.leave() !== true) return;
      }
      go({ step: 'type', part: state.parts.length });
    } else if (on('[data-add-series]')) {
      go(here({ step: 'series', back: true, from: at.from }));
    } else if (on('[data-add-lift]')) {
      clear(section('lift'));
      if (STEPS.lift.leave() === true) {
        const { blocks } = part();
        if (blocks.every((block) => block.lines.length > 0)) blocks.push(newBlock());
        go({ step: 'moves', part: at.part, block: blocks.findIndex((block) => block.lines.length === 0), from: at.from });
      }
    } else if (on('[data-add-move]')) {
      go(here({ step: 'moves', back: true }));
    } else if (on('[data-add-block]')) {
      clear(section('round'));
      // The movements of this block first; one already added and left empty is the one to fill.
      if (linesOf(at).length === 0) fail('st-round', text.textEmpty);
      else if (STEPS.round.leave() === true) {
        const { blocks } = part();
        if (blocks.every((block) => block.lines.length > 0)) blocks.push(newBlock());
        go({ step: 'round', part: at.part, block: blocks.findIndex((block) => block.lines.length === 0), from: at.from });
      }
    } else if (on('[data-jump]')) {
      event.preventDefault();
      const heading = $(on('[data-jump]').getAttribute('href'));
      heading.scrollIntoView();
      heading.focus({ preventScroll: true });
    } else if (on('[data-group] a.pick')) {
      event.preventDefault();
      if (isForce(part())) pickLift(on('a.pick'));
      else if (lineCount(part()) >= Number(text.maxLines)) fail('st-q', text.textFull);
      else go(here({ step: 'figures', id: on('a.pick').dataset.id, rest: on('a.pick').dataset.rest !== undefined }));
    } else if (on('[data-create]')) {
      const asked = search.value.trim();
      const name = asked.charAt(0).toUpperCase() + asked.slice(1);
      if (lineCount(part()) >= Number(text.maxLines)) fail('st-q', text.textFull);
      else if (name.length < Number(text.nameMin) || name.length > Number(text.nameMax)) fail('st-q', text.textName);
      else go(here({ step: 'figures', name }));
    } else if (on('[data-open]')) {
      event.preventDefault();
      go({ step: on('[data-open]').dataset.open, from: 'summary' });
    }
  });

  // What is typed is kept as it is typed, so that going back loses nothing.
  const collect = () => {
    if (at.step === 'time') {
      const typed = $('#st-duration').value;
      // Another duration chosen for a For Time without a cap gives it one (#748).
      if (isForTime(part()) && typed !== part().cap) part().withCap = true;
      part()[isForTime(part()) ? 'cap' : 'duration'] = typed;
      followCap();
      part().times = $('#st-times').value.trim();
      part().withBuyIn = $('#st-buy-in').checked;
    }
    if (at.step === 'text') part().text = $('#st-text').value;
    if (at.step === 'rest' && !isAmong(at)) part().rest = $('#st-rest').value;
    if (at.step === 'round' && inBlocks(part()) && !part().bySets) blockOf(at).rounds = $('#st-rounds').value.trim();
    const date = $('#date');
    state.date = !text.sessionId && date.value === date.defaultValue ? null : date.value;
    state.rpe = $('input[name="Rpe"]:checked')?.value || null;
    state.notes = $('#notes').value;
    changed();
  };
  for (const type of ['input', 'change']) {
    form.addEventListener(type, (event) => {
      collect();
      if (event.target.id === 'date') followAhead();
    });
  }
  // Enter continues, as it would send a form; it must not send this one before its summary.
  form.addEventListener('keydown', (event) => {
    if (event.key !== 'Enter' || event.isComposing || !event.target.matches('input')) return;
    event.preventDefault();
    if (at.step === 'moves' || at.step === 'summary' || at.step === 'edit') event.target.blur();
    else if (uncapped()) advance();
    else next();
  });

  // --- Opening ----------------------------------------------------------------------------------------------------

  const read = (json) => {
    try {
      const given = JSON.parse(json);
      return Array.isArray(given?.parts) && given.parts.length > 0 ? { ...empty(), ...given, parts: given.parts.map((each) => ({ ...newPart(each.type), ...each })) } : null;
    } catch {
      return null;
    }
  };
  const take = (given) => {
    state = given;
    if (state.date) $('#date').value = state.date;
    $('#notes').value = state.notes;
    for (const radio of $$('input[name="Rpe"]')) radio.checked = state.rpe !== null && radio.value === String(state.rpe);
  };

  // The step and the place of a field the server refused, by the id it has in the session form.
  // The same for a Force part (#745): the sets of the form are those of its lines, in order.
  const forceRefusedAt = (p, rest) => {
    const { blocks } = state.parts[p];
    if (rest === 'note') return [{ step: 'round', part: p }, 'st-words'];
    if (rest === 'fcap-min') return [{ step: 'time', part: p }, 'st-duration'];
    const lift = /^lift(\d*)$/.exec(rest);
    if (lift) return [{ step: 'lift', part: p, block: Math.max(0, Number(lift[1] || 1) - 1) }, 'st-lift'];
    const set = /^s(\d+)-(reps|pct|load)$/.exec(rest);
    if (set) {
      let left = Number(set[1]) - 1;
      for (const [b, block] of blocks.entries()) {
        for (const [i, line] of block.lines.entries()) {
          if (left < Number(line.sets)) return [{ step: 'series', part: p, block: b, line: i }, `st-${set[2] === 'pct' ? 'pct' : set[2]}`];
          left -= Number(line.sets);
        }
      }
    }
    return [{ step: 'lift', part: p, block: blocks.length - 1 }, 'st-lift'];
  };
  const refusedAt = (field) => {
    const [, number, rest] = /^p(\d+)-(.+)$/.exec(field) ?? [];
    // « Ajouter une partie », where the form says what is wrong with the parts as a whole.
    if (field === 'add-h') return [{ step: 'parts' }, 'st-parts'];
    if (!number) return field === 'date' ? [{ step: 'end' }, 'date'] : [{ step: 'summary' }, 'notes'];
    const p = Number(number) - 1;
    if (state.parts[p] && isForce(state.parts[p])) return forceRefusedAt(p, rest);
    const line = /^mv(\d+)-/.exec(rest);
    if (line && state.parts[p]) {
      // The buy-in is posted before the round.
      const before = buyInOf(state.parts[p]).length;
      const posted = Number(line[1]) - 1;
      const { blocks } = state.parts[p];
      const places = blocks.flatMap((block, b) => block.lines.map((_, i) => ({ step: 'figures', part: p, block: b, line: i })));
      const to = inBlocks(state.parts[p]) ? places[posted] ?? { step: 'round', part: p } : posted < before ? { step: 'figures', part: p, list: 'buyIn', line: posted } : { step: 'figures', part: p, line: posted - before };
      if (rest.endsWith('-int')) return [to, 'st-seconds'];
      // A rest and a movement with sets of its own have their page (#769).
      if (to.step === 'figures' && !inTurn(state.parts[p]) && linesOf(to)[to.line]) {
        const step = pageOf(to);
        if (step !== 'figures') return [{ ...to, step }, step === 'rest' ? 'st-rest' : 'st-set'];
      }
      return [to, rest.includes('-q') && linesOf(to)[to.line]?.load === 'barbell' ? 'st-barbell' : 'st-n'];
    }
    if (rest.startsWith('lr')) return [{ step: 'end' }, `st-p${number}-tiles`];
    if (rest === 'totalreps') return [{ step: 'end' }, `st-p${number}-total`];
    if (rest === 'rounds' || rest === 'reps') return [{ step: 'end' }, `st-p${number}-${state.parts[p] && unitOf(state.parts[p]) === 'reps' ? 'total' : rest === 'reps' ? 'extra' : 'rounds'}`];
    if (rest === 'cap-min') return [{ step: 'time', part: p }, 'st-duration'];
    if (rest === 'time-min' || rest === 'out-finished') return [{ step: 'end' }, `st-p${number}-time`];
    if (rest === 'missing' || rest === 'capreps') return [{ step: 'end' }, `st-p${number}-missing`];
    const block = /^b(\d+)-rounds$/.exec(rest);
    if (block) return [{ step: 'round', part: p, block: Number(block[1]) - 1 }, 'st-rounds'];
    if (rest === 'rest') return [{ step: 'rest', part: p }, 'st-rest'];
    if (rest === 'desc' && isText(state.parts[p])) return [{ step: 'text', part: p }, 'st-text'];
    if (rest === 'desc' && edit && state.parts[p]?.words != null) return [{ step: 'round', part: p }, 'st-words'];
    if (rest === 'len') return [{ step: 'time', part: p }, 'st-every'];
    if (rest === 'times') return [{ step: 'time', part: p }, 'st-times'];
    if (rest === 'dur-min' || rest === 'count') return [{ step: 'time', part: p }, 'st-duration'];
    return [{ step: 'round', part: p }, 'st-round'];
  };
  const ORDER = ['type', 'time', 'rest', 'text', 'buyIn', 'round', 'moves', 'figures', 'sets', 'lift', 'series', 'parts', 'end', 'rpe', 'summary'];

  // Another session was begun and not saved: it is taken up again, or erased by choice (#795). Nothing is kept meanwhile.
  const askFirst = (kept, free) => {
    drafting = false;
    if (edit) take(edit.opened());
    const waiting = section('waiting');
    for (const each of $$(':scope > section[data-step]')) each.hidden = each !== waiting;
    $('h1', waiting).textContent = edit ? state.title : free ? text.textFree : text.textFlow;
    $('[data-eyebrow]', waiting).textContent = free ? text.textFreeStart : text.textNew;
    $('[data-waiting]', waiting).textContent = format($('[data-waiting]', waiting).dataset.waiting, kept.parts.map(titleOf).join(' + '));
    $('[data-take-up]', waiting).addEventListener('click', () => {
      if (edit || kept.address) {
        location.assign(kept.address ?? `${text.stepsAt}${kept.entry === 'renfo' ? '?type=accessory' : ''}`);
        return;
      }
      drafting = true;
      take(kept);
      replace(state.at);
    });
    $('[data-erase]', waiting).addEventListener('click', () => {
      localStorage.removeItem(KEY);
      drafting = true;
      if (free) state.entry = 'renfo';
      replace(edit ? edit.first() : begun());
    });
  };

  const start = () => {
    const refused = $$('[data-refused] li').map((said) => ({ said: said.textContent, field: said.dataset.field }));
    const back = text.steps ? read(text.steps) : null;
    if (back) {
      take(back);
      const places = refused.map(({ said: message, field }) => [...(edit ? edit.placeOf(refusedAt(field)) : refusedAt(field)), message]);
      const key = ([to]) => (to.part ?? 99) * 100 + ORDER.indexOf(to.step);
      places.sort((a, b) => key(a) - key(b));
      const [first] = places;
      replace(first?.[0] ?? { step: edit ? 'edit' : 'summary' });
      for (const [to, id, message] of places) if (JSON.stringify(to) === JSON.stringify(first[0])) fail(id, message);
      return;
    }
    const left = correcting() ? null : read(localStorage.getItem(KEY));
    // A proposal changed on an earlier day is not taken up again (ADR 0056).
    const kept = left?.day && left.day !== todayHere() ? null : left;
    // « Renfo libre » by its address: the copy of the page kept for offline use is the one of « WOD libre ».
    const free = !edit && new URLSearchParams(location.search).get('type') === 'accessory' && section('sets') !== null;
    if (free) for (const link of $$('[data-back]')) link.href = text.freeBack;
    // The copy kept for offline use holds no session to start from: there is only a draft or a waiting entry to show.
    if (address && !text.session && !correcting() && kept?.address !== address) {
      location.replace('/offline');
      return;
    }
    if (kept && !text.sessionId && ((kept.address ?? null) !== address || (free && kept.entry !== 'renfo' && !history.state?.flow))) {
      askFirst(kept, free);
      return;
    }
    if (!kept && edit) {
      take(edit.opened());
      replace(history.state?.flow ?? edit.first(), false);
      return;
    }
    if (!kept) {
      if (free) state.entry = 'renfo';
      replace(begun(), false);
      return;
    }
    take(kept);
    // Reloaded, the page is where it was; opened again, it says that the entry goes on.
    const reloaded = history.state?.flow;
    if (text.sessionId) $('input[name="Version"]').value = state.version;
    replace(reloaded ?? (edit ? edit.first() : state.at), false);
    if (reloaded) return;
    const notice = copyOf('draft');
    $('[data-draft-discard]', notice).addEventListener('click', () => {
      drafting = false;
      localStorage.removeItem(KEY);
      history.replaceState(null, '');
      location.reload();
    });
    form.before(notice);
  };
  const forget = () => {
    drafting = false;
    localStorage.removeItem(KEY);
  };
  const sets = section('sets') && setsPage({ text, $, $$, section, copy, whole, at: () => at, state: () => state, fail, clear, fill, linesOf, isRenfo, numberOf, alike });
  if (text.edit) {
    edit = correctSteps({
      sets,
      form, text, $, $$, section, copy, draw, whole, clock, kgText, go, replace, depth, fail, clear, changed, read, empty, forget, dayOf, drawTiles, address, sayMax, linesOf, shapeOf, scoreFieldsOf, problemOf, checkScore, started,
      inBlocks, isForce, isRenfo, isRest, isText, isForTime, isEmom, inTurn, emomSeconds, warmSaid, isMax, scored, soleStep, soleRounds, titleOf, typeName, scoreOf, said, forceLine, maxOf, loadUnit, buyInOf, linesIn, lineCount, forceSets, newBlock,
      at: () => at,
      drawWay,
      ahead,
      proposing,
      fill,
      put,
      state: () => state,
      kilos: (load) => Number(load.replace(',', '.')),
      drawEnd: () => STEPS.end.show(),
    });
    Object.assign(STEPS, edit.steps);
  }
  window.addEventListener('DOMContentLoaded', start);

  // A planned Renfo goes by its name, in place of its Renfo parts.
  const namesOf = () => {
    const parts = state.parts.filter((each) => !isRest(each));
    const named = text.renfoName && parts.some(isRenfo);
    return [...(named ? [text.renfoName] : []), ...parts.filter((each) => !named || !isRenfo(each)).map((each) => typeName(each.type))];
  };

  return {
    // What the list of the outbox says of the session.
    detail: () => [when($('#date').value), namesOf().join(' + ')].join(' · '),
    snapshot: () => ({ steps: JSON.stringify({ ...state, date: $('#date').value }) }),
    // A session not sent yet, opened from that list: on its summary. It leaves the draft alone.
    restore: (snapshot) => {
      // A correction the long form left in the outbox is shown by that form, which needs the network (ADR 0054).
      if (edit && !snapshot?.steps) {
        location.replace(`${form.getAttribute('action')}?form=full${location.hash}`);
        return;
      }
      drafting = false;
      take(read(snapshot.steps) ?? empty());
      replace({ step: edit ? 'edit' : 'summary' });
    },
    done: () => {
      if (!drafting) return;
      drafting = false;
      localStorage.removeItem(KEY);
    },
  };
})();
