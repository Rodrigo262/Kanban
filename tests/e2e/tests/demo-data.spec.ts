import { expect, test } from '@playwright/test'

// The example data that `docker compose up` loads (tools/seed/seed.mjs).
test('the demo account sees the example board, shared with Bea', async ({ page }) => {
  await page.goto('/login')
  await page.getByLabel('Email').fill('ana@example.com')
  await page.getByLabel('Password').fill('kanban-demo')
  await page.getByRole('button', { name: 'Sign in' }).click()

  await page.getByRole('link', { name: 'Website relaunch' }).click()

  for (const column of ['To do', 'Doing', 'Review', 'Done'])
    await expect(page.getByRole('heading', { level: 2, name: column })).toBeVisible()
  await expect(page.getByRole('region', { name: 'Doing' }).getByRole('button', { name: 'New navigation bar' })).toBeVisible()
  await expect(page.getByRole('complementary', { name: 'People' })).toContainText('Bea Romero')
})
