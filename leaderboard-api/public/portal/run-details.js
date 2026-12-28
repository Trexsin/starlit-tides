// One run: a picture of where it ended, its light from start to end with everything that happened on the way, and all its numbers.
import { hideTip, tip } from './charts.js';
import { clock, el, number, svg, when } from './format.js';
import { boatPicture, cardPicture, icon, kindOf, zonePicture } from './icons.js';
import { zoneName } from './names.js';
import { journey } from './pictures.js';

export const ENDINGS = { sunk: 'Sunk', left: 'Left early', sailing: 'Sailing now', lost: 'No ending received' };
const LEFT = { menu: 'Went back to the menu', quit: 'Closed the game', away: 'Closed in the background', crash: 'The game crashed' };
export const FLAGS = { practice: 'Testing shortcuts used', changed: 'Game was tampered with', implausible: 'Numbers break the rules' };

export function ending(run) {
  if (run.status === 'sunk' && run.sunk_by) return run.sunk_by === 'The dark' ? 'Ran out of light' : `Sunk by ${run.sunk_by}`;
  if (run.status === 'left' && LEFT[run.left_by]) return LEFT[run.left_by];
  return ENDINGS[run.status] ?? run.status;
}

function voyage(run) {
  const kind = run.daily ? `Daily ${String(run.daily).replace(/(\d{4})(\d\d)(\d\d)/, '$1-$2-$3')}` : 'Open sea';
  return run.pact ? `${kind}, pact ${run.pact}` : kind;
}

// ---------------------------------------------------------------- the light, second by second

const SAYS = {
  hit: (what, n) => `${what} hit, ${n}% of the light lost`, card: (what, n) => (n > 1 ? `${what}, now rank ${n}` : `Took ${what}`), drop: (what) => `Gave up ${what}`, zone: (what) => `Reached ${what}`,
  event: (what) => `${what} began`, event_end: (what) => `${what} was over`, task: (what) => `Took on ${what}`, task_won: (what) => `Won ${what}`, task_lost: (what) => `Failed ${what}`, boss: (what) => `Met ${what}`, calmed: (what) => `Calmed ${what}`,
};
const markOf = (kind) => (kind === 'hit' ? 'hit' : kind === 'card' ? 'card' : ['event', 'task', 'boss', 'calmed', 'task_won', 'task_lost'].includes(kind) ? 'happening' : null);

function timeline(run) {
  const { log = [], light = [], every = 5 } = run.story ?? {};
  if (light.length < 2) return null;
  const W = 760, H = 226, left = 6, right = 10, top = 14, base = 148, w = W - left - right, end = Math.max(run.duration, 1);
  const X = (t) => left + (Math.min(t, end) / end) * w, most = Math.max(100, ...light), Y = (v) => base - (v / most) * (base - top);
  const points = light.map((v, i) => [i * every, v]).filter(([t]) => t <= end);
  if (run.status === 'sunk') points.push([end, 0]);
  const path = points.map(([t, v], i) => `${i ? 'L' : 'M'}${X(t).toFixed(1)},${Y(v).toFixed(1)}`).join('');
  const zones = log.filter((l) => l[1] === 'zone').map((l, i, all) => ({ from: l[0], to: all[i + 1]?.[0] ?? end, name: l[2] }));
  const rows = { hit: 163, card: 188, happening: 213 }, last = {};
  return el('div', { className: 'timeline' }, el('div', { className: 'scroll' }, svg('svg', { viewBox: `0 0 ${W} ${H + 4}`, class: 'story', role: 'img', 'aria-label': 'The light over the run. The list below says what happened when.' },
      zones.map((z, i) => [svg('rect', { x: X(z.from), y: 6, width: Math.max(0, X(z.to) - X(z.from)), height: base - 6, class: i % 2 ? 'band odd' : 'band' }), null]),
      svg('line', { x1: left, x2: W - right, y1: base, y2: base, class: 'base' }),
      svg('path', { d: `${path}L${X(points.at(-1)[0])},${base}L${left},${base}Z`, class: 'glow' }), svg('path', { d: path, class: 'stroke lantern' }),
      log.filter((l) => markOf(l[1])).map(([at, kind, what, n]) => {
        const mark = markOf(kind), x = X(at), y = rows[mark], roomy = !(x - last[mark] < 17), size = mark === 'card' ? 24 : 17;
        if (roomy) last[mark] = x;   // (where it gets crowded, the rest are dots)
        const inside = !roomy ? svg('circle', { cx: x, cy: y, r: 2.5, class: `event ${mark}` })
          : mark === 'card' ? svg('image', { href: cardPicture(what), x: x - 12, y: y - 8, width: size, height: 16, preserveAspectRatio: 'xMidYMid slice' }) : icon(kindOf(what), `event ${mark}`);
        if (roomy && mark !== 'card') for (const [key, value] of Object.entries({ x: x - size / 2, y: y - size / 2, width: size, height: size })) inside.setAttribute(key, value);
        const dot = svg('g', {}, svg('rect', { x: x - 8, y: y - 11, width: 16, height: 22, fill: 'transparent' }), inside);
        for (const [type, act] of Object.entries(tip(clock(at), [[SAYS[kind](what, n), '']]))) dot.addEventListener(type, act);
        return dot;
      }))));
}

function happened(run) {
  const log = run.story?.log ?? [];
  if (!log.length) return null;
  return el('details', { className: 'happened' }, el('summary', { textContent: `Everything that happened (${log.length})` }), el('ol', {}, log.map(([at, kind, what, n]) => el('li', { className: kind === 'zone' ? 'milestone' : '' }, el('time', { textContent: clock(at) }), SAYS[kind]?.(what, n) ?? what)),
    log.length >= 150 ? el('li', { textContent: 'A long run: what came after this was not noted.' }) : null,
    el('li', { className: 'milestone' }, el('time', { textContent: clock(run.duration) }), ending(run))));
}

/** The body of the window about a run. */
export function runDetails(run, actions) {
  hideTip();
  const facts = (...pairs) => el('dl', {}, pairs.filter(([, value]) => value !== null && value !== undefined && value !== '').map(([label, value, full]) =>
    el('div', { className: full ? 'full' : '' }, el('dt', { textContent: label }), el('dd', { textContent: value }))));
  const maybe = (n) => (n === null || n === undefined ? null : number(n)), story = run.story ?? {};
  const end = run.left_by === 'crash' ? 'crash' : run.status === 'sunk' ? kindOf(run.sunk_by || 'The dark') : run.status === 'left' ? 'leave' : run.status === 'sailing' ? 'boat' : 'help';
  const cards = (run.cards || '').split(', ').filter(Boolean).map((c) => { const [, name, rank = 1] = /^(.*?)(?: (\d+))?$/.exec(c); return { name, rank: Number(rank) }; });
  return [
    el('div', { className: 'scene', style: { 'background-image': `url(${zonePicture(run.zone)})` } }, el('i', { className: 'vessel', style: { 'background-image': `url(${boatPicture(run.boat ?? '')})` }, title: run.boat || '' }),
      el('div', { className: 'told' }, el('b', { textContent: zoneName(run.zone) }), el('span', {}, icon(end), ending(run))), el('div', { className: 'told right' }, el('b', { textContent: number(run.score) }), el('span', {}, icon('clock'), clock(run.duration)))),
    timeline(run) ?? el('div', { className: 'plain-way' }, journey(run.zone, end)),
    cards.length ? el('div', { className: 'hand' }, cards.map((c) => el('span', { title: c.rank > 1 ? `${c.name}, rank ${c.rank}` : c.name, style: { 'background-image': `url("${cardPicture(c.name)}")` } }, el('i', {}, Array.from({ length: Math.min(5, c.rank) }, () => el('b')))))) : null,
    happened(run),
    el('details', {}, el('summary', { textContent: 'All numbers' }), facts(['Started', when(run.started_at)], ['Player\'s run', `No. ${run.nth}`], ['Voyage', voyage(run)], ['Distance', `${number(run.distance)} m`],
      ['Orbs', number(run.orbs)], ['Best combo', maybe(run.best_combo)], ['Near misses', maybe(run.near_misses)], ['Guardians calmed', maybe(run.bosses)], ['Level', maybe(run.level)], ['Pearls earned', maybe(run.pearls)],
      ['Dashes', maybe(story.dashes)], ['Hits blocked', maybe(story.blocked)], ['Boat', run.boat], ['Cards', run.cards, true], ['Abilities used', story.abilities?.map(([name, n]) => `${name} ${n}×`).join(', '), true])),
    el('details', {}, el('summary', { textContent: 'Device and report' }), facts(
      ['Device', run.platform], ['Model', run.device], ['System', run.os], ['Graphics chip', story.gpu], ['Screen', story.screen], ['Steering', story.input], ['Language', story.language],
      ['Frames a second', story.fps ? `${story.fps}, ${story.low} at its slowest` : null], ['Graphics setting', story.input ? ['Low', 'Medium', 'High'][story.quality] : null], ['Heat', story.heat ? ['', 'Warm', 'Hot', 'Critical'][story.heat] : null],
      ['Game version', run.version], ['Last report', when(run.updated_at)], ['Leaderboard', run.posted ? 'Posted' : 'Not posted'], ['Start time', run.verified ? "Server's clock" : "Player's own clock"],
      ['Flag', FLAGS[run.flag] ?? run.flag, true], ['Run ID', run.id, true], ['Player ID', run.player, true])),
    el('div', { className: 'actions' }, actions),
  ];
}
