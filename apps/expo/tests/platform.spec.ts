import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn, createWorkspace, assignAdmin, registerLayer } from './scenario';

test('create a workspace and delegate access to a draft layer', async ({ page }) => {
  const suffix = randomUUID();
  page.on('dialog', dialog => dialog.accept());
  await signIn(page, 'console-platform');
  await createWorkspace(page, 'Utilities', 'utilities-' + suffix);
  await assignAdmin(page, 'console-workspace');
  await registerLayer(page, 'meters-' + suffix);
  await page.getByLabel('Discover layer', { exact: true }).check();
  await page.getByRole('button', { name: 'Save grants' }).click();
  await expect(page.getByText('Grants saved.', { exact: true })).toBeVisible();
  await expect(page.getByLabel('Discover layer', { exact: true })).toBeChecked();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByLabel('Access token')).toBeEmpty();
});

test('read-only platform account can inspect the directory without write actions', async ({ page }) => {
  await signIn(page, 'platform-admin');
  await page.getByRole('button', { name: 'View workspaces' }).click();
  await expect(page.getByRole('heading', { name: 'Workspace directory' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Create workspace' })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Edit workspace' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Platform access' }).click();
  await expect(page.getByRole('button', { name: 'Save assignment' })).toHaveCount(0);
});

test('directory edits and lifecycle changes preserve workspace identity', async ({ page }) => {
  const slug = 'lifecycle-' + randomUUID();
  await signIn(page, 'console-platform');
  const id = await createWorkspace(page, 'Lifecycle', slug);
  await page.getByRole('button', { name: 'Workspaces', exact: true }).click();
  await page.getByRole('searchbox').fill(slug);
  await expect(page.getByRole('row').filter({ hasText: id })).toBeVisible();
  await page.getByRole('button', { name: 'Edit workspace' }).click();
  await page.getByLabel('Workspace name').fill('Updated lifecycle');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('row').filter({ hasText: id })).toContainText('Updated lifecycle');

  page.on('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Pause workspace' }).click();
  await expect(page.getByRole('row').filter({ hasText: id })).toContainText('Paused');
  await page.getByRole('button', { name: 'Resume workspace' }).click();
  await expect(page.getByRole('row').filter({ hasText: id })).toContainText('Active');
});
