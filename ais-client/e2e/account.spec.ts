import { expect, test } from '@playwright/test';
import { authenticatorCode, linkFromEmail, openMenu, PASSWORD, register, signIn, watchForErrors } from './account';

test('register, confirm the email, sign in, reload and sign out', async ({ page }) => {
  const problems = watchForErrors(page);
  const username = await register(page);
  await page.getByRole('link', { name: 'Go to login' }).click();
  await signIn(page, username);
  await expect(page).toHaveURL(/\/home$/);

  // The session is only in the cookies; this is what failed on the iPhone (AIS-064).
  await page.reload();
  await openMenu(page, 'Maria Petrova', 'Profile');
  // The menu shows the email too, so look for it on the profile page.
  await expect(page.locator('app-user-profile').getByText(`${username}@example.com`)).toBeVisible();

  await openMenu(page, 'Maria Petrova', 'Logout');
  // In the menu, which is closed on a phone.
  await expect(page.locator('header').getByText('Login')).toBeAttached();
  await page.goto('/auth/user-profile');
  await expect(page).toHaveURL(/\/auth\/login/);
  expect(problems).toEqual([]);
});

test('a protected page opens after signing in, and a wrong password does not', async ({ page }) => {
  const username = await register(page);
  await page.goto('/family/warranties');
  await expect(page).toHaveURL(/\/auth\/login\?returnUrl=/);
  await signIn(page, username, { password: 'Wr0ng@Passw0rd' });
  await expect(page.getByRole('alert')).toContainText('Invalid username, password or authenticator code!');
  await signIn(page, username);
  await expect(page).toHaveURL(/\/family\/warranties$/);
});

test('the browser forgets the sign-in without "Remember me" and keeps it with it', async ({ page, context }) => {
  const username = await register(page);
  const expiry = async () => (await context.cookies('https://localhost:4001')).find(c => c.name === 'refreshToken')?.expires;
  await signIn(page, username);
  await expect(page).toHaveURL(/\/home$/);
  expect(await expiry()).toBe(-1);

  await context.clearCookies();
  await page.goto('/auth/login');
  await signIn(page, username, { remember: true });
  await expect(page).toHaveURL(/\/home$/);
  expect(await expiry()).toBeGreaterThan(Date.now() / 1000 + 6 * 24 * 3600);
});

test('a forgotten password is replaced through the email link', async ({ page }) => {
  const username = await register(page);
  await page.goto('/auth/forgot-password');
  await page.getByLabel('Username:').fill(username);
  await page.getByRole('button', { name: 'Send Reset Link' }).click();
  await expect(page.getByText('a password reset link has been sent')).toBeVisible();
  await page.goto(await linkFromEmail(page, username, 'AIS Password Reset'));
  await page.getByLabel('New Password:').fill('N3w@Passw0rd!');
  await page.getByLabel('Confirm Password:').fill('N3w@Passw0rd!');
  await page.getByRole('button', { name: 'Reset Password' }).click();
  await expect(page).toHaveURL(/\/auth\/login$/);
  await signIn(page, username, { password: PASSWORD });
  await expect(page.getByRole('alert')).toBeVisible();
  await signIn(page, username, { password: 'N3w@Passw0rd!' });
  await expect(page).toHaveURL(/\/home$/);
});

test('two-factor authentication is set up at the first sign-in and then asked for', async ({ page }) => {
  const username = await register(page, { twoFactor: true });
  await signIn(page, username);
  await expect(page).toHaveURL(/\/auth\/setup-2fa$/);
  await expect(page.getByAltText('2FA QR Code')).toBeVisible();
  const key = (await page.getByText('Or enter this key manually:').locator('strong').textContent())!;
  await page.getByLabel('Enter the 6-digit code').fill(authenticatorCode(key));
  await page.getByRole('button', { name: 'Enable Two-Factor Authentication' }).click();
  await expect(page.locator('li code')).toHaveCount(10);
  await page.getByRole('button', { name: 'Go to Login' }).click();

  await signIn(page, username);
  await expect(page.getByRole('alert')).toBeVisible();
  await signIn(page, username, { code: authenticatorCode(key, 1) });
  await expect(page).toHaveURL(/\/home$/);
});

test('on a phone the menu is a drawer that closes after a choice, on Escape and on a tap outside', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'The drawer is only for small screens.');
  const problems = watchForErrors(page);
  await page.goto('/home');
  const button = page.getByRole('button', { name: 'Menu', exact: true });
  const drawer = page.locator('#main-menu');

  await button.click();
  await expect(button).toHaveAttribute('aria-expanded', 'true');
  await expect(drawer.getByRole('link', { name: 'Login' })).toBeVisible();
  await drawer.getByRole('link', { name: 'Register' }).click();
  await expect(page).toHaveURL(/\/auth\/register$/);
  await expect(drawer).toBeHidden();

  await button.click();
  await page.keyboard.press('Escape');
  await expect(drawer).toBeHidden();
  await expect(button).toBeFocused();

  await button.click();
  await page.mouse.click(10, 300);
  await expect(drawer).toBeHidden();

  // Nothing on the page is wider than the phone.
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  expect(problems).toEqual([]);
});
