import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { assignAdmin, createWorkspace, registerLayer, signIn, token } from './scenario';

test('layer settings persist, reject stale writes, and require live edit authority', async ({ page }) => {
  const suffix = randomUUID().slice(0, 8);
  const layerId = 'style-' + suffix;
  page.on('dialog', dialog => dialog.accept());
  await signIn(page, 'console-platform');
  const workspaceId = await createWorkspace(page, 'Layer style ' + suffix, 'style-' + suffix);
  await assignAdmin(page, 'console-workspace');
  await registerLayer(page, layerId);
  await page.getByLabel('Discover layer', { exact: true }).check();
  await page.getByLabel('Query features', { exact: true }).check();
  await page.getByLabel('Edit features', { exact: true }).check();
  await page.getByRole('button', { name: 'Save grants' }).click();
  await expect(page.getByText('Grants saved.', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();

  const openSettings = async (identity: string) => {
    await signIn(page, identity);
    await expect(page.getByRole('heading', { name: 'Workspace overview' })).toBeVisible();
    const scope = page.getByRole('combobox', { name: 'Administration scope' });
    if (await scope.count()) await scope.selectOption(workspaceId);
    await page.getByRole('button', { name: 'Layers', exact: true }).click();
    await page.getByRole('row').filter({ hasText: layerId }).getByRole('button').click();
    await page.getByRole('button', { name: 'Layer settings', exact: true }).click();
    await expect(page.getByLabel('Layer ID')).toHaveValue(layerId);
  };
  await openSettings('console-workspace');
  await expect(page.getByLabel('Display name')).toHaveValue('Water meters');
  await page.getByLabel('Display name').fill('Water meters updated');
  await page.getByLabel('Description').fill('Verified metadata');
  await page.getByLabel('Colour').fill('#235678');
  await page.getByLabel('Opacity', { exact: true }).fill('0.45');
  await expect(page.getByRole('img', { name: /Point symbol, #235678, opacity 0.45/ })).toBeVisible();
  await page.getByRole('button', { name: 'Save settings' }).click();
  await expect(page.getByRole('status')).toContainText('Layer settings saved.');

  const path = `/api/v1/admin/workspaces/${workspaceId}/layers/${layerId}`;
  const headers = { Authorization: 'Bearer ' + token('console-workspace') };
  const response = await page.request.get(path, { headers, maxRedirects: 0 });
  expect(response.status()).toBe(200);
  const saved = await response.json();
  expect(saved.settings).toEqual({ title: 'Water meters updated', description: 'Verified metadata', color: '#235678', opacity: 0.45 });
  await page.getByLabel('Display name').fill('Stale local edit');
  const external = await page.request.put(path, {
    headers, data: { version: saved.version, settings: { ...saved.settings, title: 'Concurrent title' } }, maxRedirects: 0,
  });
  expect(external.status()).toBe(200);
  await page.getByRole('button', { name: 'Save settings' }).click();
  await expect(page.getByRole('alert')).toContainText('Reload the current settings');
  await expect(page.getByRole('button', { name: 'Save settings' })).toBeDisabled();
  await page.getByRole('button', { name: 'Reload settings' }).click();
  await expect(page.getByLabel('Display name')).toHaveValue('Concurrent title');
  await page.getByRole('button', { name: 'Back to layers' }).click();
  await expect(page.getByRole('row').filter({ hasText: layerId })).toContainText('Concurrent title');
  await page.getByRole('button', { name: 'Audit log' }).click();
  await expect(page.getByRole('row').filter({ hasText: 'workspace.layer.settings.updated' }).first()).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();

  await openSettings('console-workspace-reader');
  await expect(page.getByLabel('Display name')).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Save settings' })).toHaveCount(0);
  const latest = await external.json();
  expect((await page.request.put(path, {
    headers: { Authorization: 'Bearer ' + token('console-workspace-reader') },
    data: { version: latest.version, settings: { ...latest.settings, title: 'Denied write' } }, maxRedirects: 0,
  })).status()).toBe(403);
});
