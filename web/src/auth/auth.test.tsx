import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw/http'
import { beforeEach, describe, expect, it } from 'vitest'
import { anaSignedIn, sampleBoard } from '../test/fixtures'
import { renderApp } from '../test/render'
import { server } from '../test/server'
import { session } from './session'

const boards = [{ id: 'b1', name: 'Website relaunch', role: 'Owner' }]

describe('signing in', () => {
  beforeEach(() => session.reset())

  it('restores the session from the refresh cookie on load', async () => {
    let authorization: string | null = null
    server.use(
      http.post('*/api/auth/refresh', () => HttpResponse.json(anaSignedIn())),
      http.get('*/api/boards', ({ request }) => {
        authorization = request.headers.get('Authorization')
        return HttpResponse.json(boards)
      }),
    )

    renderApp('/')

    expect(await screen.findByRole('link', { name: 'Website relaunch' })).toBeInTheDocument()
    expect(authorization).toBe('Bearer token-ana')
    expect(screen.getByText('Ana Pérez')).toBeInTheDocument()
  })

  it('sends visitors without a session to sign in, then back where they were going', async () => {
    server.use(
      http.post('*/api/auth/refresh', () => HttpResponse.json({ title: 'Session expired' }, { status: 401 })),
      http.post('*/api/auth/login', async ({ request }) => {
        const body = (await request.json()) as { email: string; password: string }
        return body.password === 'correct horse'
          ? HttpResponse.json(anaSignedIn())
          : HttpResponse.json({ title: 'Invalid credentials', detail: 'Email or password is wrong.' }, { status: 401 })
      }),
      http.get('*/api/boards/b1', () => HttpResponse.json(sampleBoard())),
    )
    const user = userEvent.setup()
    renderApp('/boards/b1')

    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Email'), 'ana@example.com')
    await user.type(screen.getByLabelText('Password'), 'wrong{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('Email or password is wrong.')

    await user.clear(screen.getByLabelText('Password'))
    await user.type(screen.getByLabelText('Password'), 'correct horse{Enter}')

    expect(await screen.findByRole('heading', { level: 1, name: 'Website relaunch' })).toBeInTheDocument()
  })

  it('shows the validation errors next to each field when creating an account', async () => {
    server.use(
      http.post('*/api/auth/refresh', () => HttpResponse.json({}, { status: 401 })),
      http.post('*/api/auth/register', () =>
        HttpResponse.json(
          { title: 'One or more validation errors occurred.', errors: { password: ['Use at least 8 characters.'] } },
          { status: 400 },
        ),
      ),
    )
    const user = userEvent.setup()
    renderApp('/register')

    await user.type(await screen.findByLabelText('Name'), 'Ana')
    await user.type(screen.getByLabelText('Email'), 'ana@example.com')
    await user.type(screen.getByLabelText('Password'), 'short{Enter}')

    const password = screen.getByLabelText('Password')
    expect(await screen.findByText('Use at least 8 characters.')).toBeInTheDocument()
    expect(password).toHaveAttribute('aria-invalid', 'true')
    expect(password).toHaveAccessibleDescription('Use at least 8 characters.')
  })
})

describe('an expired access token', () => {
  it('is renewed with the refresh cookie and the request retried once', async () => {
    let refreshes = 0
    server.use(
      http.get('*/api/boards', ({ request }) =>
        request.headers.get('Authorization') === 'Bearer token-new'
          ? HttpResponse.json(boards)
          : HttpResponse.json({ title: 'Unauthorized' }, { status: 401 }),
      ),
      http.post('*/api/auth/refresh', () => {
        refreshes++
        return HttpResponse.json({ ...anaSignedIn(), accessToken: 'token-new' })
      }),
    )

    renderApp('/')

    expect(await screen.findByRole('link', { name: 'Website relaunch' })).toBeInTheDocument()
    expect(refreshes).toBe(1)
  })

  it('signs the user out when the session cannot be renewed', async () => {
    server.use(
      http.get('*/api/boards', () => HttpResponse.json({ title: 'Unauthorized' }, { status: 401 })),
      http.post('*/api/auth/refresh', () => HttpResponse.json({ title: 'Session expired' }, { status: 401 })),
    )

    renderApp('/')

    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeInTheDocument()
  })
})

describe('signing out', () => {
  it('ends the session on the server and shows the sign-in page', async () => {
    let loggedOut = false
    server.use(
      http.get('*/api/boards', () => HttpResponse.json(boards)),
      http.post('*/api/auth/logout', () => {
        loggedOut = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const user = userEvent.setup()
    renderApp('/')

    await user.click(await screen.findByRole('button', { name: 'Sign out' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeInTheDocument()
    expect(loggedOut).toBe(true)
  })
})
