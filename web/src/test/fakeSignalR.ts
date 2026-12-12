import { vi } from 'vitest'

type Handler = (...args: never[]) => unknown

/**
 * Stand-in for @microsoft/signalr's HubConnection: records what the app invokes and
 * lets a test deliver hub messages or simulate reconnections.
 */
export class FakeHubConnection {
  static instances: FakeHubConnection[] = []

  readonly url: string
  readonly invoked: { method: string; args: unknown[] }[] = []
  private readonly handlers = new Map<string, Handler>()
  private reconnecting?: Handler
  private reconnected?: Handler
  private closed?: Handler
  stopped = false

  constructor(url: string) {
    this.url = url
    FakeHubConnection.instances.push(this)
  }

  static latest() {
    return FakeHubConnection.instances.at(-1)!
  }

  on(method: string, handler: Handler) {
    this.handlers.set(method, handler)
  }
  onreconnecting(handler: Handler) {
    this.reconnecting = handler
  }
  onreconnected(handler: Handler) {
    this.reconnected = handler
  }
  onclose(handler: Handler) {
    this.closed = handler
  }
  start = vi.fn(() => Promise.resolve())
  stop = vi.fn(() => {
    this.stopped = true
    return Promise.resolve()
  })
  invoke = vi.fn((method: string, ...args: unknown[]) => {
    this.invoked.push({ method, args })
    return Promise.resolve()
  })

  /** Delivers a message from the hub, as Realtime.Hub would. */
  emit(method: string, ...args: unknown[]) {
    ;(this.handlers.get(method) as ((...a: unknown[]) => void) | undefined)?.(...args)
  }
  simulateReconnecting() {
    ;(this.reconnecting as (() => void) | undefined)?.()
  }
  async simulateReconnected() {
    await (this.reconnected as (() => Promise<void>) | undefined)?.()
  }
  simulateClose() {
    ;(this.closed as (() => void) | undefined)?.()
  }
}

export class FakeHubConnectionBuilder {
  private url = ''
  withUrl(url: string) {
    this.url = url
    return this
  }
  withAutomaticReconnect() {
    return this
  }
  configureLogging() {
    return this
  }
  build() {
    return new FakeHubConnection(this.url)
  }
}
