import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import type { Board, Card } from '../api/types'
import { bea, sampleBoard } from '../test/fixtures'
import { renderApp } from '../test/render'
import { server } from '../test/server'

const people = () => screen.getByRole('complementary', { name: 'People' })

/** A board whose card "a" is held in a variable the handlers change, like the real API would. */
function boardApi(initial: Board = sampleBoard()) {
  let board = initial
  const setCard = (card: Card) => {
    board = {
      ...board,
      columns: board.columns.map((c) => ({ ...c, cards: c.cards.map((x) => (x.id === card.id ? card : x)) })),
    }
  }
  const cardA = () => board.columns[0]!.cards[0]!
  server.use(http.get('*/api/boards/b1', () => HttpResponse.json(board)))
  return { setCard, cardA }
}

describe('board people', () => {
  it('lists the members and lets the owner add someone by email', async () => {
    boardApi()
    server.use(
      http.post('*/api/boards/b1/members', () =>
        HttpResponse.json({ userId: 'u-cai', displayName: 'Cai', email: 'cai@example.com', role: 'Member' }, { status: 201 }),
      ),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })
    expect(within(people()).getByText('(you)')).toBeInTheDocument()
    await user.click(within(people()).getByRole('button', { name: 'Add a person' }))
    await user.type(within(people()).getByRole('textbox', { name: 'Email of the person to add' }), 'cai@example.com{Enter}')

    expect(await within(people()).findByText('Cai')).toBeInTheDocument()
    expect(within(people()).getByRole('button', { name: 'Remove Cai' })).toBeInTheDocument()
  })

  it('shows why a person could not be added', async () => {
    boardApi()
    server.use(
      http.post('*/api/boards/b1/members', () =>
        HttpResponse.json({ title: 'Not found', detail: 'No user has the email nobody@example.com.' }, { status: 404 }),
      ),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await user.click(await within(await screen.findByRole('complementary', { name: 'People' })).findByRole('button', { name: 'Add a person' }))
    await user.type(within(people()).getByRole('textbox', { name: 'Email of the person to add' }), 'nobody@example.com{Enter}')

    expect(await within(people()).findByRole('alert')).toHaveTextContent('No user has the email nobody@example.com.')
  })

  it('does not offer to add or remove people to a member who is not the owner', async () => {
    boardApi({ ...sampleBoard(), role: 'Member' })
    renderApp('/boards/b1')

    await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })
    expect(within(people()).queryByRole('button', { name: 'Add a person' })).not.toBeInTheDocument()
    expect(within(people()).queryByRole('button', { name: /^Remove/ })).not.toBeInTheDocument()
    expect(within(people()).getByRole('button', { name: 'Leave the board' })).toBeInTheDocument()
  })
})

describe('card detail', () => {
  it('opens a card, assigns it and shows the assignee on the card', async () => {
    const api = boardApi()
    server.use(
      http.post('*/api/boards/b1/cards/a/assign', async ({ request }) => {
        const body = (await request.json()) as { assigneeId: string | null; version: number }
        if (body.version !== api.cardA().version) return HttpResponse.json({ title: 'Conflict' }, { status: 409 })
        const card = { ...api.cardA(), assigneeId: body.assigneeId, version: body.version + 1 }
        api.setCard(card)
        return HttpResponse.json(card)
      }),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await user.click(await screen.findByRole('button', { name: 'Card a' }))
    const dialog = screen.getByRole('dialog', { name: 'Card in To do' })
    await user.selectOptions(within(dialog).getByLabelText('Assigned to'), bea.displayName)
    await user.click(within(dialog).getByRole('button', { name: 'Close' }))

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(await screen.findByRole('img', { name: 'Assigned to Bea' })).toBeInTheDocument()
  })

  it('opens with Enter from the keyboard and closes with Escape', async () => {
    boardApi()
    const user = userEvent.setup()
    renderApp('/boards/b1')

    const card = await screen.findByRole('button', { name: 'Card b' })
    card.focus()
    await user.keyboard('{Enter}')
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    expect(screen.getByLabelText('Title')).toHaveFocus()

    await user.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(card).toHaveFocus()
  })

  it('saves the title and notes with the version the user saw', async () => {
    const api = boardApi()
    let sent: unknown
    server.use(
      http.put('*/api/boards/b1/cards/a', async ({ request }) => {
        sent = await request.json()
        const card = { ...api.cardA(), ...(sent as object), version: api.cardA().version + 1 }
        api.setCard(card)
        return HttpResponse.json(card)
      }),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await user.click(await screen.findByRole('button', { name: 'Card a' }))
    const dialog = screen.getByRole('dialog')
    await user.clear(within(dialog).getByLabelText('Title'))
    await user.type(within(dialog).getByLabelText('Title'), 'Sign-in page')
    await user.type(within(dialog).getByLabelText('Notes'), 'With refresh tokens')
    await user.click(within(dialog).getByRole('button', { name: 'Save changes' }))

    expect(await within(dialog).findByRole('status')).toHaveTextContent('Saved.')
    expect(sent).toEqual({ title: 'Sign-in page', description: 'With refresh tokens', version: 1 })
    expect(screen.getByRole('button', { name: 'Sign-in page' })).toBeInTheDocument()
  })

  it('on a 409 shows the other person’s version instead of overwriting it', async () => {
    const api = boardApi()
    server.use(
      http.put('*/api/boards/b1/cards/a', () => {
        // Bea renamed the card a moment earlier.
        api.setCard({ ...api.cardA(), title: 'Renamed by Bea', version: 2 })
        return HttpResponse.json(
          { title: 'Conflict', detail: 'The card was changed by someone else.', currentVersion: 2 },
          { status: 409 },
        )
      }),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    await user.click(await screen.findByRole('button', { name: 'Card a' }))
    const dialog = screen.getByRole('dialog')
    await user.clear(within(dialog).getByLabelText('Title'))
    await user.type(within(dialog).getByLabelText('Title'), 'My title')
    await user.click(within(dialog).getByRole('button', { name: 'Save changes' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Someone else changed this card')
    expect(await within(dialog).findByDisplayValue('Renamed by Bea')).toBeInTheDocument()
  })
})
