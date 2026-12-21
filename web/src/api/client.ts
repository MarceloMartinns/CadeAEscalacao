import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNotify } from '../components/notify'

/** Erro da API com a mensagem do ProblemDetails, pronta para a tela. */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

/** Envia JSON, ou o próprio arquivo quando `body` é um. */
async function request<T>(method: string, url: string, body?: unknown): Promise<T> {
  const isFile = body instanceof Blob
  let response: Response
  try {
    response = await fetch(url, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': isFile ? body.type : 'application/json' },
      body: body === undefined ? undefined : isFile ? body : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'Sem conexão com o servidor. Verifique a internet e tente de novo.')
  }

  const text = await response.text()
  if (!response.ok) {
    throw new ApiError(response.status, problemDetail(text) ?? 'Algo deu errado. Tente de novo em instantes.')
  }
  return (text ? JSON.parse(text) : undefined) as T
}

function problemDetail(text: string): string | undefined {
  try {
    return (JSON.parse(text) as { detail?: string }).detail
  } catch {
    return undefined
  }
}

export const api = {
  get: <T>(url: string) => request<T>('GET', url),
  post: <T = void>(url: string, body: unknown = {}) => request<T>('POST', url, body),
  put: <T = void>(url: string, body: unknown) => request<T>('PUT', url, body),
  delete: (url: string) => request<void>('DELETE', url),
}

/** Lê um endereço da API. O próprio endereço é a chave do cache. `null` não busca nada. */
export function useGet<T>(url: string | null) {
  return useQuery<T, ApiError>({ queryKey: [url], queryFn: () => api.get<T>(url!), enabled: url !== null })
}

/**
 * Executa uma mudança, atualiza as telas e mostra o resultado.
 * Devolve `true` se deu certo, para a tela saber se fecha o formulário.
 */
export function useAction() {
  const client = useQueryClient()
  const notify = useNotify()
  const [pending, setPending] = useState(false)

  async function run(action: () => Promise<unknown>, success?: string): Promise<boolean> {
    setPending(true)
    try {
      await action()
      // O que não está na tela é descartado: a próxima tela carrega de novo, sem mostrar antes o que já mudou.
      client.removeQueries({ type: 'inactive' })
      await client.invalidateQueries()
      if (success) notify('success', success)
      return true
    } catch (error) {
      notify('error', error instanceof ApiError ? error.message : 'Algo deu errado. Tente de novo.')
      // O conflito quer dizer que a tela está desatualizada.
      if (error instanceof ApiError && error.status === 409) await client.invalidateQueries()
      return false
    } finally {
      setPending(false)
    }
  }

  return { run, pending }
}
