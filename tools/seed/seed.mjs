// Example data for the demo: two people sharing one board with a few cards.
// Goes through the gateway like the web app does, so every change publishes its event and the
// activity panel, the emails in Mailpit and the RabbitMQ queues have something to show.
// Safe to run again: it signs in when the accounts exist and stops if the board is already there.
//
//   GATEWAY_URL=http://localhost:5100 node tools/seed/seed.mjs

const gateway = process.env.GATEWAY_URL ?? 'http://localhost:5100'
const password = process.env.DEMO_PASSWORD ?? 'kanban-demo'
const boardName = 'Website relaunch'

const people = {
  ana: { displayName: 'Ana García', email: 'ana@example.com' },
  bea: { displayName: 'Bea Romero', email: 'bea@example.com' },
}

const columns = {
  'To do': [
    { title: 'Write the pricing page copy', description: 'Three plans, monthly and yearly. Check the numbers with sales.', assignee: 'bea' },
    { title: 'Pick the photos for the hero', assignee: 'ana' },
    { title: 'Set up redirects from the old URLs' },
  ],
  Doing: [
    { title: 'New navigation bar', description: 'Keep it under five items. Mobile first.', assignee: 'ana' },
    { title: 'Contact form with spam protection', assignee: 'bea' },
  ],
  Review: [{ title: 'Accessibility pass on the home page', description: 'Contrast, focus order and alt texts.' }],
  Done: [{ title: 'Choose the fonts' }, { title: 'Agree on the launch date', description: 'Monday 1 February.' }],
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))

async function call(path, { method = 'GET', body, token } = {}) {
  const headers = {}
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`
  const response = await fetch(`${gateway}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const text = await response.text()
  return { status: response.status, data: text ? JSON.parse(text) : undefined }
}

async function expectOk(path, options) {
  const { status, data } = await call(path, options)
  if (status >= 300) throw new Error(`${options?.method ?? 'GET'} ${path} answered ${status}: ${JSON.stringify(data)}`)
  return data
}

/** Waits until the gateway and the services behind it answer. */
async function waitForGateway() {
  for (let attempt = 1; attempt <= 60; attempt++) {
    try {
      const { status } = await call('/api/auth/login', { method: 'POST', body: { email: 'nobody@example.com', password: 'x' } })
      if (status === 401) return
    } catch {
      // not listening yet
    }
    await sleep(2000)
  }
  throw new Error(`The gateway at ${gateway} did not answer in time.`)
}

/** Signs in, creating the account the first time. Returns the access token and the user id. */
async function signIn({ displayName, email }) {
  const login = await call('/api/auth/login', { method: 'POST', body: { email, password } })
  const auth =
    login.status === 200
      ? login.data
      : await expectOk('/api/auth/register', { method: 'POST', body: { email, password, displayName } })
  return { token: auth.accessToken, id: auth.user.id }
}

/** Boards.Api learns about new accounts from the UserRegistered event, so it may need a moment. */
async function addMember(boardId, email, token) {
  for (let attempt = 1; attempt <= 30; attempt++) {
    const { status, data } = await call(`/api/boards/${boardId}/members`, { method: 'POST', body: { email }, token })
    if (status < 300 || status === 409) return
    if (status !== 404 && status !== 400) throw new Error(`Adding ${email} answered ${status}: ${JSON.stringify(data)}`)
    await sleep(1000)
  }
  throw new Error(`${email} never became known to Boards.Api.`)
}

await waitForGateway()

const ana = await signIn(people.ana)
const bea = await signIn(people.bea)
const ids = { ana: ana.id, bea: bea.id }

const existing = await expectOk('/api/boards', { token: ana.token })
if (existing.some((board) => board.name === boardName)) {
  console.log(`"${boardName}" already exists: nothing to do.`)
  process.exit(0)
}

const board = await expectOk('/api/boards', { method: 'POST', body: { name: boardName }, token: ana.token })
await addMember(board.id, people.bea.email, ana.token)

for (const [columnTitle, cards] of Object.entries(columns)) {
  const column = await expectOk(`/api/boards/${board.id}/columns`, { method: 'POST', body: { title: columnTitle }, token: ana.token })
  for (const { title, description, assignee } of cards) {
    let card = await expectOk(`/api/boards/${board.id}/columns/${column.id}/cards`, { method: 'POST', body: { title }, token: ana.token })
    if (description)
      card = await expectOk(`/api/boards/${board.id}/cards/${card.id}`, {
        method: 'PUT',
        body: { title, description, version: card.version },
        token: ana.token,
      })
    if (assignee)
      await expectOk(`/api/boards/${board.id}/cards/${card.id}/assign`, {
        method: 'POST',
        body: { assigneeId: ids[assignee], version: card.version },
        token: ana.token,
      })
  }
}

// A second board only Bea owns, so her board list is not the same as Ana's.
await expectOk('/api/boards', { method: 'POST', body: { name: 'Team offsite' }, token: bea.token })

console.log(`Seeded "${boardName}". Sign in as ${people.ana.email} or ${people.bea.email} with the password "${password}".`)
