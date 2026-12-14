// Records the README's demo: Ana and Bea have the same board open in two browsers; what one
// does appears in the other. Needs the stack running (docker compose up) and ffmpeg.
//
//   cd tests/e2e && node demo/record-demo.mjs        → docs/demo.gif
import { chromium } from '@playwright/test'
import { execFileSync } from 'node:child_process'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'

const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:5173'
const output = resolve(import.meta.dirname, '../../../docs/demo.gif')
const size = { width: 1000, height: 640 }
const password = 'kanban-demo'

// Draws the pointer, which headless recordings leave out.
const pointer = () => {
  window.addEventListener('DOMContentLoaded', () => {
    const dot = document.createElement('div')
    dot.style.cssText =
      'position:fixed;z-index:99999;width:18px;height:18px;margin:-9px 0 0 -9px;border-radius:50%;' +
      'background:rgba(220,38,38,.55);border:2px solid #fff;pointer-events:none;left:-50px;top:-50px;transition:transform .1s'
    document.body.append(dot)
    addEventListener('mousemove', (e) => { dot.style.left = `${e.clientX}px`; dot.style.top = `${e.clientY}px` }, true)
    addEventListener('mousedown', () => (dot.style.transform = 'scale(.7)'), true)
    addEventListener('mouseup', () => (dot.style.transform = ''), true)
  })
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

async function api(request, token, method, path, data) {
  const response = await request.fetch(`/api${path}`, { method, data, headers: { Authorization: `Bearer ${token}` } })
  if (!response.ok()) throw new Error(`${method} ${path}: ${response.status()} ${await response.text()}`)
  return response.status() === 204 ? undefined : response.json()
}

async function signIn(context, email) {
  const response = await context.request.post('/api/auth/login', { data: { email, password } })
  if (!response.ok()) throw new Error(`Sign-in of ${email} failed (${response.status()}). Is the example data loaded?`)
  return (await response.json()).accessToken
}

async function drag(page, cardTitle, columnTitle) {
  const card = page.getByRole('region').getByRole('button', { name: cardTitle })
  const target = page.getByRole('region', { name: columnTitle }).getByRole('list')
  const from = await card.boundingBox()
  const to = await target.boundingBox()
  const start = { x: from.x + from.width / 2, y: from.y + from.height / 2 }
  await page.mouse.move(start.x - 120, start.y + 60)
  await page.mouse.move(start.x, start.y, { steps: 15 })
  await sleep(300)
  await page.mouse.down()
  await page.mouse.move(start.x + 10, start.y + 10, { steps: 4 })
  await page.mouse.move(to.x + to.width / 2, to.y + Math.min(to.height - 10, 60), { steps: 45 })
  await sleep(250)
  await page.mouse.up()
}

const work = mkdtempSync(join(tmpdir(), 'kanban-demo-'))
const browser = await chromium.launch()
const contexts = []
try {
  for (const name of ['ana', 'bea']) {
    const context = await browser.newContext({
      baseURL,
      viewport: size,
      deviceScaleFactor: 1,
      recordVideo: { dir: join(work, name), size },
    })
    await context.addInitScript(pointer)
    contexts.push(context)
  }
  const [anaContext, beaContext] = contexts
  const anaToken = await signIn(anaContext, 'ana@example.com')
  await signIn(beaContext, 'bea@example.com')

  // A board of its own each time, so the recording does not depend on earlier runs.
  // The one from the last run, if any, goes first so the demo account does not fill up.
  const request = anaContext.request
  for (const old of await api(request, anaToken, 'GET', '/boards'))
    if (old.name === 'Launch week' && old.role === 'Owner') await api(request, anaToken, 'DELETE', `/boards/${old.id}`)
  const board = await api(request, anaToken, 'POST', '/boards', { name: 'Launch week' })
  await api(request, anaToken, 'POST', `/boards/${board.id}/members`, { email: 'bea@example.com' })
  const layout = {
    'To do': ['Write the launch post', 'Check the pricing page'],
    Doing: ['Fix the signup email'],
    Done: ['Pick the launch date'],
  }
  for (const [title, cards] of Object.entries(layout)) {
    const column = await api(request, anaToken, 'POST', `/boards/${board.id}/columns`, { title })
    for (const card of cards) await api(request, anaToken, 'POST', `/boards/${board.id}/columns/${column.id}/cards`, { title: card })
  }

  const pages = await Promise.all(contexts.map((c) => c.newPage()))
  const opened = Date.now()
  await Promise.all(pages.map((p) => p.goto(`/boards/${board.id}`)))
  await Promise.all(
    pages.map((p) => p.getByRole('complementary', { name: 'Activity' }).getByText('Live').waitFor()),
  )
  const trimSeconds = (Date.now() - opened) / 1000
  const [anaPage, beaPage] = pages

  await sleep(1200)
  await drag(anaPage, 'Write the launch post', 'Doing')
  await beaPage.getByRole('region', { name: 'Doing' }).getByRole('button', { name: 'Write the launch post' }).waitFor()
  await sleep(1800)
  await drag(beaPage, 'Fix the signup email', 'Done')
  await anaPage.getByRole('region', { name: 'Done' }).getByRole('button', { name: 'Fix the signup email' }).waitFor()
  await sleep(2200)

  const videos = pages.map((p) => p.video())
  await Promise.all(contexts.map((c) => c.close()))
  const [anaVideo, beaVideo] = await Promise.all(videos.map((v) => v.path()))

  // Side by side (each page shows who is signed in, top right), then a GIF with its own palette.
  execFileSync('ffmpeg', [
    '-y', '-loglevel', 'error',
    '-ss', String(trimSeconds), '-i', anaVideo,
    '-ss', String(trimSeconds), '-i', beaVideo,
    '-filter_complex',
    '[0:v]pad=iw+8:ih:0:0:color=0x1f2937[a];[a][1:v]hstack=inputs=2,fps=12,scale=1280:-1:flags=lanczos,split[x][y];' +
      '[x]palettegen=max_colors=128:stats_mode=diff[p];[y][p]paletteuse=dither=bayer:bayer_scale=4',
    '-shortest', output,
  ])
  console.log(`Saved ${output}`)
} finally {
  await browser.close()
  rmSync(work, { recursive: true, force: true })
}
