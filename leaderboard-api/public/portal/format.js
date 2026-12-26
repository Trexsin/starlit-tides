// Small helpers: making elements, and writing numbers and dates the way people read them.
// Names, devices and the rest come from players' machines, so they only ever go in as
// text (el() below), never as HTML.

const SVG = 'http://www.w3.org/2000/svg';

export function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === null || value === undefined) continue;
    if (key === 'on') for (const [type, run] of Object.entries(value)) node.addEventListener(type, run);
    else if (key === 'style') for (const [name, v] of Object.entries(value)) node.style.setProperty(name, v);
    else if (key in node) node[key] = value;
    else node.setAttribute(key, value);
  }
  node.append(...children.flat(Infinity).filter((c) => c !== null && c !== undefined && c !== false));
  return node;
}

export function svg(tag, attributes = {}, ...children) {
  const node = document.createElementNS(SVG, tag);
  for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, value);
  node.append(...children.flat(Infinity).filter((c) => c !== null && c !== undefined && c !== false));
  return node;
}

export const number = (n) => (n === null || n === undefined ? '–' : Number(n).toLocaleString());
export const plural = (n, one, many = one + 's') => `${number(n)} ${n === 1 ? one : many}`;
export const compact = (n) => (n >= 1e4 ? new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 }).format(n) : number(n));
export const metres = (m) => (m >= 10_000 ? `${number(Math.round(m / 1000))} km` : m >= 1000 ? `${(m / 1000).toFixed(1)} km` : `${number(m)} m`);
export const clock = (s) => (s >= 3600 ? `${Math.floor(s / 3600)}:${String(Math.floor(s / 60) % 60).padStart(2, '0')}` : `${Math.floor(s / 60)}`) + ':' + String(Math.floor(s % 60)).padStart(2, '0');
export const hours = (s) => (s < 3600 ? `${Math.round(s / 60)} min` : s < 36_000 ? `${(s / 3600).toFixed(1)} h` : `${number(Math.round(s / 3600))} h`);
export const when = (iso) => {
  const date = new Date(iso), year = date.getFullYear() === new Date().getFullYear() ? undefined : 'numeric';
  return date.toLocaleString(undefined, { day: 'numeric', month: 'short', year, hour: '2-digit', minute: '2-digit' });
};
export const ago = (iso) => {
  const minutes = Math.round((Date.now() - new Date(iso)) / 60_000);
  if (minutes < 2) return 'just now';
  if (minutes < 60) return `${minutes} min ago`;
  if (minutes < 48 * 60) return `${plural(Math.round(minutes / 60), 'hour')} ago`;
  return `${plural(Math.round(minutes / 1440), 'day')} ago`;
};
export const dayLabel = (date) => date.toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
export const playerLabel = (row) => row.name || `Unnamed ${row.player.slice(0, 6)}`;
