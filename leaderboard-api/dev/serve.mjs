// A small local stand-in for Vercel: api/*.js as functions, public/ as files.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const TYPES = { '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.png': 'image/png', '.jpg': 'image/jpeg', '.ttf': 'font/ttf' };
const ROUTES = ['health', 'log', 'portal', 'runs', 'scores'];
const { headers: [{ headers: PORTAL_HEADERS }] } = JSON.parse(await readFile(join(ROOT, 'vercel.json'), 'utf8'));

export function serve(port) {
  const server = createServer(async (req, res) => {
    const url = new URL(req.url, 'http://localhost');
    const route = /^\/api\/(\w+)$/.exec(url.pathname)?.[1];
    if (ROUTES.includes(route)) return callFunction(route, url, req, res);

    if (url.pathname.startsWith('/portal')) for (const { key, value } of PORTAL_HEADERS) res.setHeader(key, value);
    let path = normalize(url.pathname);
    if (!extname(path)) path = join(path, 'index.html');
    try {
      const file = await readFile(join(ROOT, 'public', path));
      res.setHeader('Content-Type', TYPES[extname(path)] ?? 'application/octet-stream');
      res.end(file);
    } catch {
      res.statusCode = 404;
      res.end('Not found');
    }
  });
  return new Promise((resolve) => server.listen(port, '127.0.0.1', () => resolve(server)));
}

async function callFunction(route, url, req, res) {
  const chunks = [];
  for await (const chunk of req) chunks.push(chunk);
  req.body = Buffer.concat(chunks).toString('utf8');
  req.query = Object.fromEntries(url.searchParams);
  res.status = (code) => { res.statusCode = code; return res; };
  res.json = (value) => { res.setHeader('Content-Type', 'application/json; charset=utf-8'); res.end(JSON.stringify(value)); return res; };
  res.send = (value) => { res.end(value); return res; };
  const { default: handler } = await import(`../api/${route}.js`);
  await handler(req, res);
}
