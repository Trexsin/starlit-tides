// Small helpers shared by the API functions.

const MAX_BODY_BYTES = 4096;

/** CORS is open so a WebGL build of the game can call the API too. */
export function openCors(res, methods) {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', methods);
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');
  res.setHeader('X-Content-Type-Options', 'nosniff');
}

/** The JSON object in the request body, or null after answering with an error. */
export function readJson(req, res, maxBytes = MAX_BODY_BYTES) {
  if (Number(req.headers['content-length'] || 0) > maxBytes) {
    res.status(413).json({ error: 'Request is too large.' });
    return null;
  }
  let body;
  try {
    body = req.body;   // Vercel parses it here, and throws on broken JSON
    if (typeof body === 'string') body = JSON.parse(body);
  } catch {
    body = null;
  }
  if (!body || typeof body !== 'object' || Array.isArray(body)) {
    res.status(400).json({ error: 'Body must be a JSON object.' });
    return null;
  }
  return body;
}
