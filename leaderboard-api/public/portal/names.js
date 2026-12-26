// Names and numbers in plain words. Shared by the page and the server (lib/insights.js).

export const ZONES = ['Lantern Bay', 'Glow Reef', 'Sunset Channel', 'Orca Strait', 'Storm Reach', 'Aurora Deep', 'Kraken Hollow'];

export function zoneName(zone) {
  if (!zone) return '–';
  if (zone <= ZONES.length) return ZONES[zone - 1];
  const past = zone - ZONES.length - 1, lap = ZONES.length - 1;      // later voyages skip Lantern Bay
  return `${ZONES[1 + (past % lap)]}, voyage ${2 + Math.floor(past / lap)}`;
}

/** What sank or hit a boat, as the page says it: "The dark" is the light burning down by itself. */
export const dangerName = (key) => (key === 'The dark' ? 'Ran out of light' : key);

/** "4 min 10 s", "35 s", "2 h 5 min" */
export function span(seconds) {
  const s = Math.round(seconds);
  if (s < 60) return `${s} s`;
  if (s < 3600) return s % 60 && s < 600 ? `${Math.floor(s / 60)} min ${s % 60} s` : `${Math.round(s / 60)} min`;
  return `${Math.floor(s / 3600)} h ${Math.floor(s / 60) % 60} min`;
}

export const percent = (part, all) => (all ? Math.round((part / all) * 100) : 0) + '%';

/**
 * Seven zones and everything past them: how many boats got there, and what became of them there.
 * @param zones  the summary's rows, by the zone a run ended in (or is in now)
 */
export function voyageOf(zones) {
  const from = (z) => zones.filter((row) => row.zone >= z).reduce((sum, row) => sum + row.runs, 0);
  const sum = (z, key) => zones.filter((row) => (z > ZONES.length ? row.zone >= z : row.zone === z)).reduce((n, row) => n + row[key], 0);
  return [...ZONES, 'Beyond'].map((name, i) => ({ zone: i + 1, name, reached: from(i + 1), sunk: sum(i + 1, 'sunk'), left: sum(i + 1, 'left'), sailing: sum(i + 1, 'sailing') }));
}

/** Of the players who started at least n days ago, how many still played n or more days later. */
export function loyaltyAt(loyalty, days) {
  const old = loyalty.filter((row) => row.age >= days);
  const count = (rows) => rows.reduce((sum, row) => sum + row.players, 0);
  return { players: count(old), stayed: count(old.filter((row) => row.stayed >= days)) };
}
