// Runs the browser tests (AIS-083): starts the database, the file storage and the mailbox in Docker, then Playwright, which starts the
// API and the client (playwright.config.ts), and removes everything afterwards.
//   npm run e2e                       all browsers
//   npm run e2e -- --project chromium one browser
// Needs Docker, openssl and the .NET SDK, on Linux (also WSL): the API is told to trust the certificate with SSL_CERT_FILE.
import { spawnSync } from 'node:child_process';
import { createHmac, randomBytes } from 'node:crypto';
import { chmodSync, mkdirSync, readFileSync } from 'node:fs';
import { request } from 'node:https';
import { fileURLToPath } from 'node:url';

const client = fileURLToPath(new URL('..', import.meta.url));
const certificates = fileURLToPath(new URL('.tls', import.meta.url));
// Throwaway secrets, new for every run.
const secret = () => randomBytes(48).toString('hex');
const env = {
  ...process.env,
  E2E_DATABASE_PASSWORD: `Aa1!${secret().slice(0, 40)}`,
  E2E_ADMIN_PASSWORD: `Aa1!${secret().slice(0, 40)}`,
  E2E_JWT_KEY: secret(),
  E2E_CERTIFICATES: certificates,
};
// The public, documented account of the storage emulator.
const account = 'devstoreaccount1';
const accountKey = 'Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==';
env.E2E_STORAGE = `DefaultEndpointsProtocol=https;AccountName=${account};AccountKey=${accountKey};BlobEndpoint=https://localhost:10000/${account};`;

/** The API expects the containers to exist, as they do in Azure. */
function createContainer(name) {
  const headers = { 'x-ms-date': new Date().toUTCString(), 'x-ms-version': '2021-08-06' };
  const toSign = `PUT\n${'\n'.repeat(11)}x-ms-date:${headers['x-ms-date']}\nx-ms-version:${headers['x-ms-version']}\n` +
    `/${account}/${account}/${name}\nrestype:container`;
  const signature = createHmac('sha256', Buffer.from(accountKey, 'base64')).update(toSign).digest('base64');
  return new Promise((resolve, reject) => request(`https://localhost:10000/${account}/${name}?restype=container`, {
    method: 'PUT', ca: readFileSync(`${certificates}/cert.pem`),
    headers: { ...headers, 'Content-Length': 0, Authorization: `SharedKey ${account}:${signature}` },
  }, response => response.statusCode === 201 ? resolve(response.resume()) : reject(new Error(`Container ${name}: ${response.statusCode}`)))
    .on('error', reject).end());
}

const run = (command, ...args) => spawnSync(command, args, { cwd: client, env, stdio: 'inherit' }).status ?? 1;
const compose = (...args) => run('docker', 'compose', '-p', 'ais-e2e', '-f', 'e2e/docker-compose.yml', ...args);

// The auth cookies are "Secure", so both sites need https. WebKit makes no exception for localhost.
mkdirSync(certificates, { recursive: true });
let status = run('openssl', 'req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-days', '2', '-subj', '/CN=localhost',
  '-addext', 'subjectAltName=DNS:localhost', '-keyout', `${certificates}/key.pem`, '-out', `${certificates}/cert.pem`);
if (status === 0) {
  // The storage container runs as another user.
  chmodSync(`${certificates}/key.pem`, 0o644);
  try {
    status = compose('up', '-d', '--wait');
    if (status === 0) {
      await Promise.all(['public', 'private'].map(createContainer));
      status = run('npx', 'playwright', 'test', ...process.argv.slice(2));
    }
  } finally {
    compose('down', '--volumes');
  }
}
process.exit(status);
