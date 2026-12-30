import { expect, Page, test } from '@playwright/test';
import { newName, openMenu, register, signIn, watchForErrors } from './account';

async function addWarranty(page: Page, brand: string, model: string): Promise<void> {
  await page.getByLabel('Brand:').selectOption({ label: brand });
  await page.getByLabel('Model:').fill(model);
  await page.getByLabel('Purchase Date:').fill('2026-01-15');
  await page.getByLabel('Duration in months:').fill('24');
  await page.getByLabel('Receipt (or PDF):').setInputFiles(
    { name: 'receipt.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 receipt') });
  await page.getByLabel('Front Image:').setInputFiles('public/logo.png');
  await page.getByRole('button', { name: 'Save Warranty' }).click();
}

test('add a brand and a warranty, look at it and delete it', async ({ page }) => {
  const problems = watchForErrors(page);
  await signIn(page, await register(page));
  await expect(page).toHaveURL(/\/home$/);

  const brand = newName();
  await openMenu(page, 'Family', 'Brands');
  await page.getByRole('button', { name: 'Create' }).click();
  await page.getByLabel('Name:').fill(brand);
  await page.getByRole('button', { name: 'Save Brand' }).click();
  await expect(page.getByRole('row', { name: brand })).toBeVisible();

  await openMenu(page, 'Family', 'Warranties');
  await page.getByRole('button', { name: 'Create' }).click();
  await addWarranty(page, brand, 'Washing machine');
  const row = page.getByRole('row', { name: 'Washing machine' });
  await expect(row).toContainText(brand);

  await row.getByRole('button', { name: 'View' }).click();
  await expect(page.getByText('Washing machine')).toBeVisible();
  // The photo comes from the file storage and is really drawn: the Content-Security-Policy allows it (AIS-025).
  const photo = page.getByAltText('Front of Washing machine');
  await expect.poll(() => photo.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
  await expect(page.getByRole('link', { name: 'receipt.pdf (PDF)' })).toBeVisible();
  await page.goBack();
  await row.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
  expect(problems).toEqual([]);
});

test('nobody sees the warranties of another user', async ({ browser }) => {
  const [maria, ivan] = await Promise.all([browser.newPage(), browser.newPage()]);
  for (const page of [maria, ivan]) {
    await signIn(page, await register(page));
    await expect(page).toHaveURL(/\/home$/);
  }

  const brand = newName();
  await maria.goto('/family/warranty-brands/create');
  await maria.getByLabel('Name:').fill(brand);
  await maria.getByRole('button', { name: 'Save Brand' }).click();
  await expect(maria).toHaveURL(/\/family\/warranty-brands$/);
  await maria.goto('/family/warranty-records/create');
  await addWarranty(maria, brand, 'Secret present');
  await expect(maria.getByRole('row', { name: 'Secret present' })).toBeVisible();

  await ivan.goto('/family/warranties');
  await expect(ivan.getByRole('columnheader', { name: 'Brand' })).toBeVisible();
  await expect(ivan.getByText('Secret present')).toHaveCount(0);
  await ivan.goto('/family/warranty-brands');
  await expect(ivan.getByRole('row', { name: brand })).not.toContainText('Secret present');
  await Promise.all([maria.close(), ivan.close()]);
});
