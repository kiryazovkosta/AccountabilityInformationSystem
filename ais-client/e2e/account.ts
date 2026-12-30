import { createHmac, randomBytes } from 'node:crypto';
import { expect, Page } from '@playwright/test';

export const PASSWORD = 'K0st@123!';

/** Accounts are never shared between tests, so the tests can run at the same time and in any order. */
export const newName = () => `e2e_${randomBytes(6).toString('hex')}`;

/** Collects what the Content-Security-Policy blocks and what the page throws; a test fails when there is any. */
export function watchForErrors(page: Page): string[] {
  const problems: string[] = [];
  page.on('pageerror', error => problems.push(error.message));
  page.on('console', message => {
    if (/content security policy/i.test(message.text())) problems.push(message.text());
  });
  return problems;
}

/** The link in the newest email to this address. */
export async function linkFromEmail(page: Page, username: string, subject: string): Promise<string> {
  let link = '';
  await expect(async () => {
    const query = encodeURIComponent(`to:${username}@example.com subject:"${subject}"`);
    const found = await (await page.request.get(`http://127.0.0.1:18025/api/v1/search?query=${query}`)).json();
    expect(found.messages.length).toBeGreaterThan(0);
    const email = await (await page.request.get(`http://127.0.0.1:18025/api/v1/message/${found.messages[0].ID}`)).json();
    link = /href='([^']+)'/.exec(email.HTML)![1].replaceAll('&amp;', '&');
  }).toPass({ timeout: 20_000 });
  return link;
}

/** Registers on the page and opens the link of the confirmation email. */
export async function register(page: Page, options: { twoFactor?: boolean } = {}): Promise<string> {
  const username = newName();
  await page.goto('/auth/register');
  await page.getByLabel('Email:').fill(`${username}@example.com`);
  await page.getByLabel('Username:').fill(username);
  await page.getByLabel('FirstName:').fill('Maria');
  await page.getByLabel('LastName:').fill('Petrova');
  if (options.twoFactor) await page.getByLabel('Enable two-factor').check();
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await page.getByLabel('Confirm password:').fill(PASSWORD);
  await page.getByRole('button', { name: 'Register' }).click();
  await expect(page.getByText('Check your email')).toBeVisible();
  await page.goto(await linkFromEmail(page, username, 'AIS Registration confirmation'));
  await expect(page.getByText('Email confirmed!')).toBeVisible();
  return username;
}

export async function signIn(
  page: Page, username: string, options: { password?: string; code?: string; remember?: boolean } = {}
): Promise<void> {
  if (!page.url().includes('/auth/login')) await page.goto('/auth/login');
  await page.getByLabel('Username:').fill(username);
  await page.getByLabel('Password:').fill(options.password ?? PASSWORD);
  if (options.code) await page.getByLabel('2FA Code').fill(options.code);
  if (options.remember) await page.getByLabel('Remember me').check();
  await page.getByRole('button', { name: 'Log In' }).click();
}

export async function openMenu(page: Page, menu: string, item: string): Promise<void> {
  const hamburger = page.getByRole('button', { name: 'Menu', exact: true });
  if (await hamburger.isVisible()) {
    // On a phone the menu is a drawer and its groups are always open.
    await hamburger.click();
    await page.locator('#main-menu .submenu').getByText(item, { exact: true }).click();
  } else {
    await page.locator('header').getByRole('button', { name: menu, exact: true }).click();
    await page.locator('.show-submenu').getByText(item, { exact: true }).click();
  }
}

/** The code an authenticator app shows (RFC 6238). Each code works once, so ask for the next one with `steps`. */
export function authenticatorCode(key: string, steps = 0): string {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  const bits = [...key.replaceAll(' ', '').toUpperCase()].map(c => alphabet.indexOf(c).toString(2).padStart(5, '0')).join('');
  const secret = Buffer.from(bits.match(/.{8}/g)!.map(b => parseInt(b, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30_000) + steps));
  const hash = createHmac('sha1', secret).update(counter).digest();
  const offset = hash[19] & 0xf;
  return ((hash.readUInt32BE(offset) & 0x7fffffff) % 1_000_000).toString().padStart(6, '0');
}
