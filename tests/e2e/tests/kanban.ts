import { expect, type APIRequestContext, type BrowserContext, type Locator, type Page } from '@playwright/test'

export const password = 'e2e-password'

export interface Person {
  id: string
  email: string
  displayName: string
  token: string
}

/** A fresh address per run, so the tests never depend on what is already in the database. */
export function uniqueEmail(name: string) {
  return `${name}.${Date.now()}.${Math.random().toString(36).slice(2, 8)}@e2e.test`
}

/**
 * Creates an account with the context's own request client: it shares the browser's cookies,
 * so the refresh cookie set here signs the pages of this context in when they load.
 */
export async function register(context: BrowserContext, displayName: string): Promise<Person> {
  const email = uniqueEmail(displayName.toLowerCase())
  const response = await context.request.post('/api/auth/register', { data: { email, password, displayName } })
  expect(response.status(), await response.text()).toBe(201)
  const auth = await response.json()
  return { id: auth.user.id, email, displayName, token: auth.accessToken }
}

/** Calls the API as `person`, through the same gateway the web app uses. */
export function apiAs(request: APIRequestContext, person: Person) {
  const headers = { Authorization: `Bearer ${person.token}` }
  const call = async (method: 'get' | 'post' | 'put', path: string, data?: unknown) => {
    const response = await request[method](`/api${path}`, { headers, data })
    expect(response.ok(), `${method.toUpperCase()} ${path}: ${response.status()} ${await response.text()}`).toBe(true)
    return response.json()
  }
  return {
    get: (path: string) => call('get', path),
    post: (path: string, data: unknown) => call('post', path, data),
  }
}

export interface SharedBoard {
  id: string
  columns: Record<string, string>
  cards: Record<string, { id: string; version: number }>
}

/** A board owned by `owner`, shared with `member`, with the given columns and cards. */
export async function createSharedBoard(
  request: APIRequestContext,
  owner: Person,
  member: Person,
  layout: Record<string, string[]>,
): Promise<SharedBoard> {
  const api = apiAs(request, owner)
  const board = await api.post('/boards', { name: `E2E board ${Date.now()}` })

  // Boards.Api learns about new accounts from an event, so the member may need a moment.
  await expect(async () => {
    const response = await request.post(`/api/boards/${board.id}/members`, {
      headers: { Authorization: `Bearer ${owner.token}` },
      data: { email: member.email },
    })
    expect(response.status()).toBe(201)
  }).toPass({ timeout: 15_000 })

  const shared: SharedBoard = { id: board.id, columns: {}, cards: {} }
  for (const [title, cards] of Object.entries(layout)) {
    const column = await api.post(`/boards/${board.id}/columns`, { title })
    shared.columns[title] = column.id
    for (const cardTitle of cards) {
      const card = await api.post(`/boards/${board.id}/columns/${column.id}/cards`, { title: cardTitle })
      shared.cards[cardTitle] = { id: card.id, version: card.version }
    }
  }
  return shared
}

/** The page objects of the board screen, found the way a person would find them. */
export function boardPage(page: Page) {
  const column = (title: string) => page.getByRole('region', { name: title })
  return {
    column,
    card: (columnTitle: string, cardTitle: string) => column(columnTitle).getByRole('button', { name: cardTitle }),
    activity: page.getByRole('list', { name: 'Latest changes' }),
    live: page.getByRole('complementary', { name: 'Activity' }).getByRole('status'),
    async open(boardId: string) {
      await page.goto(`/boards/${boardId}`)
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(/E2E board/)
    },
  }
}

/**
 * Drags with a real pointer: press, move in small steps (dnd-kit starts a drag after 5 px
 * and tracks the pointer), then release over the target.
 */
export async function dragTo(page: Page, source: Locator, target: Locator) {
  const from = (await source.boundingBox())!
  const to = (await target.boundingBox())!
  const start = { x: from.x + from.width / 2, y: from.y + from.height / 2 }
  const end = { x: to.x + to.width / 2, y: to.y + Math.min(to.height / 2, 40) }

  await page.mouse.move(start.x, start.y)
  await page.mouse.down()
  await page.mouse.move(start.x + 10, start.y + 10, { steps: 5 })
  await page.mouse.move(end.x, end.y, { steps: 20 })
  await page.mouse.move(end.x, end.y + 2, { steps: 2 })
  await page.mouse.up()
}
