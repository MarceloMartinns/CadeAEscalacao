import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { TesseraProvider } from '@tessera-ts/assets'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { ApiError } from './api/client'
import { App } from './App'
import { NotifyProvider } from './components/NotifyProvider'
import './index.css'
import { defaults, theme } from './theme/tessera'

const client = new QueryClient({
  defaultOptions: {
    queries: {
      // Votos, listas e placares mudam em outros celulares: a tela aberta busca as novidades sozinha.
      // Com a aba do navegador escondida a busca para, e volta quando a pessoa retorna.
      staleTime: 5_000,
      refetchInterval: 5_000,
      // Erro da própria requisição (4xx) não melhora tentando de novo.
      retry: (count, error) => count < 2 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
    },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <TesseraProvider theme={theme} defaults={defaults}>
      <QueryClientProvider client={client}>
        <NotifyProvider>
          <BrowserRouter>
            <App />
          </BrowserRouter>
        </NotifyProvider>
      </QueryClientProvider>
    </TesseraProvider>
  </StrictMode>,
)
