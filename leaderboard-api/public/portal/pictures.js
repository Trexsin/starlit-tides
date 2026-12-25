// The big pictures: the sea with every boat that sank in it, bubbles, strips, rings, the card table
// and the devices. Words and numbers only appear on hover (tip) or in a panel's table.
import { sized, tip } from './charts.js';
import { compact, el, number, svg } from './format.js';
import { deviceOf, icon, kindOf, zonePicture } from './icons.js';
import { percent } from './names.js';

const say = (label, rows) => `${label}: ${rows.map((r) => r.slice(0, 2).join(' ')).join(', ')}`;

/** A button when it does something, otherwise just focusable, with its numbers on hover. */
function mark(className, label, rows, onClick, props = {}, ...children) {
  return el(onClick ? 'button' : 'div', { className, tabIndex: 0, ariaLabel: say(label, rows), ...props, on: { ...tip(label, rows), ...(onClick ? { click: onClick } : {}) } }, ...children);
}

/** A picture by its short name: 'zone:5', 'card:...', 'danger:Orca', 'icon:moon'. */
export function face(name, cardPicture, problem = '') {
  const [kind, ...rest] = name.split(':'), what = rest.join(':');
  if (kind === 'zone') return el('span', { className: 'face photo', style: { 'background-image': `url(${zonePicture(Number(what))})` } });
  if (kind === 'card') return el('span', { className: 'face photo', style: { 'background-image': `url("${cardPicture(what)}")` } });
  if (kind === 'device') return el('span', { className: 'face' }, drawDevice(deviceOf(what), problem === 'stutters' ? 'bad' : 'smooth', problem === 'crashes'));
  return el('span', { className: 'face' }, kind === 'icon' && problem === 'pair' ? null : icon(kind === 'danger' ? kindOf(what) : what));
}

// ---------------------------------------------------------------- the sea

/**
 * Seven zones side by side. The golden trail is the boats still sailing, thinner with every zone. Each
 * sunk boat is a light on the seabed below the zone it sank in, so the deadliest zone has the highest heap.
 */
export function sea(legs, { chosen, worst, pick }) {
  const zones = legs.slice(0, 7), DEEP = 268, FLOOR = DEEP - 34, start = Math.max(1, zones[0].reached), most = Math.max(1, ...zones.map((z) => z.sunk));
  const deep = sized('deep', (width) => {
    const w = width / 7, R = w < 130 ? 3 : 3.8, GAP = R * 2 + 1.4, fits = Math.floor((w * 0.86) / GAP) * 13, each = Math.max(1, Math.ceil(most / fits));
    const thick = (n) => (n ? Math.max(1.5, (n / start) * 22) : 0), top = 26;
    // The trail: as thick at the middle of a zone as the share of boats that got there.
    const at = [[0, thick(start)], ...zones.map((z, i) => [(i + 0.5) * w, thick(z.reached)]), [width, thick(legs[7].reached)]];
    const edge = (side) => at.map(([x, t], i) => { const y = top + side * t / 2; if (!i) return `${x},${y}`; const mid = (at[i - 1][0] + x) / 2, was = top + side * at[i - 1][1] / 2; return `C${mid},${was} ${mid},${y} ${x},${y}`; });
    const back = [...at].reverse().map(([x, t], i, all) => { const y = top + t / 2; if (!i) return `L${x},${y}`; const mid = (all[i - 1][0] + x) / 2, was = top + all[i - 1][1] / 2; return `C${mid},${was} ${mid},${y} ${x},${y}`; });
    const trail = `M${edge(-1).join('')}${back.join('')}Z`;

    const heaps = zones.map((zone, i) => {
      const count = Math.ceil(zone.sunk / each), middle = (i + 0.5) * w, spots = [], across = Math.floor((w * 0.86) / GAP / 2);
      for (let row = 0; row < 24; row++) for (let c = -across; c <= across; c++) { const x = (c + (row % 2) / 2) * GAP, y = row * GAP * 0.87; if (Math.abs(x) < w * 0.45) spots.push([x, y, y + (x * x) / (w * 0.62)]); }
      spots.sort((a, b) => a[2] - b[2]);
      const lights = spots.slice(0, count), peak = Math.max(0, ...lights.map((s) => s[1])), group = svg('g', { class: zone.zone === worst ? 'heap worst' : 'heap' },
        lights.map(([x, y], n) => svg('circle', { cx: (middle + x).toFixed(1), cy: (FLOOR - R - y).toFixed(1), r: R, opacity: (0.62 + ((n * 37) % 38) / 100).toFixed(2) })));
      group.style.animationDelay = i * 90 + 'ms';
      return [group, zone.killer ? { x: middle, y: Math.max(top + 24, FLOOR - peak - R * 2 - 54), kind: kindOf(zone.killer), worst: zone.zone === worst } : null];
    });
    const drawn = svg('svg', { width, height: DEEP, 'aria-hidden': 'true' },
      svg('defs', {}, svg('filter', { id: 'glow', x: '-5%', y: '-150%', width: '110%', height: '400%' }, svg('feGaussianBlur', { stdDeviation: 9 }))),
      svg('path', { d: trail, class: 'trail blur', filter: 'url(#glow)' }), svg('path', { d: trail, class: 'trail' }), heaps.map(([group]) => group));
    const hunters = heaps.map(([, h]) => h && el('span', { className: h.worst ? 'hunter worst' : 'hunter', style: { left: h.x + 'px', top: h.y + 'px' } }, icon(h.kind)));
    const afloat = zones.map((z, i) => z.sailing ? el('span', { className: 'afloat', style: { left: (i + 0.5) * w + 'px' } }, icon('boat')) : null);
    return [drawn, ...hunters, ...afloat].filter(Boolean);
  });

  return el('div', { className: 'sea-scroll' }, el('div', { className: 'sea' }, el('div', { className: 'sky' }), deep, el('div', { className: 'zones' }, zones.map((z) => {
    const tried = z.reached - z.sailing;
    return mark(['zone', z.reached ? '' : 'unseen', z.zone === worst ? 'worst' : ''].join(' '), z.name, [[number(z.reached), 'boats got here'], [number(z.sunk), `sank (${percent(z.sunk, tried)})`], ...(z.killer ? [[z.killer, 'sinks the most']] : []), ...(z.left ? [[number(z.left), 'left on purpose']] : []),
      ...(z.sailing ? [[number(z.sailing), 'here right now']] : [])], () => pick(z.zone), { ariaPressed: String(chosen === String(z.zone)) }, el('b', { textContent: z.name }));
  }))));
}

// ---------------------------------------------------------------- the tide: runs over time

/** list: [{ label, runs, fresh, tip, onClick }]. The gold crest is all runs, the green water first runs. */
export function tide(list) {
  const top = Math.max(1, ...list.map((d) => d.runs)) * 1.08;
  const water = sized('water', (width) => {
    const H = 170, w = width / list.length, X = (i) => (i + 0.5) * w, Y = (n) => H - (n / top) * (H - 14);
    const curve = (key) => { const at = [[0, list[0][key]], ...list.map((d, i) => [X(i), d[key]]), [width, list.at(-1)[key]]]; return at.map(([x, n], i) => { if (!i) return `M${x},${Y(n)}`; const mid = (at[i - 1][0] + x) / 2; return `C${mid},${Y(at[i - 1][1])} ${mid},${Y(n)} ${x},${Y(n)}`; }).join(''); };
    return svg('svg', { width, height: H, 'aria-hidden': 'true' }, svg('defs', {}, svg('linearGradient', { id: 'tide', x1: 0, x2: 0, y1: 0, y2: 1 }, svg('stop', { offset: 0, class: 'tide-top' }), svg('stop', { offset: 1, class: 'tide-low' }))),
      svg('path', { d: `${curve('runs')}V${H}H0Z`, fill: 'url(#tide)' }), svg('path', { d: `${curve('fresh')}V${H}H0Z`, class: 'fresh' }), svg('path', { d: curve('runs'), class: 'crest' }));
  });
  return el('div', { className: 'tide' }, water, el('div', { className: 'days' }, list.map((d) => mark('day', d.label, d.tip, d.onClick))),
    el('p', { className: 'ends' }, el('span', { textContent: list[0].label }), el('span', { textContent: list.at(-1).label })));
}

// ---------------------------------------------------------------- bubbles: the bigger, the more

/** rows: [{ label, value, kind? (icon), image?, text?, tip, onClick?, chosen? }], biggest first */
export function bubbles(rows, { height = 300, className = '' } = {}) {
  return sized(`bubbles ${className}`, (width) => {
    const most = Math.max(...rows.map((r) => r.value)), placed = [];
    for (const row of rows) {
      const r = Math.max(0.2, Math.sqrt(row.value / most)), stretch = Math.max(1, (width / height) * 0.8);
      for (let t = 0; ; t += 0.12) {   // outwards in a spiral until there is room
        const x = Math.cos(t) * t * 0.05 * stretch, y = Math.sin(t) * t * 0.05;
        if (placed.every((p) => Math.hypot(p.x - x, p.y - y) >= p.r + r + 0.06)) { placed.push({ row, r, x, y }); break; }
      }
    }
    const box = (low, high) => [Math.min(...placed.map(low)), Math.max(...placed.map(high))], [x0, x1] = box((p) => p.x - p.r, (p) => p.x + p.r), [y0, y1] = box((p) => p.y - p.r, (p) => p.y + p.r);
    const scale = Math.min(width / (x1 - x0), height / (y1 - y0), 92), high = (y1 - y0) * scale, left = (width - (x1 - x0) * scale) / 2;
    return el('div', { className: 'pool', style: { height: high + 'px' } }, placed.map(({ row, r, x, y }) => {
      const size = r * scale * 2;
      return mark(`bubble${row.image ? ' pictured' : ''}${row.tone ? ' ' + row.tone : ''}`, row.label, row.tip, row.onClick, { ariaPressed: row.onClick ? String(Boolean(row.chosen)) : null,
        style: { width: size + 'px', height: size + 'px', left: left + (x - x0 - r) * scale + 'px', top: (y - y0 - r) * scale + 'px', 'font-size': Math.max(11, Math.min(15, size / 8)) + 'px', '--icon': size * (size > 74 ? 0.36 : 0.56) + 'px', ...(row.image ? { 'background-image': `url("${row.image}")` } : {}) } },
      row.kind ? icon(row.kind) : null, size > 74 || (row.text && size > 34) ? el('span', { textContent: row.text ?? row.label }) : null);
    }));
  });
}

// ---------------------------------------------------------------- a strip: shares of one whole

/** rows: [{ label, value, image?, kind?, tip, onClick?, chosen? }]. Each is as wide as its share. */
export function strip(rows) {
  const all = rows.reduce((n, r) => n + r.value, 0) || 1;
  return el('div', { className: 'strip' }, rows.map((r) => mark(r.image ? 'share pictured' : 'share', r.label, r.tip, r.onClick, { ariaPressed: r.onClick ? String(Boolean(r.chosen)) : null, style: { 'flex-grow': r.value / all, ...(r.image ? { 'background-image': `url("${r.image}")` } : {}) } },
    r.kind ? icon(r.kind) : null, el('span', { textContent: r.label }))));
}

// ---------------------------------------------------------------- rings: how often it works out

/** rows: [{ label, share, kind, tip }] */
export function rings(rows) {
  const R = 40, round = 2 * Math.PI * R;
  return el('div', { className: 'rings' }, rows.map((r) => mark(`ring ${r.share < 0.3 ? 'low' : ''}`, r.label, r.tip, r.onClick, {},
    el('span', { className: 'dial' }, svg('svg', { viewBox: '0 0 96 96', 'aria-hidden': 'true' }, svg('circle', { cx: 48, cy: 48, r: R, class: 'rail' }), svg('circle', { cx: 48, cy: 48, r: R, class: 'done', 'stroke-dasharray': `${r.share * round} ${round}`, transform: 'rotate(-90 48 48)' })), icon(r.kind)),
    el('span', { textContent: r.label }))));
}

// ---------------------------------------------------------------- ten little figures

/** Ten boats or people, as many of them lit as the share. A share above nothing lights at least one. */
export function ten(share, kind, tone = '') {
  const lit = share > 0 ? Math.max(1, Math.round(share * 10)) : 0;
  return el('span', { className: `ten ${tone}`, role: 'img', ariaLabel: `${Math.round(share * 100)}%` }, Array.from({ length: 10 }, (_, i) => icon(kind, i < lit ? 'lit' : '')));
}

/** The same figure twice: its size before and now. */
export function pair([before, now], kind, tone = '') {
  const most = Math.max(before, now) || 1, one = (n, className) => el('span', { className, style: { '--size': Math.max(0.22, Math.sqrt(n / most)) } }, icon(kind));
  return el('span', { className: `pair ${tone}`, ariaHidden: 'true' }, one(before, 'was'), el('i', { textContent: '→' }), one(now, 'now'));
}

// ---------------------------------------------------------------- a grid of lights

/** rows, cols: [{ name, kind?, image?, text? }], cell(r, c) -> { value, tip: [title, rows], onClick? } */
export function lights(rows, cols, cell, label, className = '') {
  const all = rows.map((_, r) => cols.map((__, c) => cell(r, c))), most = Math.max(1, ...all.flat().map((c) => c.value));
  const head = (h, side) => el('span', { className: `head ${side}`, title: h.name }, h.kind ? icon(h.kind) : h.image ? el('i', { className: 'thumb', style: { 'background-image': `url(${h.image})` } }) : h.text ?? '');
  return el('div', { className: 'lights-scroll' }, el('div', { className: `lights ${className}`, role: 'group', ariaLabel: label, style: { '--cols': cols.length } },
    el('span'), cols.map((c) => head(c, 'over')), rows.map((row, r) => [head(row, 'beside'), ...all[r].map((c) => c.value
      ? mark('light', c.tip[0], c.tip[1], c.onClick, { style: { '--size': Math.sqrt(c.value / most).toFixed(3) } }, el('i')) : el('span', { className: 'light none' }))])));
}

// ---------------------------------------------------------------- the race: how far each go gets

/** rows: [{ text, value, tip: [title, rows] }] */
export function race(rows) {
  const most = Math.max(1, ...rows.map((r) => r.value));
  return el('div', { className: 'race' }, rows.map((r) => mark('lane', r.tip[0], r.tip[1], null, {}, el('span', { className: 'nth', textContent: r.text }), el('span', { className: 'way' }, el('i', { style: { width: (r.value / most) * 100 + '%' } }, icon('boat'))))));
}

/** rows: [{ text, share, tip }], each ten people of whom some are still there */
export function crowd(rows, kind) {
  return el('div', { className: 'crowd' }, rows.map((r) => mark('group', r.tip[0], r.tip[1], null, {}, el('span', { className: 'nth', textContent: r.text }), ten(r.share, kind))));
}

// ---------------------------------------------------------------- the card table

/** cards: [{ key, image, lift, error, runs, tip, onClick, chosen }]: further right lasts longer, higher up is picked more. */
export function table(cards) {
  const reach = Math.max(0.15, ...cards.map((c) => Math.abs(c.lift - 1))), least = Math.min(...cards.map((c) => c.runs)), most = Math.max(...cards.map((c) => c.runs));
  return el('div', { className: 'table-scroll' }, sized('card-table', (width) => {
    const H = 430, w = width < 800 ? 72 : 108, h = w * 0.68, spots = cards.map((c) => ({ c, x: w / 2 + 16 + ((c.lift - 1) / reach / 2 + 0.5) * (width - w - 32), y: H - 40 - h / 2 - ((c.runs - least) / (most - least || 1)) * (H - h - 66) }));
    for (let round = 0; round < 160; round++) for (const a of spots) for (const b of spots) {   // cards that lie on each other move apart
      if (a === b) continue;
      const dx = b.x - a.x, dy = b.y - a.y, ox = w + 6 - Math.abs(dx), oy = h + 6 - Math.abs(dy);
      if (ox <= 0 || oy <= 0) continue;
      if (oy < ox) { const by = (oy / 2) * (dy >= 0 ? 1 : -1) * 0.5; a.y -= by; b.y += by; } else { const by = (ox / 2) * (dx >= 0 ? 1 : -1) * 0.5; a.x -= by; b.x += by; }
      for (const s of [a, b]) { s.x = Math.max(w / 2 + 4, Math.min(width - w / 2 - 4, s.x)); s.y = Math.max(h / 2 + 4, Math.min(H - 36 - h / 2, s.y)); }
    }
    return [el('span', { className: 'half' }), ...spots.map(({ c, x, y }) => mark(`card ${Math.abs(c.lift - 1) <= c.error ? 'unsure' : c.lift > 1 ? 'strong' : 'weak'}`, c.key, c.tip, c.onClick, { ariaPressed: String(Boolean(c.chosen)),
      style: { width: w + 'px', height: h + 'px', left: x - w / 2 + 'px', top: y - h / 2 + 'px', 'background-image': `url("${c.image}")` } }, Math.abs(c.lift - 1) > c.error ? el('span', { textContent: c.key }) : null)),
    el('span', { className: 'edge low' }, icon('sunk'), 'sinks sooner'), el('span', { className: 'edge high' }, 'lasts longer', icon('boat'))];
  }));
}

// ---------------------------------------------------------------- devices, with how smooth the game looks on them

const BODY = { phone: [40, 74], tablet: [70, 86], laptop: [108, 70] };

/** A smooth game draws an even wave on the screen, a stuttering one stairs. */
function drawDevice(kind, tone, broken) {
  const [w, h] = BODY[kind], x = 60 - w / 2, y = 90 - h;
  const n = tone === 'smooth' ? 40 : tone === 'rough' ? 10 : 6, points = Array.from({ length: n + 1 }, (_, i) => [x + 5 + (i / n) * (w - 10), y + h / 2 + Math.sin((i / n) * Math.PI * (w > 60 ? 5 : 3)) * h * 0.17]);
  const wave = points.map(([px, py], i) => (i ? (tone === 'smooth' ? `L${px},${py}` : `H${px}V${py}`) : `M${px},${py}`)).join('');
  return svg('svg', { viewBox: '0 0 120 100', class: 'machine-drawing', 'aria-hidden': 'true' },
    svg('rect', { x, y, width: w, height: h, rx: kind === 'laptop' ? 4 : 8, class: 'body' }), kind === 'laptop' ? svg('path', { d: 'M2 94h116', class: 'foot' }) : null, tone === 'unknown' ? null : svg('path', { d: wave, class: 'wave' }),
    broken ? svg('path', { d: `M${x + w * 0.62},${y}l${-w * 0.2},${h * 0.3} ${w * 0.24},${h * 0.12} ${-w * 0.3},${h * 0.58}M${x + w * 0.42},${y + h * 0.3}L${x},${y + h * 0.44}M${x + w * 0.66},${y + h * 0.42}L${x + w},${y + h * 0.6}`, class: 'crack' }) : null);
}

/** rows: [{ key, platform, fps, fps_low, crashed, told, tip, onClick, chosen }] */
export function devices(rows) {
  return el('div', { className: 'devices' }, rows.map((d) => {
    const tone = !d.fps ? 'unknown' : d.fps_low >= 40 ? 'smooth' : d.fps_low >= 30 ? 'rough' : 'bad';
    return mark(`device ${tone}`, d.key, d.tip, d.onClick, { ariaPressed: String(Boolean(d.chosen)) }, drawDevice(deviceOf(d.key, d.platform), tone, d.told && d.crashed / d.told > 0.03), el('span', { textContent: d.key }));
  }));
}

/** A run's way through the seven zones, for a row in a list. */
export function journey(zone, end) {
  return el('span', { className: 'journey' }, Array.from({ length: 7 }, (_, i) => el('i', { className: i < zone ? `on z${i + 1}` : '' })), end ? icon(end) : null);
}

/** A figure on its own: a picture, the number, and which way it went. */
export function figure(kind, value, label, now, then, before) {
  const by = then ? Math.round((now / then - 1) * 100) : 0;
  return mark('figure', label, [[value, ''], ...(then ? [[`${by > 0 ? '+' : ''}${by}%`, `against ${before}`]] : [])], null, {}, icon(kind), el('b', { textContent: typeof value === 'number' ? compact(value) : value }), by ? el('i', { className: by > 0 ? 'up' : 'down', textContent: by > 0 ? '▲' : '▼' }) : null);
}
