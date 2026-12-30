import { expect, test } from '@playwright/test';
import { register, signIn } from './account';

const ADMIN = { username: 'Administrator', password: process.env['E2E_ADMIN_PASSWORD']! };

test('a user cannot open the administration', async ({ page }) => {
  await signIn(page, await register(page));
  await expect(page).toHaveURL(/\/home$/);
  await expect(page.locator('header').getByText('Administration')).toHaveCount(0);
  await page.goto('/admin/users');
  await expect(page.getByRole('heading', { name: 'Users' })).toHaveCount(0);
});

test('an administrator locks an account: the user is signed out and cannot sign in until it is unlocked', async ({ browser }) => {
  const [admin, user] = await Promise.all([browser.newPage(), browser.newPage()]);
  const username = await register(user);
  await signIn(user, username);
  await expect(user).toHaveURL(/\/home$/);
  await signIn(admin, ADMIN.username, { password: ADMIN.password });
  await expect(admin).toHaveURL(/\/home$/);
  await admin.goto('/admin/users');
  const row = admin.getByRole('row', { name: username });

  await row.getByRole('button', { name: 'Lock', exact: true }).click();
  await admin.getByRole('alertdialog').getByRole('button', { name: 'Lock' }).click();
  await expect(row.getByRole('button', { name: 'Unlock' })).toBeVisible();
  await user.goto('/family/warranties');
  await expect(user).toHaveURL(/\/auth\/login/);
  await signIn(user, username);
  await expect(user.getByRole('alert')).toContainText('The account is locked.');

  await row.getByRole('button', { name: 'Unlock' }).click();
  await expect(row.getByRole('button', { name: 'Lock', exact: true })).toBeVisible();
  await signIn(user, username);
  await expect(user).toHaveURL(/\/family\/warranties$/);
  await Promise.all([admin.close(), user.close()]);
});
