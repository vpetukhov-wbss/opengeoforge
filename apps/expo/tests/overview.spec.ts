import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { assignAdmin, createWorkspace, registerLayer, signIn, token } from './scenario';

test('workspace overview shows scoped live data and clears it after revocation', async ({ page }) => {
  const suffix = randomUUID().slice(0, 8);
  const name = 'Overview ' + suffix;
  page.on('dialog', dialog => dialog.accept());
  await signIn(page, 'console-platform');
  const workspaceId = await createWorkspace(page, name, 'overview-' + suffix);
  await assignAdmin(page, 'console-workspace');
  await registerLayer(page, 'overview-layer-' + suffix);
  await page.getByLabel('Discover layer', { exact: true }).check();
  await page.getByRole('button', { name: 'Save grants' }).click();
  await expect(page.getByText('Grants saved.', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Workspaces', exact: true }).click();
  const otherId = await createWorkspace(page, 'Empty ' + suffix, 'overview-empty-' + suffix);
  await assignAdmin(page, 'console-workspace');
  await page.getByRole('button', { name: 'Sign out' }).click();

  await signIn(page, 'console-workspace-reader');
  await expect(page.getByRole('heading', { name: 'Workspace overview' })).toBeVisible();
  const scope = page.getByRole('combobox', { name: 'Administration scope' });
  await scope.selectOption(workspaceId);
  const catalogue = page.getByRole('region', { name: 'Layer catalogue preview' });
  const published = page.getByRole('region', { name: 'Published layers', exact: true });
  const members = page.getByRole('region', { name: 'Members', exact: true });
  await expect(published).toContainText('1 draft');
  await expect(members).toContainText('1 administrator');
  await expect(catalogue.getByRole('button', { name: 'Water meters' })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Imports in progress' })).toContainText('Job data not available');
  await expect(page.getByRole('region', { name: 'Ready for review' })).toContainText('Staged review not available');
  await expect(catalogue.getByLabel('Feature count unavailable')).toBeVisible();
  await expect(page.getByRole('region', { name: 'Recent workspace activity' })).toContainText('workspace.layer.registered');

  await catalogue.getByRole('button', { name: 'Water meters' }).click();
  await expect(page.getByRole('heading', { name: 'Layer catalogue' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Water meters' })).toBeVisible();
  await page.getByRole('button', { name: 'Overview', exact: true }).click();
  await page.getByRole('button', { name: 'View audit' }).click();
  await expect(page.getByRole('heading', { name: 'Workspace audit log' })).toBeVisible();
  await page.getByRole('button', { name: 'Overview', exact: true }).click();

  await scope.selectOption(otherId);
  await expect(catalogue).toContainText('No visible layers in this workspace.');
  await expect(catalogue.getByRole('button', { name: 'Water meters' })).toHaveCount(0);
  await expect(members).toContainText('1 administrator');
  await scope.selectOption(workspaceId);
  await expect(catalogue.getByRole('button', { name: 'Water meters' })).toBeVisible();

  const path = '/api/v1/admin/workspaces/' + workspaceId + '/members';
  const headers = { Authorization: 'Bearer ' + token('console-platform') };
  const assignments = await page.request.get(path, { headers, maxRedirects: 0 });
  expect(assignments.status()).toBe(200);
  const assignment = (await assignments.json()).members.find((entry: { subject: string }) => entry.subject === 'console-workspace');
  const revoked = await page.request.delete(path + '/' + assignment.id, { headers, maxRedirects: 0 });
  expect(revoked.status()).toBe(204);
  await page.getByRole('button', { name: 'Refresh overview' }).click();
  await expect(page.getByRole('alert')).toContainText('Access denied');
  await expect(catalogue).toHaveCount(0);
  await expect(members).toHaveCount(0);
  await expect(page.getByRole('region', { name: 'Recent workspace activity' })).toHaveCount(0);
});
