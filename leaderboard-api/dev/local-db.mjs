// Swaps the Neon database for an empty Postgres in this process's memory (PGlite), for tests and
// the portal demo. Import it before anything from api/ or lib/. The real database is never touched.
import { registerHooks } from 'node:module';

process.env.DATABASE_URL = 'postgresql://local-demo-only';
delete process.env.RUN_TOKEN_SECRET;

registerHooks({
  resolve(specifier, context, next) {
    if (specifier === '@neondatabase/serverless') return { url: new URL('./neon-local.mjs', import.meta.url).href, shortCircuit: true };
    return next(specifier, context);
  },
});
