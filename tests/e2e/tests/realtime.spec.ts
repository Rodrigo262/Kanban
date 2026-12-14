import { expect, test } from '@playwright/test'
import { boardPage, createSharedBoard, dragTo, register } from './kanban'

// The scenario of the demo: two people with the same board open in two browsers.
test('a card moved in one browser moves in the other', async ({ browser, baseURL }) => {
  const anaContext = await browser.newContext({ baseURL })
  const beaContext = await browser.newContext({ baseURL })
  const ana = await register(anaContext, 'Ana')
  const bea = await register(beaContext, 'Bea')
  const board = await createSharedBoard(anaContext.request, ana, bea, {
    'To do': ['Write the release notes', 'Fix the login bug'],
    Done: [],
  })

  const anaPage = await anaContext.newPage()
  const bePage = await beaContext.newPage()
  const anaBoard = boardPage(anaPage)
  const beaBoard = boardPage(bePage)
  await anaBoard.open(board.id)
  await beaBoard.open(board.id)
  await expect(anaBoard.live).toHaveText('Live')
  await expect(beaBoard.live).toHaveText('Live')

  await test.step('Ana drags a card to Done', async () => {
    await dragTo(anaPage, anaBoard.card('To do', 'Write the release notes'), anaBoard.column('Done').getByRole('list'))
    await expect(anaBoard.card('Done', 'Write the release notes')).toBeVisible()
  })

  await test.step('Bea sees it move without reloading', async () => {
    await expect(beaBoard.card('Done', 'Write the release notes')).toBeVisible()
    await expect(beaBoard.card('To do', 'Write the release notes')).toHaveCount(0)
    await expect(beaBoard.card('Done', 'Write the release notes')).toContainText('v2')
    await expect(beaBoard.activity).toContainText('Ana moved “Write the release notes”')
  })

  await test.step('A card Bea adds appears for Ana', async () => {
    await beaBoard.column('To do').getByRole('button', { name: 'Add a card' }).click()
    await bePage.getByLabel('Card title').fill('Update the screenshots')
    await bePage.getByRole('button', { name: 'Add card' }).click()
    await expect(anaBoard.card('To do', 'Update the screenshots')).toBeVisible()
  })

  await anaContext.close()
  await beaContext.close()
})
