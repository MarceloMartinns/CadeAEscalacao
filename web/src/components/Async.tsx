import type { UseQueryResult } from '@tanstack/react-query'
import { Alert, Button, Skeleton } from '@tessera-ts/assets'
import type { ReactNode } from 'react'
import type { ApiError } from '../api/client'

/** Mostra o carregamento, o erro (com nova tentativa) ou o conteúdo de uma consulta. */
export function Async<T>({ query, children }: { query: UseQueryResult<T, ApiError>; children: (data: T) => ReactNode }) {
  if (query.data !== undefined) return children(query.data)
  if (query.error) {
    return (
      <Alert severity="error" action={<Button size="small" variant="text" onClick={() => void query.refetch()}>Tentar de novo</Button>}>
        {query.error.message}
      </Alert>
    )
  }
  return <Skeleton variant="rounded" height={160} />
}
