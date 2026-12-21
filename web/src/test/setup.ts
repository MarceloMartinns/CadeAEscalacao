import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'
import { resetServer, unexpectedRequests } from './server'

// As telas são inteiras, com tabelas e janelas: no computador ocupado elas passam de 1 s.
configure({ asyncUtilTimeout: 5_000 })

/** Computador com tela de 1280 px e mouse: o jsdom não calcula media queries. */
function matchMedia(query: string) {
  const limits = [...query.matchAll(/\((min|max)-width:\s*([\d.]+)px\)/g)]
  const fits = limits.every(([, kind, px]) => (kind === 'min' ? 1280 >= Number(px) : 1280 <= Number(px)))
  const matches = limits.length > 0 ? fits : query.includes('pointer: fine')
  return { matches, media: query, onchange: null, addEventListener: vi.fn(), removeEventListener: vi.fn(), addListener: vi.fn(), removeListener: vi.fn(), dispatchEvent: () => false }
}

beforeEach(() => {
  vi.stubGlobal('matchMedia', matchMedia)
  vi.stubGlobal('ResizeObserver', class { observe() {} unobserve() {} disconnect() {} })
  vi.stubGlobal('scrollTo', vi.fn())
  // O jsdom não desenha: a imagem tem 1000 x 500, e a miniatura diz o próprio tamanho.
  vi.stubGlobal('createImageBitmap', async (file: File) => {
    if (file.name.startsWith('estragada')) throw new Error('Não é uma imagem')
    return { width: 1000, height: 500, close: vi.fn() }
  })
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage: vi.fn() } as never)
  vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, done, type) {
    done(new Blob([`${this.width}x${this.height}`], { type }))
  })
  sessionStorage.clear()
  resetServer()
})

afterEach(() => {
  cleanup()
  const missing = unexpectedRequests()
  if (missing.length > 0) throw new Error(`O teste não previu estas chamadas à API: ${missing.join(', ')}`)
})
