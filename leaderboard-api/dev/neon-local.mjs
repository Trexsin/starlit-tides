// Stands in for @neondatabase/serverless (see local-db.mjs): the same calls, answered by PGlite.
import { PGlite } from '@electric-sql/pglite';

const db = new PGlite();

export function neon() {
  const query = async (text, params = []) => (await db.query(text, params)).rows;
  const sql = (strings, ...values) => query(strings.reduce((text, part, i) => `${text}$${i}${part}`), values);
  sql.query = query;
  return sql;
}
