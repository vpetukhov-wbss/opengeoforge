import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn, token } from './scenario';

test('platform overview reads the actual directory and links to scoped assignments', async ({ page }) => {
  const suffix = randomUUID().slice(0, 8);
  const name = 'Platform preview ' + suffix;
  const created = await page.request.post('/api/v1/admin/workspaces', {
    headers: { Authorization: 'Bearer ' + token('console-platform') },
    data: { displayName: name, slug: 'platform-preview-' + suffix }, maxRedirects: 0,
  });
  expect(created.status()).toBe(201);
  const directory = await page.request.get('/api/v1/admin/workspaces?limit=50', {
    headers: { Authorization: 'Bearer ' + token('platform-admin') }, maxRedirects: 0,
  });
  expect(directory.status()).toBe(200);
  const workspaces: Array<{ id: string; state: string; metadata: { displayName: string; slug: string } }> =
    (await directory.json()).workspaces;
  expect(workspaces.length).toBeGreaterThan(0);
  const first = workspaces[0];
  if (!first) throw new Error("Expected a workspace in the persisted directory");
  const active = workspaces.filter(row => row.state === 'active').length;
  const paused = workspaces.filter(row => row.state === 'paused').length;
  await signIn(page, 'platform-admin');
  await expect(page.getByRole('heading', { name: 'Platform overview' })).toBeVisible();
  const metric = page.getByRole('region', { name: 'Workspaces', exact: true });
  await expect(metric.locator('strong')).toHaveText(String(workspaces.length));
  await expect(metric).toContainText(`${active} active · ${paused} paused`);
  await expect(page.getByRole('region', { name: 'Core services' })).toContainText('Health telemetry not available');
  await expect(page.getByRole('region', { name: 'Running jobs' })).toContainText('Job data not available');
  await expect(page.getByRole('region', { name: 'Service availability' })).toContainText('API responding');
  await expect(page.getByText('Healthy', { exact: true })).toHaveCount(0);
  const preview = page.getByRole('region', { name: 'Workspace directory preview' });
  await expect(preview.getByRole('row')).toHaveCount(Math.min(5, workspaces.length) + 1);
  await expect(preview.getByRole('row').filter({ hasText: first.metadata.slug })).toContainText(first.state === 'active' ? 'Active' : 'Paused');
  await page.getByRole('button', { name: 'Refresh overview' }).click();
  await expect(metric.locator('strong')).toHaveText(String(workspaces.length));
  await preview.getByRole('row').filter({ hasText: first.metadata.slug }).getByRole('button').click();
  await expect(page.getByRole('heading', { name: 'Platform access' })).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Workspace', exact: true })).toHaveValue(first.id);
  await expect(page.getByRole('button', { name: 'Save assignment' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Overview', exact: true }).click();
  await page.getByRole('button', { name: 'View workspaces' }).click();
  await expect(page.getByRole('heading', { name: 'Workspace directory' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Create workspace' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Sign out' }).click();

  await signIn(page, 'platform-writer');
  await expect(page.getByRole('heading', { name: 'Create workspace' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Overview', exact: true })).toHaveCount(0);
  expect((await page.request.get('/api/v1/admin/workspaces', {
    headers: { Authorization: 'Bearer ' + token('platform-writer') }, maxRedirects: 0,
  })).status()).toBe(403);
});
