// AIS-025: the Content-Security-Policy is enforced and only allows scripts from 'self', so the built
// index.html must not contain inline <script> blocks (Angular's critical-CSS inlining adds one; it is off).
// Run after `npm run build`: node scripts/check-csp.mjs
import { readFileSync } from 'node:fs';

const problems = [];

const config = JSON.parse(readFileSync('src/staticwebapp.config.json', 'utf8'));
const headers = config.globalHeaders ?? {};
const csp = headers['Content-Security-Policy'];
if (!csp) {
  problems.push('staticwebapp.config.json must send Content-Security-Policy (not only Report-Only).');
} else {
  const scriptSrc = csp.split(';').map((d) => d.trim()).find((d) => d.startsWith('script-src')) ?? '';
  if (/'unsafe-inline'|'unsafe-eval'/.test(scriptSrc)) {
    problems.push(`script-src must not allow unsafe-inline or unsafe-eval: ${scriptSrc}`);
  }
  if (csp.includes('*')) {
    problems.push('The CSP must name exact hosts: a wildcard such as https://*.blob.core.windows.net allows any Azure customer\'s storage.');
  }
}

const html = readFileSync('dist/ais-client/browser/index.html', 'utf8');
const inline = [...html.matchAll(/<script(?![^>]*\bsrc=)[^>]*>([\s\S]*?)<\/script>/gi)]
  .filter((m) => m[1].trim().length > 0);
if (inline.length > 0) {
  problems.push(`dist index.html has ${inline.length} inline <script> block(s) that the CSP would block: ${inline[0][1].slice(0, 80)}`);
}
if (/data-beasties-media|media="print" onload/.test(html)) {
  problems.push('Stylesheets are loaded with a media swap that needs an inline script; set inlineCritical to false.');
}

if (problems.length > 0) {
  console.error(problems.join('\n'));
  process.exit(1);
}
console.log('CSP check passed: enforced policy, no inline scripts in index.html.');
