// Making whatever a game sends fit the database.

const MAX_INT = 2_147_483_647;

/** Printable text cut to a length ('' if it isn't text). */
export function text(raw, max) {
  if (typeof raw !== 'string') return '';
  return raw.replace(/[\p{C}\s]+/gu, ' ').trim().slice(0, max).toWellFormed().trim();
}

/** A whole number from 0 to max (anything else becomes the nearest end, or 0). */
export function count(raw, max = MAX_INT) {
  const n = Math.floor(Number(raw));
  return Number.isFinite(n) ? Math.min(max, Math.max(0, n)) : 0;
}
