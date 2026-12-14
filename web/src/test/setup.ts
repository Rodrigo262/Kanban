import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterAll, afterEach, beforeAll, beforeEach, vi } from 'vitest'
import { FakeHubConnection, FakeHubConnectionBuilder } from './fakeSignalR'
import { session } from '../auth/session'
import { anaSignedIn } from './fixtures'
import { server } from './server'

// No component test opens a real SignalR connection; tests drive FakeHubConnection instead.
vi.mock('@microsoft/signalr', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@microsoft/signalr')>()),
  HubConnectionBuilder: FakeHubConnectionBuilder,
}))

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
// Ana is signed in unless a test says otherwise (see auth tests).
beforeEach(() => session.signIn(anaSignedIn()))
afterEach(() => {
  server.resetHandlers()
  FakeHubConnection.instances = []
  cleanup()
})
afterAll(() => server.close())
