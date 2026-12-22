import { expect, test, type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { assignAdmin, createWorkspace, registerLayer, signIn, token } from './scenario';

async function inspect(page: Page, path: string, identity: string) {
  return page.request.get(path, { headers: { Authorization: 'Bearer ' + token(identity) }, maxRedirects: 0 });
}

async function saveGrants(page: Page) {
  await page.getByRole('button', { name: 'Save grants' }).click();
  await expect(page.getByText('Grants saved.', { exact: true })).toBeVisible();
}

async function openWorkspace(page: Page, workspaceId: string, name: string) {
  await expect(page.getByRole('heading', { name: 'Workspace overview' })).toBeVisible();
  const scope = page.getByRole('combobox', { name: 'Administration scope' });
  if (await scope.count()) await scope.selectOption(workspaceId);
  await page.getByRole('button', { name: 'Members & access' }).click();
  await expect(page.getByText('Directory identities assigned to ' + name, { exact: true })).toBeVisible();
}

test('delegated access is bounded by the selected workspace, exact layer and live grants', async ({ page }) => {
  const suffix = randomUUID();
  const name = 'Utility network ' + suffix.slice(0, 8);
  const layerId = 'stations-' + suffix;
  const otherName = 'Protected district ' + suffix.slice(0, 8);
  page.on('dialog', dialog => dialog.accept());
  await signIn(page, 'console-platform');
  const otherId = await createWorkspace(page, otherName, 'district-' + suffix);
  await page.getByRole('button', { name: 'Workspaces', exact: true }).click();
  const workspaceId = await createWorkspace(page, name, 'utility-' + suffix);
  await assignAdmin(page, 'console-workspace');
  await registerLayer(page, layerId);
  await page.getByLabel('Discover layer', { exact: true }).check();
  await page.getByLabel('Query features', { exact: true }).check();
  await page.getByLabel('Edit features', { exact: true }).check();
  await saveGrants(page);
  await page.getByRole('button', { name: 'Sign out' }).click();

  await signIn(page, 'console-workspace');
  await openWorkspace(page, workspaceId, name);
  await expect(page.getByText(otherName, { exact: false })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Platform access' })).toHaveCount(0);
  const crossWorkspace = await inspect(page, '/api/v1/admin/workspaces/' + otherId + '/members', 'console-workspace');
  expect(crossWorkspace.status()).toBe(403);
  const directory = await inspect(page, '/api/v1/admin/workspaces', 'console-workspace');
  expect(directory.status()).toBe(403);

  await page.getByRole('button', { name: 'Add member' }).click();
  await page.getByLabel('Issuer URL').fill('https://opengeoforge-ci.invalid');
  await page.getByLabel('Account subject').fill('console-member');
  const memberCreated = page.waitForResponse(response => response.request().method() === 'POST' &&
    response.url().endsWith('/workspaces/' + workspaceId + '/members'));
  await page.getByRole('button', { name: 'Save member' }).click();
  const member = await (await memberCreated).json();
  await expect(page.getByRole('button', { name: 'console-member', exact: true })).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Layer', exact: true })).toHaveValue(layerId);
  await expect(page.getByLabel('Render on map', { exact: true })).toBeDisabled();
  const grantPath = '/api/v1/admin/workspaces/' + workspaceId + '/layers/' + layerId + '/grants/' + member.id;
  const missingAuthority = await page.request.put(grantPath + '/render', {
    headers: { Authorization: 'Bearer ' + token('console-workspace') }, maxRedirects: 0,
  });
  expect(missingAuthority.status()).toBe(403);
  await page.getByLabel('Discover layer', { exact: true }).check();
  await page.getByLabel('Query features', { exact: true }).check();
  await saveGrants(page);

  const permissions = '/api/v1/workspace-layers/' + layerId + '/permissions';
  const granted = await inspect(page, permissions, 'console-member');
  expect(granted.status()).toBe(200);
  expect(await granted.json()).toMatchObject({
    workspaceId, permissions: { discover: true, query: true, render: false, edit: false },
  });
  const denied = await inspect(page, '/api/v1/admin/context', 'console-member');
  expect(denied.status()).toBe(403);

  await page.getByRole('button', { name: 'Layers', exact: true }).click();
  await expect(page.getByRole('row').filter({ hasText: layerId })).toContainText('Draft');
  await page.getByRole('button', { name: 'Publish metadata' }).click();
  await expect(page.getByRole('row').filter({ hasText: layerId })).toContainText('Published');
  const metadata = await inspect(page, '/api/v1/layers/' + layerId, 'console-member');
  expect(metadata.status()).toBe(200);
  await page.getByRole('button', { name: 'Withdraw metadata' }).click();
  await expect(page.getByRole('row').filter({ hasText: layerId })).toContainText('Draft');

  await page.getByRole('button', { name: 'Members & access' }).click();
  await page.getByRole('button', { name: 'console-member', exact: true }).click();
  await page.getByLabel('Query features', { exact: true }).uncheck();
  await saveGrants(page);
  const revoked = await inspect(page, permissions, 'console-member');
  expect(await revoked.json()).toMatchObject({ workspaceId, permissions: { discover: true, query: false } });
  await page.getByRole('button', { name: 'Remove member' }).click();
  await expect(page.getByText('Member and layer grants removed.')).toBeVisible();
  expect((await inspect(page, permissions, 'console-member')).status()).toBe(403);

  await page.getByRole('button', { name: 'Sign out' }).click();
  await signIn(page, 'console-workspace-reader');
  await openWorkspace(page, workspaceId, name);
  await expect(page.getByRole('button', { name: 'Add member' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Layers', exact: true }).click();
  await expect(page.getByRole('row').filter({ hasText: layerId })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Publish metadata' })).toHaveCount(0);
});

test('ordinary members get an explicit denial and can change accounts', async ({ page }) => {
  await signIn(page, 'console-member');
  await expect(page.getByRole('alert')).toContainText('Access denied');
  await expect(page.getByRole('navigation')).toHaveCount(0);
  await page.getByRole('button', { name: 'Change account' }).click();
  await expect(page.getByLabel('Access token')).toBeEmpty();
});
