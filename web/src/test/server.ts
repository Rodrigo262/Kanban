import { http, HttpResponse } from 'msw/http'
import { setupServer } from 'msw/node'

/**
 * Mock API for component tests; each test registers its handlers with server.use().
 * The board's activity is empty unless a test says otherwise.
 */
export const server = setupServer(http.get('*/api/activity/boards/:boardId', () => HttpResponse.json([])))
