// Serves the built client like Azure Static Web Apps does: the headers and the fallback to index.html come from
// staticwebapp.config.json, so the Content-Security-Policy is tested too. Only the addresses of the API
// and of the file storage differ.
import { readFileSync, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:https';
import { extname, join, normalize } from 'node:path';

const root = 'dist/ais-client/browser';
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon', '.svg': 'image/svg+xml' };
const headers = Object.fromEntries(
  Object.entries(JSON.parse(readFileSync('src/staticwebapp.config.json', 'utf8')).globalHeaders)
    // Would make the browser insist on https for everything else on localhost.
    .filter(([name]) => name !== 'Strict-Transport-Security')
    .map(([name, value]) => [name, value.replaceAll(/https:\/\/ais-api-[\w.-]+/g, 'https://localhost:4001')
      .replaceAll(/https:\/\/[\w-]+\.blob\.core\.windows\.net/g, 'https://localhost:10000')]));
const tls = process.env.E2E_CERTIFICATES;

createServer({ key: readFileSync(`${tls}/key.pem`), cert: readFileSync(`${tls}/cert.pem`) }, (request, response) => {
  const path = join(root, normalize(decodeURIComponent(new URL(request.url, 'https://localhost').pathname)));
  const file = existsSync(path) && statSync(path).isFile() ? path : join(root, 'index.html');
  response.writeHead(200, { ...headers, 'Content-Type': types[extname(file)] ?? 'application/octet-stream' });
  response.end(readFileSync(file));
}).listen(4200, 'localhost');
