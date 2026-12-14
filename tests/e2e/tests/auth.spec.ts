import { expect, test } from '@playwright/test'
import { password, uniqueEmail } from './kanban'

test('signs up, keeps the session on reload, signs out and back in', async ({ page }) => {
  const email = uniqueEmail('carla')

  await page.goto('/')
  await expect(page).toHaveURL(/\/login$/)

  await page.getByRole('link', { name: 'Create an account' }).click()
  await page.getByLabel('Name').fill('Carla')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Create account' }).click()

  await expect(page.getByRole('heading', { name: 'Boards' })).toBeVisible()
  await expect(page.getByText('No boards yet.')).toBeVisible()

  // The access token lives in memory only; the refresh cookie brings the session back.
  await page.reload()
  await expect(page.getByText('Carla')).toBeVisible()

  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page).toHaveURL(/\/login$/)

  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill('not-the-password')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toHaveText('The email or the password is not correct.')

  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Boards' })).toBeVisible()
})
