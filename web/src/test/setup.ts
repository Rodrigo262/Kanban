import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterAll, afterEach, beforeAll, vi } from 'vitest'
import { FakeHubConnection, FakeHubConnectionBuilder } from './fakeSignalR'
import { server } from './server'

// No component test opens a real SignalR connection; tests drive FakeHubConnection instead.
vi.mock('@microsoft/signalr', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@microsoft/signalr')>()),
  HubConnectionBuilder: FakeHubConnectionBuilder,
}))

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  FakeHubConnection.instances = []
  cleanup()
})
afterAll(() => server.close())
