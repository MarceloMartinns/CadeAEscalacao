import { QueryClientProvider, type QueryClient } from '@tanstack/react-query'
import { BrowserRouter } from 'react-router'
import { App } from './App'
import { ErrorBoundary } from './components/ErrorBoundary'
import { NotifyProvider } from './components/NotifyProvider'
import { BrandProvider } from './theme/BrandProvider'

/** O site inteiro com tudo de que ele precisa. Os testes usam o mesmo. */
export function Root({ client }: { client: QueryClient }) {
  return (
    <BrandProvider>
      <QueryClientProvider client={client}>
        <NotifyProvider>
          <BrowserRouter>
            <ErrorBoundary>
              <App />
            </ErrorBoundary>
          </BrowserRouter>
        </NotifyProvider>
      </QueryClientProvider>
    </BrandProvider>
  )
}
