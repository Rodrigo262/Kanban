import { expect, test } from '@playwright/test'
import { apiAs, boardPage, createSharedBoard, dragTo, register } from './kanban'

// Optimistic locking seen from the UI: Bea moves a card that Ana already moved, with the
// version she still has. The API answers 409, the card goes back and the board catches up.
test('moving a card someone else moved first shows their change', async ({ browser, baseURL }) => {
  const anaContext = await browser.newContext({ baseURL })
  const beaContext = await browser.newContext({ baseURL })
  const ana = await register(anaContext, 'Ana')
  const bea = await register(beaContext, 'Bea')
  const board = await createSharedBoard(anaContext.request, ana, bea, {
    'To do': ['Plan the sprint'],
    Doing: [],
    Done: [],
  })

  // Bea gets no live updates, so her page keeps showing the old place and version.
  await beaContext.route('**/hubs/**', (route) => route.abort())
  const page = await beaContext.newPage()
  const beaBoard = boardPage(page)
  await beaBoard.open(board.id)
  await expect(beaBoard.card('To do', 'Plan the sprint')).toContainText('v1')

  const card = board.cards['Plan the sprint']
  await apiAs(anaContext.request, ana).post(`/boards/${board.id}/cards/${card.id}/move`, {
    columnId: board.columns.Done,
    position: 0,
    version: card.version,
  })

  await dragTo(page, beaBoard.card('To do', 'Plan the sprint'), beaBoard.column('Doing').getByRole('list'))

  await expect(page.getByRole('status').filter({ hasText: 'Someone else moved this card first' })).toBeVisible()
  await expect(beaBoard.card('Done', 'Plan the sprint')).toContainText('v2')
  await expect(beaBoard.column('Doing').getByRole('button', { name: 'Plan the sprint' })).toHaveCount(0)

  await anaContext.close()
  await beaContext.close()
})
