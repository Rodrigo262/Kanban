import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import { card, sampleBoard } from '../test/fixtures'
import { renderApp } from '../test/render'
import { server } from '../test/server'

const column = (name: string) => screen.getByRole('region', { name })

describe('BoardPage', () => {
  it('shows the columns with their cards in order', async () => {
    server.use(http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())))

    renderApp('/boards/b1')

    expect(await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })).toBeInTheDocument()
    const cards = within(column('To do')).getAllByRole('heading', { level: 3 })
    expect(cards.map((c) => c.textContent)).toEqual(['Card a', 'Card b', 'Card c'])
    expect(within(column('Done')).queryAllByRole('heading', { level: 3 })).toHaveLength(0)
  })

  it('adds a card at the end of a column and closes the form', async () => {
    server.use(
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
      http.post('*/api/boards/b1/columns/done/cards', async ({ request }) => {
        const { title } = (await request.json()) as { title: string }
        return HttpResponse.json({ ...card('n', 'done', 0), title }, { status: 201 })
      }),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })
    await user.click(within(column('Done')).getByRole('button', { name: 'Add a card' }))
    await user.type(within(column('Done')).getByRole('textbox', { name: 'Card title' }), 'Cookie banner{Enter}')

    expect(await within(column('Done')).findByRole('heading', { level: 3, name: 'Cookie banner' })).toBeInTheDocument()
    expect(within(column('Done')).queryByRole('textbox', { name: 'Card title' })).not.toBeInTheDocument()
    expect(within(column('Done')).getByRole('button', { name: 'Add a card' })).toBeInTheDocument()
  })

  it('shows the API validation message when a card cannot be added', async () => {
    server.use(
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
      http.post('*/api/boards/b1/columns/todo/cards', () =>
        HttpResponse.json({ title: 'Invalid request', detail: 'Card title must be at most 200 characters.' }, { status: 400 }),
      ),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })
    await user.click(within(column('To do')).getByRole('button', { name: 'Add a card' }))
    await user.type(within(column('To do')).getByRole('textbox', { name: 'Card title' }), 'Too long{Enter}')

    expect(await within(column('To do')).findByRole('alert')).toHaveTextContent('Card title must be at most 200 characters.')
    expect(within(column('To do')).getByRole('textbox', { name: 'Card title' })).toHaveValue('Too long')
  })

  it('adds a column after the last one', async () => {
    server.use(
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
      http.post('*/api/boards/b1/columns', () =>
        HttpResponse.json({ id: 'doing', title: 'Doing', position: 2, cards: [] }, { status: 201 }),
      ),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await user.click(await screen.findByRole('button', { name: 'Add a column' }))
    await user.type(screen.getByRole('textbox', { name: 'Column title' }), 'Doing{Enter}')

    await screen.findByRole('region', { name: 'Doing' })
    const columns = screen.getAllByRole('region').map((r) => within(r).getByRole('heading', { level: 2 }).textContent)
    expect(columns).toEqual(['To do', 'Done', 'Doing'])
  })

  it('shows a not found message for an unknown board', async () => {
    server.use(
      http.get('*/api/boards/missing', () =>
        HttpResponse.json({ title: 'Not found', detail: "Board 'missing' was not found." }, { status: 404 }),
      ),
    )

    renderApp('/boards/missing')

    expect(await screen.findByRole('alert')).toHaveTextContent("Board 'missing' was not found.")
  })
})
