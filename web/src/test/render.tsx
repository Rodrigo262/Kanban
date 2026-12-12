import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter } from 'react-router'
import { AppRoutes } from '../App'

export function createTestQueryClient() {
  return new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
}

export function wrapperFor(queryClient: QueryClient) {
  return ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  )
}

/** Renders the whole app at `route` with a fresh query cache. */
export function renderApp(route: string) {
  const queryClient = createTestQueryClient()
  const Wrapper = wrapperFor(queryClient)
  return {
    queryClient,
    ...render(
      <Wrapper>
        <MemoryRouter initialEntries={[route]}>
          <AppRoutes />
        </MemoryRouter>
      </Wrapper>,
    ),
  }
}
