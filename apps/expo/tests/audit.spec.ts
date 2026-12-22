import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { assignAdmin, createWorkspace, signIn, token } from './scenario';

test('platform and workspace audit show committed scoped activity, bounded pages and live revocation', async ({ page }) => {
  const suffix = randomUUID().slice(0, 8);
  page.on('dialog', dialog => dialog.accept());
  await signIn(page, 'console-platform');
  const workspace = await createWorkspace(page, 'Audit workspace ' + suffix, 'audit-' + suffix);
  await assignAdmin(page, 'console-workspace');
  const api = '/api/v1/admin';
  const get = (path: string, identity: string) => page.request.get(api + path, {
    headers: { Authorization: 'Bearer ' + token(identity) }, maxRedirects: 0,
  });
  const second = await page.request.post(api + '/workspaces', {
    headers: { Authorization: 'Bearer ' + token('console-platform') },
    data: { displayName: 'Unassigned audit scope', slug: 'audit-other-' + suffix }, maxRedirects: 0,
  });
  expect(second.status()).toBe(201);
  const otherWorkspace = (await second.json()).id as string;
  await page.getByRole('button', { name: 'Audit log' }).click();
  await expect(page.getByRole('heading', { name: 'Platform audit log' })).toBeVisible();
  await expect(page.getByRole('row').filter({ hasText: workspace }).first()).toBeVisible();
  const first = await get('/audit?limit=1', 'console-platform');
  expect(first.status()).toBe(200);
  const body = await first.json();
  expect(body.entries).toHaveLength(1);
  expect(typeof body.nextBefore).toBe('string');
  const next = await get('/audit?limit=1&before=' + body.nextBefore, 'console-platform');
  expect(next.status()).toBe(200);
  expect((await next.json()).entries[0].eventId).not.toBe(body.entries[0].eventId);
  expect((await get('/audit?limit=0', 'console-platform')).status()).toBe(400);
  expect((await get('/audit?before=9223372036854775808', 'console-platform')).status()).toBe(400);
  expect((await get('/audit', 'console-workspace')).status()).toBe(403);
  expect((await get('/audit', 'platform-writer')).status()).toBe(403);
  const other = await get('/workspaces/' + otherWorkspace + '/audit', 'console-workspace');
  expect(other.status()).toBe(403);
  const scoped = '/workspaces/' + workspace + '/audit';
  expect((await get(scoped, 'console-member')).status()).toBe(403);
  const valid = await get(scoped, 'console-workspace-reader');
  expect(valid.status()).toBe(200);
  expect((await valid.json()).entries.every((entry: { workspaceId: string }) => entry.workspaceId === workspace)).toBe(true);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await signIn(page, 'console-workspace-reader');
  await expect(page.getByRole('heading', { name: 'Workspace overview' })).toBeVisible();
  const scope = page.getByRole('combobox', { name: 'Administration scope' });
  if (await scope.count()) await scope.selectOption(workspace);
  await page.getByRole('button', { name: 'Audit log' }).click();
  await expect(page.getByRole('heading', { name: 'Workspace audit log' })).toBeVisible();
  await expect(page.getByRole('row').filter({ hasText: 'workspace.created' })).toBeVisible();
  // Revoke the very same identity from the platform; do not renew the reader token.
  const members = await get('/workspaces/' + workspace + '/members', 'console-platform');
  const assignment = (await members.json()).members.find((entry: { subject: string }) => entry.subject === 'console-workspace');
  const revoked = await page.request.delete(api + '/workspaces/' + workspace + '/members/' + assignment.id, {
    headers: { Authorization: 'Bearer ' + token('console-platform') }, maxRedirects: 0,
  });
  expect(revoked.status()).toBe(204);
  expect((await get(scoped, 'console-workspace-reader')).status()).toBe(403);
  await page.getByRole('button', { name: 'Refresh events' }).click();
  await expect(page.getByRole('alert')).toContainText('Access denied');
  await expect(page.getByRole('row').filter({ hasText: 'workspace.created' })).toHaveCount(0);
});
