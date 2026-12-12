import { render, screen } from '@testing-library/react'
import { http, HttpResponse } from 'msw/http'
import { describe, expect, it } from 'vitest'
import type { ActivityEntry } from '../api/types'
import { createTestQueryClient, wrapperFor } from '../test/render'
import { server } from '../test/server'
import { ActivityPanel } from './ActivityPanel'

const entry = (summary: string, secondsAgo: number): ActivityEntry => ({
  id: crypto.randomUUID(),
  type: 'CardMoved',
  summary,
  cardId: null,
  occurredAt: new Date(Date.now() - secondsAgo * 1000).toISOString(),
})

function renderPanel(status: 'live' | 'connecting' | 'offline' = 'live') {
  const Wrapper = wrapperFor(createTestQueryClient())
  return render(
    <Wrapper>
      <ActivityPanel boardId="b1" status={status} />
    </Wrapper>,
  )
}

describe('ActivityPanel', () => {
  it('lists the latest changes, newest first, with how long ago they happened', async () => {
    server.use(
      http.get('*/api/activity/boards/b1', () =>
        HttpResponse.json([entry('“Login” moved from To do to Done', 5), entry('“Login” added to To do', 180)]),
      ),
    )

    renderPanel()

    const items = await screen.findAllByRole('listitem')
    expect(items.map((i) => i.textContent)).toEqual([
      '“Login” moved from To do to Donejust now',
      '“Login” added to To do3 minutes ago',
    ])
  })

  it('explains what will appear when there is no activity yet', async () => {
    renderPanel()

    expect(await screen.findByText('Changes to this board will appear here.')).toBeInTheDocument()
  })

  it.each([
    ['live', 'Live'],
    ['connecting', 'Connecting…'],
    ['offline', 'Offline, reload to reconnect'],
  ] as const)('shows the %s connection state', (status, text) => {
    renderPanel(status)

    expect(screen.getByRole('status')).toHaveTextContent(text)
  })
})
