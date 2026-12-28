// The charts. Each gets plain rows and returns an element. Hovering, tapping or tabbing to a mark
// shows its numbers; panel() adds the same numbers as a table.
import { dayLabel, el, svg } from './format.js';
import { icon } from './icons.js';

// ---------------------------------------------------------------- the tooltip

const box = document.getElementById('tip');

// (a popover, so it also shows above the window about a run)
export function hideTip() { if (box.matches(':popover-open')) box.hidePopover(); }

/** rows: [[value, name, color]], the value first because that is what the reader came for. */
export function showTip(x, y, title, rows) {
  box.replaceChildren(el('span', { className: 'tip-title', textContent: title }), ...rows.map(([value, name, color]) => el('span', { className: 'tip-row' },
    color ? el('i', { style: { background: color } }) : null, el('b', { textContent: value }), name ? ' ' + name : null)));
  if (!box.matches(':popover-open')) box.showPopover();
  const size = box.getBoundingClientRect();
  box.style.left = Math.max(8, Math.min(innerWidth - size.width - 8, x + 14)) + 'px';
  box.style.top = (y - size.height - 12 < 8 ? y + 18 : y - size.height - 12) + 'px';
}

export function tip(title, rows) {
  return {
    pointermove: (e) => showTip(e.clientX, e.clientY, title, rows), pointerleave: hideTip, blur: hideTip,
    focus: (e) => { if (e.target.matches(':focus-visible')) { const r = e.target.getBoundingClientRect(); showTip(r.left + r.width / 2, r.top, title, rows); } },
  };
}

// ---------------------------------------------------------------- the frame around a chart

/**
 * The words stay out of the way: note shows on the question mark, and table ({ head: [...], rows: [[...]] },
 * the same numbers for whoever wants to read them) behind the other button.
 */
export function panel({ title, note, table, wide = false, legend }, ...body) {
  const chart = el('div', { className: 'panel-body' }, ...body), tools = [];
  let grid = null;
  if (note) tools.push(el('button', { className: 'tool', ariaLabel: note, on: { ...tip(note, []), click: (e) => { const r = e.currentTarget.getBoundingClientRect(); showTip(r.left, r.top, note, []); } } }, icon('help')));
  if (table?.rows.length) {
    grid = el('div', { className: 'panel-table', hidden: true, tabIndex: 0, role: 'region', ariaLabel: `${title}, as a table` }, el('table', {},
      el('thead', {}, el('tr', {}, table.head.map((h, i) => el('th', { scope: 'col', className: i ? 'num' : '', textContent: h })))),
      el('tbody', {}, table.rows.map((row) => el('tr', {}, row.map((cell, i) => el('td', { className: i ? 'num' : '', textContent: cell ?? '–' })))))));
    const swap = el('button', { className: 'tool', title: 'Show the numbers', ariaLabel: `${title}: show the numbers`, ariaPressed: 'false', on: { click: () => {
      grid.hidden = !grid.hidden; chart.hidden = !grid.hidden;
      swap.ariaPressed = String(!grid.hidden);
      swap.replaceChildren(icon(grid.hidden ? 'numbers' : 'chart'));
    } } }, icon('numbers'));
    tools.push(swap);
  }
  return el('section', { className: wide ? 'panel wide' : 'panel' },
    el('div', { className: 'panel-head' }, el('h2', { textContent: title }), legend ? el('p', { className: 'legend' }, legend.map(([color, name]) => el('span', {}, el('i', { style: { background: color } }), name))) : null, el('span', { className: 'tools' }, tools)), chart, grid);
}

export const nothing = (text) => el('p', { className: 'none', textContent: text });

// Redraws whenever its width changes, so text is never stretched.
export function sized(className, draw) {
  const node = el('div', { className });
  let width = 0;
  new ResizeObserver(() => {
    if (!node.clientWidth || node.clientWidth === width) return;
    width = node.clientWidth;
    node.replaceChildren(...[draw(width)].flat());
  }).observe(node);
  return node;
}

// ---------------------------------------------------------------- a line

/**
 * points: { x, y, tip: [title, rows] }, from left to right. Moving along the chart (or the arrow
 * keys) reads off the nearest one.
 * ticks: { x: [[at, label]], y: [[at, label]] }, marks: [{ y, text }] dashed reference lines
 */
export function line(points, { label, ticks, yMax, marks = [], height = 240, color = 'var(--data)', dots = false, xMax = points.at(-1).x, xMin = points[0].x, under = null }) {
  return sized('line', (width) => {
    const left = ticks.y.length ? 48 : 6, right = 14, top = 12, bottom = 24, w = Math.max(40, width - left - right), h = height - top - bottom;
    const X = (x) => left + ((x - xMin) / (xMax - xMin || 1)) * w, Y = (y) => top + h - (Math.min(y, yMax) / (yMax || 1)) * h;
    const path = points.map((p, i) => `${i ? 'L' : 'M'}${X(p.x).toFixed(1)},${Y(p.y).toFixed(1)}`).join('');
    const hair = svg('line', { y1: top, y2: top + h, class: 'hair' }), dot = svg('circle', { r: 5, class: 'dot', fill: color });
    hair.style.display = dot.style.display = 'none';
    let at = -1;
    const show = (i) => {
      at = Math.max(0, Math.min(points.length - 1, i));
      const p = points[at], r = chart.getBoundingClientRect();
      hair.setAttribute('x1', X(p.x)); hair.setAttribute('x2', X(p.x)); dot.setAttribute('cx', X(p.x)); dot.setAttribute('cy', Y(p.y));
      hair.style.display = dot.style.display = '';
      showTip(r.left + X(p.x), r.top + Y(p.y), p.tip[0], p.tip[1]);
    };
    const hide = () => { hair.style.display = dot.style.display = 'none'; at = -1; hideTip(); };
    const chart = svg('svg', { width, height, role: 'img', tabindex: 0, 'aria-label': label },
      ticks.y.map(([y, text]) => [svg('line', { x1: left, x2: left + w, y1: Y(y), y2: Y(y), class: y ? 'grid' : 'base' }), svg('text', { x: left - 8, y: Y(y) + 4, class: 'tick end' }, text)]),
      ticks.x.map(([x, text], i) => svg('text', { x: X(x), y: height - 6, class: `tick ${i === ticks.x.length - 1 && X(x) > width - 40 ? 'end' : i || x > xMin ? 'mid' : ''}` }, text)),
      under?.(X, top, h),
      svg('path', { d: `${path}L${X(points.at(-1).x)},${top + h}L${X(points[0].x)},${top + h}Z`, fill: color, opacity: 0.2 }), svg('path', { d: path, class: 'stroke', stroke: color }),
      dots ? points.map((p) => svg('circle', { cx: X(p.x), cy: Y(p.y), r: 4, class: 'dot', fill: color })) : null,
      marks.map((m) => [svg('line', { x1: left, x2: left + w, y1: Y(m.y), y2: Y(m.y), class: 'reference' }), svg('text', { x: left + w, y: Y(m.y) - 6, class: 'tick end' }, m.text)]), hair, dot);
    chart.addEventListener('pointermove', (e) => {
      const x = e.clientX - chart.getBoundingClientRect().left;
      show(points.reduce((best, p, i) => (Math.abs(X(p.x) - x) < Math.abs(X(points[best].x) - x) ? i : best), 0));
    });
    chart.addEventListener('pointerleave', hide);
    chart.addEventListener('blur', hide);
    chart.addEventListener('keydown', (e) => {
      const by = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
      if (by) { e.preventDefault(); show(at < 0 ? 0 : at + by); }
      if (e.key === 'Escape') hide();
    });
    return chart;
  });
}

// ---------------------------------------------------------------- days, weeks or months from the summary's rows

const DAY = 86_400_000;

/** One entry a day (or hour), a week or four weeks, with the empty ones filled in: { from, to, label, runs, players, fresh, played } */
export function calendar(rows, first, last, hourly) {
  const found = new Map(rows.map((r) => [r.key, r])), pad = (n) => String(n).padStart(2, '0');
  const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}${hourly ? ' ' + pad(d.getHours()) : ''}`;
  const list = [], blank = (from) => ({ from, runs: 0, players: 0, fresh: 0, played: 0 });
  const add = (to, row) => { if (row) for (const key of ['runs', 'players', 'fresh', 'played']) to[key] += row[key]; };
  if (hourly) {
    for (let h = 0; h < 24; h++) {
      const at = new Date(first.getFullYear(), first.getMonth(), first.getDate(), h), one = blank(at);
      add(one, found.get(keyOf(at)));
      list.push({ ...one, step: 0, to: new Date(+at + DAY / 24), label: `${pad(h)}:00` });
    }
    return list;
  }
  const length = Math.round((last - first) / DAY) + 1, step = length <= 92 ? 1 : length <= 640 ? 7 : 28;
  for (let d = new Date(first); d <= last; d.setDate(d.getDate() + step)) {
    const one = blank(new Date(d));
    for (let i = 0; i < step; i++) add(one, found.get(keyOf(new Date(d.getFullYear(), d.getMonth(), d.getDate() + i))));
    const to = new Date(d.getFullYear(), d.getMonth(), d.getDate() + step), end = new Date(to - DAY / 2);
    list.push({ ...one, step, to, label: step === 1 ? dayLabel(one.from) : `${dayLabel(one.from)} – ${dayLabel(end > last ? last : end)}` });
  }
  return list;
}
