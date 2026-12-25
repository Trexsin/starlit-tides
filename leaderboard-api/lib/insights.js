// =============================================================================
//  Insights - reads the summary and says what stands out, in plain words
// -----------------------------------------------------------------------------
//  Rules and statistics, not an AI model: the same numbers always give the same answer, and
//  every sentence can be checked against a chart. Each rule looks for one thing worth knowing.
//
//  So chance isn't reported as news, a rule only speaks when there are enough runs and the
//  difference is over two standard errors ("early" sign), or three ("strong").
//
//  An insight: { id, tone, title, detail, advice, tab, filter, sure, weight }
//    tone     bad (fix it), watch (keep an eye on it), good, info
//    show     the finding as a picture: { subject, short, picture, share?, pair? }. picture is 'zone:5', 'card:Moonbeam',
//             'danger:Orca', 'device:iPad14,3' or 'icon:boat'; share is 0 to 1; pair is [before, now]
//    tab      where on the page the numbers behind it are; filter: what "Show me" sets
//  Pure functions, no database (unit-tested in test/).
// =============================================================================
import { ZONES, dangerName, loyaltyAt, percent, span, voyageOf } from '../public/portal/names.js';
import { EARLY, QUICK } from './summary-query.js';

export const ENOUGH_RUNS = 20;
const LUCK_OF_MANY = 2.8;   // with this many cards, one of them is always two standard errors out by luck
const TONES = { bad: 300, watch: 200, good: 100, info: 0 };

/** How many standard errors the share a/n is above the share b/m. */
export function shareGap(a, n, b, m) {
  if (!n || !m) return 0;
  const pooled = (a + b) / (n + m), error = Math.sqrt(pooled * (1 - pooled) * (1 / n + 1 / m));
  return error ? (a / n - b / m) / error : 0;
}

/** The same for two counts over equal lengths of time. */
export const countGap = (now, before) => (now + before ? (now - before) / Math.sqrt(now + before) : 0);

const runs = (n) => `${n.toLocaleString('en')} run${n === 1 ? '' : 's'}`;
const sureness = (gap) => (Math.abs(gap) >= 3 ? 'strong' : 'early');
const change = (now, before) => { const by = now / before - 1; return by >= 1 ? `${(by + 1).toFixed(1)} times as many` : `${Math.abs(Math.round(by * 100))}% ${by >= 0 ? 'more' : 'fewer'}`; };
const most = (rows, value) => rows.reduce((best, row) => (best === null || value(row) > value(best) ? row : best), null);

/** @param s  the row from summaryQuery;  @param query  the filters it was asked with */
export function insights(s, query = {}) {
  const t = s.totals, found = [];
  const add = (id, tone, weight, rest) => found.push({ id, tone, advice: '', tab: 'overview', filter: null, sure: 'strong', weight: TONES[tone] + Math.min(99, weight), ...rest });

  if (s.reviews > 0) add('reviews', 'watch', 99, {
    show: { subject: 'A player', short: 'looks suspicious', picture: 'icon:mask' },
    title: `${s.reviews} player${s.reviews === 1 ? ' needs' : 's need'} your decision`, detail: 'The ban bot saw odd numbers but no proof of cheating.',
    advice: 'Look at the signs and ban, clear or trust them.', tab: 'bans',
  });
  if (t.runs < ENOUGH_RUNS) {
    add('too-few', 'info', 90, {
    show: { subject: 'Too few runs', short: 'to tell yet', picture: 'icon:boat' },
      title: 'Too early to say much', detail: `${t.runs ? `Only ${runs(t.runs)}` : 'No runs'} here. Patterns need about ${ENOUGH_RUNS} before they mean anything.`,
      advice: 'Pick a longer time or remove a filter.',
    });
    return found;
  }

  const ended = t.runs - t.sailing;
  growth(s, add);
  firstImpressions(s, add);
  if (!query.zone && !query.sunk && !query.status) voyage(s, add);
  if (!query.sunk) dangers(s, add);
  if (!query.version) versions(s, add);
  machines(s, add, ended);
  cards(s, add);
  happenings(s, add);
  habits(s, add);

  if (t.told < t.runs / 2 && !query.version) add('coverage', 'info', 10, {
    show: { subject: 'Older versions', short: 'tell less', picture: 'icon:boat', share: t.told / t.runs },
    title: `Full stories for ${percent(t.told, t.runs)} of these runs`,
    detail: 'Card strength, damage, frame rates and crashes come from game versions after 0.4.0. Older ones only send how a run ended.', advice: '', tab: 'health',
  });
  return found.sort((a, b) => b.weight - a.weight);
}

function growth({ totals: t, before: b }, add) {
  if (!b || b.runs < ENOUGH_RUNS) return;
  const players = countGap(t.players, b.players), gap = countGap(t.runs, b.runs);
  if (Math.abs(players) >= 2) add('players', players > 0 ? 'good' : 'bad', Math.abs(players) * 12, {
    show: { subject: 'Players', short: players > 0 ? 'more than before' : 'fewer than before', picture: 'icon:person', pair: [b.players, t.players] },
    title: `${change(t.players, b.players)} players than before`, detail: `${t.players} people played, against ${b.players} in the same length of time before.`,
    advice: players > 0 ? 'Note what you did in this time: it worked.' : 'Check whether an update, a store listing or a link changed.', sure: sureness(players), tab: 'players',
  });
  else if (Math.abs(gap) >= 2) add('runs', gap > 0 ? 'good' : 'watch', Math.abs(gap) * 8, {
    show: { subject: 'Runs', short: gap > 0 ? 'more than before' : 'fewer than before', picture: 'icon:boat', pair: [b.runs, t.runs] },
    title: `The same crowd plays ${gap > 0 ? 'more' : 'less'}`, detail: `${change(t.runs, b.runs)} runs than before (${t.runs} against ${b.runs}), from about as many players.`,
    advice: gap > 0 ? '' : 'They may have run out of new things to see.', sure: sureness(gap), tab: 'players',
  });
}

function firstImpressions({ firsts, loyalty, learning }, add) {
  if (firsts.runs >= 10) {
    const share = firsts.quick / firsts.runs;
    if (share >= 0.3) add('first-quick', 'bad', share * 100, {
    show: { subject: 'First runs', short: 'end too soon', picture: 'icon:clock', share },
      title: `${percent(firsts.quick, firsts.runs)} of first runs end within ${QUICK} seconds`, detail: `Half of all first runs are over after ${span(firsts.median)}.`,
      advice: 'Make the opening of Lantern Bay gentler, or teach steering and orbs before the first rock.', filter: { first: '1' }, tab: 'runs', sure: firsts.runs >= 30 ? 'strong' : 'early',
    });
    else if (share <= 0.1 && firsts.runs >= 20) add('first-fine', 'good', 30, {
    show: { subject: 'First runs', short: 'go well', picture: 'icon:clock', share: 1 - share },
      title: 'New players find their feet', detail: `Only ${percent(firsts.quick, firsts.runs)} of first runs end within ${QUICK} seconds. Half last longer than ${span(firsts.median)}.`, tab: 'players',
    });
  }
  const back = loyaltyAt(loyalty, 1);
  if (back.players >= 10) {
    const share = back.stayed / back.players;
    if (share < 0.3) add('one-day', 'bad', (1 - share) * 80, {
    show: { subject: 'New players', short: "don't return", picture: 'icon:person', share },
      title: `Only ${percent(back.stayed, back.players)} of new players come back another day`, detail: `${back.players - back.stayed} of ${back.players} played on one day and never again.`,
      advice: 'Give them a reason to return: a goal left half done, or tomorrow\'s Daily Voyage on the Game Over screen.', tab: 'players', sure: back.players >= 30 ? 'strong' : 'early',
    });
    else if (share >= 0.45) add('loyal', 'good', share * 80, {
    show: { subject: 'New players', short: 'come back', picture: 'icon:person', share },
      title: `${percent(back.stayed, back.players)} of new players come back another day`, detail: `That is ${back.stayed} of ${back.players}. For a free game, over 40% is very good.`, tab: 'players', sure: back.players >= 30 ? 'strong' : 'early',
    });
  }
  const first = learning.find((row) => row.nth === 1), later = learning.filter((row) => row.nth >= 5 && row.nth <= 10 && row.runs >= 5);
  if (first?.runs >= 10 && later.length >= 3 && first.distance > 0) {
    const distance = later.reduce((sum, row) => sum + row.distance * row.runs, 0) / later.reduce((sum, row) => sum + row.runs, 0), better = distance / first.distance;
    if (better >= 1.3) add('learning', 'good', 40, {
    show: { subject: 'Practice', short: 'pays off', picture: 'icon:boat', pair: [first.distance, distance] },
      title: 'Practice pays off', detail: `By their 5th to 10th run, players sail ${better.toFixed(1)} times as far as on their first.`, tab: 'players',
    });
    else if (better < 1.1) add('not-learning', 'watch', 60, {
    show: { subject: 'Practice', short: "doesn't help", picture: 'icon:boat', pair: [first.distance, distance] },
      title: "Players don't get further with practice", detail: `Runs 5 to 10 go about as far as the very first one (${Math.round(distance).toLocaleString('en')} m against ${first.distance.toLocaleString('en')} m).`,
      advice: 'Show what sank them and how to dodge it, or make lasting upgrades easier to reach.', tab: 'players',
    });
  }
}

function voyage({ zones, sunk }, add) {
  const legs = voyageOf(zones).slice(0, ZONES.length).filter((leg) => leg.reached - leg.sailing >= 15).map((leg) => ({ ...leg, tried: leg.reached - leg.sailing }));
  if (legs.length < 2) return;
  const against = (leg, key) => {
    const rest = legs.filter((other) => other !== leg), sum = (k) => rest.reduce((n, other) => n + other[k], 0);
    return shareGap(leg[key], leg.tried, sum(key), sum('tried'));
  };

  const wall = most(legs, (leg) => against(leg, 'sunk')), gap = against(wall, 'sunk');
  if (gap >= 2.5) {
    const here = sunk.filter((row) => row.zone === wall.zone), killer = most(here, (row) => row.runs), all = here.reduce((n, row) => n + row.runs, 0);
    add('wall', 'bad', 40 + gap * 6, {
    show: { subject: wall.name, short: 'is the deadliest', picture: `zone:${wall.zone}`, share: wall.sunk / wall.tried },
      title: `${wall.name} is the wall`, detail: `${percent(wall.sunk, wall.tried)} of the boats that reach it sink there, more than in any other zone.`
        + (killer ? ` ${killer.key === 'The dark' ? 'Running out of light' : killer.key} is behind ${percent(killer.runs, all)} of those.` : ''),
      advice: killer?.key === 'The dark' ? 'Place more orbs there, or slow the light\'s fading.' : killer ? `Give ${killer.key} a clearer warning there, or let it hit less hard.` : '',
      tab: 'voyage', filter: { zone: String(wall.zone) }, sure: sureness(gap),
    });
  }
  const easy = most(legs, (leg) => -against(leg, 'sunk'));
  if (against(easy, 'sunk') <= -3 && easy.sunk / easy.tried < 0.12) add('easy', 'info', 45, {
    show: { subject: easy.name, short: 'is easy', picture: `zone:${easy.zone}`, share: easy.sunk / easy.tried },
    title: `${easy.name} barely tests anyone`, detail: `Only ${percent(easy.sunk, easy.tried)} of the boats that reach it sink there.`,
    advice: 'Fine for a breather. If it should be exciting, it has room for more.', tab: 'voyage', filter: { zone: String(easy.zone) },
  });
  const dull = most(legs, (leg) => against(leg, 'left')), leaving = against(dull, 'left');
  if (leaving >= 2.5 && dull.left >= 5) add('leaving', 'watch', leaving * 10, {
    show: { subject: dull.name, short: 'makes players quit', picture: `zone:${dull.zone}`, share: dull.left / dull.tried },
    title: `Players walk away in ${dull.name}`, detail: `${percent(dull.left, dull.tried)} of the runs that reach it are left there on purpose, more than anywhere else.`,
    advice: 'Check its pace: it may drag, or feel unfair.', tab: 'voyage', filter: { zone: String(dull.zone), status: 'left' }, sure: sureness(leaving),
  });
}

function dangers({ sunk, sunk_before: before, totals: t, before: past }, add) {
  const now = new Map();
  for (const row of sunk) now.set(row.key, (now.get(row.key) ?? 0) + row.runs);
  const rows = [...now].map(([key, n]) => ({ key, runs: n })), top = most(rows, (row) => row.runs);
  if (!top || top.runs < 10) return;
  const share = top.runs / t.sunk;
  if (top.key === 'The dark' && share >= 0.25) add('dark', 'watch', share * 90, {
    show: { subject: 'Darkness', short: 'sinks the most', picture: 'danger:The dark', share },
    title: 'Darkness sinks more boats than any creature', detail: `${percent(top.runs, t.sunk)} of sunk boats simply ran out of light.`,
    advice: 'If creatures should be the danger, let orbs give more light or fade it more slowly.', tab: 'voyage', filter: { sunk: top.key },
  });
  else if (top.key !== 'The dark' && share >= 0.25) add('killer', 'watch', share * 90, {
    show: { subject: top.key, short: 'sinks the most', picture: `danger:${top.key}`, share },
    title: `${top.key} sinks ${share >= 0.45 ? 'nearly half of all boats' : share >= 0.3 ? 'about 1 boat in 3' : '1 boat in 4'}`, detail: `${top.runs} of ${t.sunk} sinkings, more than any other danger.`,
    advice: 'Check that players can see it coming.', tab: 'voyage', filter: { sunk: top.key },
  });
  if (!past || past.sunk < ENOUGH_RUNS) return;
  const was = (key) => before.find((row) => row.key === key)?.runs ?? 0;
  const riser = most(rows.filter((row) => row.runs >= 8), (row) => shareGap(row.runs, t.sunk, was(row.key), past.sunk));
  const gap = riser ? shareGap(riser.runs, t.sunk, was(riser.key), past.sunk) : 0;
  if (gap >= 2.5) add('riser', 'watch', gap * 14, {
    show: { subject: riser.key === 'The dark' ? 'Darkness' : riser.key, short: 'sinks more now', picture: `danger:${riser.key}`, pair: [was(riser.key) / past.sunk, riser.runs / t.sunk] },
    title: `${dangerName(riser.key)}: more often than before`, detail: `Behind ${percent(riser.runs, t.sunk)} of sinkings now, ${percent(was(riser.key), past.sunk)} before.`,
    advice: 'Did a recent update change it?', tab: 'voyage', filter: { sunk: riser.key }, sure: sureness(gap),
  });
}

function versions({ versions: all }, add) {
  const [now, last] = all.filter((v) => v.key !== 'unknown' && v.runs >= ENOUGH_RUNS).sort((a, b) => b.key.localeCompare(a.key, 'en', { numeric: true }));
  if (!last) return;
  const gap = shareGap(now.early, now.runs, last.early, last.runs), filter = { version: now.key };
  if (Math.abs(gap) >= 2) add('version', gap > 0 ? 'bad' : 'good', Math.abs(gap) * 15, {
    show: { subject: `Version ${now.key}`, short: gap > 0 ? 'starts harder' : 'starts kinder', picture: 'icon:boat', pair: [last.early / last.runs, now.early / now.runs] },
    title: `Version ${now.key} is ${gap > 0 ? 'harder' : 'kinder'} at the start`,
    detail: `${percent(now.early, now.runs)} of its runs sink within ${EARLY / 60} minutes, against ${percent(last.early, last.runs)} in ${last.key}. A typical run lasts ${span(now.median)}, was ${span(last.median)}.`,
    advice: gap > 0 ? 'If that wasn\'t the plan, look at what changed in the first zones.' : '', tab: 'health', filter, sure: sureness(gap),
  });
  const crashes = shareGap(now.crashed, now.told, last.crashed, last.told);
  if (crashes >= 2 && now.crashed >= 3) add('version-crash', 'bad', 95, {
    show: { subject: `Version ${now.key}`, short: 'crashes more', picture: 'icon:crash', share: now.crashed / now.told },
    title: `Version ${now.key} closes by itself more often`, detail: `${percent(now.crashed, now.told)} of its runs ended in a crash, ${percent(last.crashed, last.told)} in ${last.key}.`,
    advice: 'Look for what is new in it before releasing it further.', tab: 'health', filter: { ...filter, left: 'crash' }, sure: sureness(crashes),
  });
}

function machines({ devices, platforms, totals: t }, add, ended) {
  const slow = most(devices.filter((d) => d.timed >= 5 && d.fps_low < 40), (d) => d.runs);
  if (slow) add('slow', 'bad', 50 + (40 - slow.fps_low), {
    show: { subject: slow.key, short: 'stutters', picture: `device:${slow.key}` },
    title: `The game stutters on ${slow.key}`, detail: `It drops to ${slow.fps_low} frames a second there (${slow.fps} on average) in a typical run. ${slow.players} player${slow.players === 1 ? '' : 's'}, ${runs(slow.runs)}.`,
    advice: 'Start this device on lower graphics.', tab: 'health', filter: { device: slow.key }, sure: slow.timed >= 15 ? 'strong' : 'early',
  });
  else if (platforms.some((p) => p.timed >= 20) && platforms.filter((p) => p.timed >= 5).every((p) => p.fps_low >= 50)) add('smooth', 'good', 20, {
    show: { subject: 'Every device', short: 'runs smoothly', picture: 'icon:phone' },
    title: 'The game runs smoothly everywhere', detail: 'On every kind of device, a typical run stays over 50 frames a second.', tab: 'health',
  });
  const sum = (key) => devices.reduce((n, d) => n + d[key], 0);
  const breaks = devices.filter((d) => d.crashed >= 3), worst = most(breaks, (d) => shareGap(d.crashed, d.told, sum('crashed') - d.crashed, sum('told') - d.told));
  const gap = worst ? shareGap(worst.crashed, worst.told, sum('crashed') - worst.crashed, sum('told') - worst.told) : 0;
  if (gap >= 2) add('crashes', 'bad', 70 + gap * 5, {
    show: { subject: worst.key, short: 'crashes', picture: `device:${worst.key}`, share: worst.crashed / worst.told },
    title: `Crashes gather on ${worst.key}`, detail: `${worst.crashed} of its ${worst.told} runs ended with the game closing by itself.`,
    advice: 'Test on this device first.', tab: 'health', filter: { device: worst.key, left: 'crash' }, sure: sureness(gap),
  });
  else if (t.told >= 50 && t.crashed / t.told > 0.02) add('crashes', 'bad', 60, {
    show: { subject: 'The game', short: 'crashes', picture: 'icon:crash', share: t.crashed / t.told },
    title: `${percent(t.crashed, t.told)} of runs end in a crash`, detail: `${t.crashed} of ${t.told}, spread over many devices.`, advice: 'Under 1% is a good target.', tab: 'health', filter: { left: 'crash' },
  });
  if (ended >= 30 && t.lost / ended > 0.15) add('lost', 'watch', 35, {
    show: { subject: 'Runs', short: 'vanish without an end', picture: 'icon:sunk', share: t.lost / ended },
    title: `${percent(t.lost, ended)} of runs never sent an ending`, detail: 'The game was closed, crashed or lost its connection, and has not been opened since.',
    advice: 'Many of these are players who quit for good: see where they were.', tab: 'runs', filter: { status: 'lost' },
  });
}

function cards({ cards: all }, add) {
  const judged = all.filter((c) => c.picks >= 15).map((c) => ({ ...c, gap: c.spread ? (c.lift - 1) / (c.spread / Math.sqrt(c.picks)) : 0 }));
  const strong = most(judged, (c) => c.gap), weak = most(judged, (c) => -c.gap);
  if (strong?.gap >= LUCK_OF_MANY && strong.lift >= 1.15) add('card-strong', 'watch', strong.gap * 9, {
    show: { subject: strong.key, short: 'too strong?', picture: `card:${strong.key}`, pair: [1, strong.lift] },
    title: `${strong.key} may be too strong`, detail: `Boats that take it stay afloat ${Math.round((strong.lift - 1) * 100)}% longer than boats that take another card at the same point (${strong.picks} picks).`,
    advice: 'Fine for a rare card. For a common one, it makes the others feel pointless.', tab: 'cards', filter: null, sure: sureness(strong.gap),
  });
  if (weak?.gap <= -LUCK_OF_MANY && weak.lift <= 0.87) add('card-weak', 'watch', -weak.gap * 9, {
    show: { subject: weak.key, short: 'too weak?', picture: `card:${weak.key}`, pair: [1, weak.lift] },
    title: `${weak.key} doesn't pull its weight`, detail: `Boats that take it sink ${Math.round((1 - weak.lift) * 100)}% sooner than boats that take another card at the same point (${weak.picks} picks).`,
    advice: 'Make it stronger, or make clearer when it is worth taking.', tab: 'cards', filter: null, sure: sureness(weak.gap),
  });
}

function happenings({ happenings: all }, add) {
  const tasks = all.filter((h) => h.type === 'task' && h.met >= 15), hard = most(tasks, (h) => -h.done / h.met);
  if (hard && hard.done / hard.met < 0.25) add('task-hard', 'watch', 40, {
    show: { subject: hard.key, short: 'is too hard', picture: `danger:${hard.key}`, share: hard.done / hard.met },
    title: `Hardly anyone manages ${hard.key}`, detail: `${hard.done} of ${hard.met} tries succeeded.`, advice: 'Give more time or ask for less.', tab: 'cards',
  });
  const boss = most(all.filter((h) => h.type === 'boss' && h.met >= 15), (h) => -h.done / h.met);
  if (boss && boss.done / boss.met < 0.35) add('boss-hard', 'watch', 45, {
    show: { subject: boss.key, short: 'stops most boats', picture: `danger:${boss.key}`, share: 1 - boss.done / boss.met },
    title: `${boss.key} stops most boats`, detail: `Calmed in ${boss.done} of ${boss.met} meetings.`, advice: 'Good for a last guardian, harsh for an early one.', tab: 'cards',
  });
}

const DAYS = ['Mondays', 'Tuesdays', 'Wednesdays', 'Thursdays', 'Fridays', 'Saturdays', 'Sundays'];

function habits({ hours, totals: t }, add) {
  if (t.runs < 60) return;
  const at = (day, hour) => hours.find((row) => row.day === day && row.hour === hour)?.runs ?? 0;
  const windows = [];   // three hours in a row on one day of the week
  for (let day = 1; day <= 7; day++) for (let hour = 0; hour <= 21; hour++) windows.push({ day, hour, runs: at(day, hour) + at(day, hour + 1) + at(day, hour + 2) });
  const peak = most(windows, (w) => w.runs), usual = (t.runs * 3) / 168;
  if (peak.runs >= 8 && peak.runs >= usual * 3) add('peak', 'info', 40, {
    show: { subject: DAYS[peak.day - 1], short: `${peak.hour}–${peak.hour + 3} h, rush hour`, picture: peak.hour >= 6 && peak.hour < 18 ? 'icon:sun' : 'icon:moon' },
    title: `Busiest time: ${DAYS[peak.day - 1]}, ${String(peak.hour).padStart(2, '0')}:00 to ${String(peak.hour + 3).padStart(2, '0')}:00`,
    detail: `${(peak.runs / usual).toFixed(1)} times as many runs as in an average three hours, on your clock.`, advice: 'Release updates and news a little before it.', tab: 'players',
  });
}
