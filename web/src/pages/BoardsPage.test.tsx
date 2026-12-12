import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import { sampleBoard } from '../test/fixtures'
import { renderApp } from '../test/render'
import { server } from '../test/server'

describe('BoardsPage', () => {
  it('lists the boards as links', async () => {
    server.use(http.get('*/api/boards', () => HttpResponse.json([{ id: 'b1', name: 'Website relaunch' }])))

    renderApp('/')

    expect(await screen.findByRole('link', { name: 'Website relaunch' })).toHaveAttribute('href', '/boards/b1')
  })

  it('invites to create a board when there are none', async () => {
    server.use(http.get('*/api/boards', () => HttpResponse.json([])))

    renderApp('/')

    expect(await screen.findByText('No boards yet. Create one to start planning.')).toBeInTheDocument()
  })

  it('shows the API error when the boards cannot be loaded', async () => {
    server.use(
      http.get('*/api/boards', () =>
        HttpResponse.json({ title: 'Server error', detail: 'Database unavailable' }, { status: 500 }),
      ),
    )

    renderApp('/')

    expect(await screen.findByRole('alert')).toHaveTextContent('Database unavailable')
  })

  it('creates a board and opens it', async () => {
    let createdName: string | undefined
    server.use(
      http.get('*/api/boards', () => HttpResponse.json([])),
      http.post('*/api/boards', async ({ request }) => {
        createdName = ((await request.json()) as { name: string }).name
        return HttpResponse.json({ ...sampleBoard(), name: createdName }, { status: 201 })
      }),
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
    )
    const user = userEvent.setup()
    renderApp('/')

    await user.click(await screen.findByRole('button', { name: 'Create a board' }))
    await user.type(screen.getByRole('textbox', { name: 'Board name' }), 'Sprint 12{Enter}')

    expect(await screen.findByRole('heading', { level: 1, name: 'Sprint 12' })).toBeInTheDocument()
    expect(createdName).toBe('Sprint 12')
  })

  it('does not send an empty board name', async () => {
    server.use(http.get('*/api/boards', () => HttpResponse.json([])))
    const user = userEvent.setup()
    renderApp('/')

    await user.click(await screen.findByRole('button', { name: 'Create a board' }))
    await user.click(screen.getByRole('button', { name: 'Create board' }))

    expect(screen.getByRole('alert')).toHaveTextContent("Board name can't be empty.")
  })
})
