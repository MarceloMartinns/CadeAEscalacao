import { vi } from 'vitest'

/** Resposta de erro, no formato ProblemDetails da API. */
export class Problem {
  readonly status: number
  readonly detail: string

  constructor(status: number, detail: string) {
    this.status = status
    this.detail = detail
  }
}

type Answer = unknown | ((body: unknown) => unknown)
export interface Call { method: string; url: string; body: unknown }

let routes: Record<string, Answer> = {}
let calls: Call[] = []
let missing: string[] = []

/** Respostas da API falsa, por `'GET /api/clubs'`. Uma função recebe o corpo enviado e devolve a resposta. */
export function serve(answers: Record<string, Answer>) {
  routes = { ...routes, ...answers }
}

/** O que a tela gravou: tudo menos as leituras. */
export const writes = () => calls.filter((call) => call.method !== 'GET')

export const unexpectedRequests = () => missing

export function resetServer() {
  routes = {}
  calls = []
  missing = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    const method = init.method ?? 'GET'
    const body: unknown = typeof init.body === 'string' ? JSON.parse(init.body) : init.body ?? undefined
    const key = `${method} ${url}`
    calls.push({ method, url, body })
    if (!(key in routes)) {
      missing.push(key)
      return new Response('{}', { status: 404 })
    }
    const route = routes[key]
    const answer: unknown = typeof route === 'function' ? (route as (body: unknown) => unknown)(body) : route
    if (answer instanceof Problem) return new Response(JSON.stringify({ detail: answer.detail }), { status: answer.status })
    return new Response(answer === undefined ? '' : JSON.stringify(answer), { status: 200 })
  })
}

/** Tipo e conteúdo de uma imagem enviada, pela posição em `writes()`. */
export async function sentImage(index: number) {
  const image = writes()[index].body as Blob
  return `${image.type} ${await new Promise((resolve) => {
    const reader = new FileReader()
    reader.onload = () => resolve(reader.result)
    reader.readAsText(image)
  })}`
}
