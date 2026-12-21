import { QueryClient } from '@tanstack/react-query'
import { ApiError } from './client'

export const createQueryClient = () => new QueryClient({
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
