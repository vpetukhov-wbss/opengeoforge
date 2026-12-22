import { expect, type Page } from '@playwright/test';
import { readFileSync } from 'node:fs';

export function token(name: string) {
  const path = process.env.OGF_TEST_TOKENS;
  if (!path || !process.env.COMPOSE_PROJECT_NAME?.startsWith('opengeoforge-ci-')) {
    throw new Error('Use an isolated CI stack with disposable test identities.');
  }
  const credentials: Record<string, string> = JSON.parse(readFileSync(path, 'utf8'));
  const value = credentials[name];
  if (!value) throw new Error('Missing CI identity');
  return value;
}

export async function signIn(page: Page, name: string) {
  await page.goto('/admin');
  await page.getByLabel('Access token').fill(token(name));
  await page.getByRole('button', { name: 'Sign in' }).click();
}

export async function createWorkspace(page: Page, name: string, slug: string) {
  await page.getByRole('button', { name: 'Workspaces', exact: true }).click();
  await page.getByRole('button', { name: 'Create workspace' }).click();
  await page.getByLabel('Workspace name').fill(name);
  await page.getByLabel('Workspace slug').fill(slug);
  const created = page.waitForResponse(response => response.url().endsWith('/api/v1/admin/workspaces') &&
    response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Create workspace' }).click();
  const response = await created;
  expect(response.status()).toBe(201);
  await expect(page.getByRole('heading', { name: 'Assign Workspace Admin' })).toBeVisible();
  return (await response.json()).id as string;
}

export async function assignAdmin(page: Page, subject: string) {
  await page.getByLabel('Issuer URL').fill('https://opengeoforge-ci.invalid');
  await page.getByLabel('Account subject').fill(subject);
  await page.getByRole('button', { name: 'Save assignment' }).click();
  await expect(page.getByRole('button', { name: subject, exact: true })).toBeVisible();
}

export async function registerLayer(page: Page, layerId: string) {
  await page.getByText('Register layer', { exact: true }).click();
  await page.getByLabel('Layer ID', { exact: true }).fill(layerId);
  await page.getByLabel('Layer title').fill('Water meters');
  await page.getByLabel('West').fill('23');
  await page.getByLabel('South').fill('42');
  await page.getByLabel('East').fill('24');
  await page.getByLabel('North').fill('43');
  await page.getByLabel('License').fill('CC0-1.0');
  await page.getByLabel('Source URL').fill('https://data.example.invalid/meters');
  await page.getByRole('button', { name: 'Register draft' }).click();
  await expect(page.getByText('Draft registered.', { exact: false })).toBeVisible();
}
