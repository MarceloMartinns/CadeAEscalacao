import { describe, expect, it } from 'vitest'
import { matchesSearch } from './search'

describe('matchesSearch', () => {
  it('ignora acentos, maiúsculas e espaços nas pontas', () => {
    expect(matchesSearch(' jose ', 'José Silva')).toBe(true)
    expect(matchesSearch('ÇÃO', 'Escalação')).toBe(true)
  })

  it('procura em qualquer um dos textos, e busca vazia acha tudo', () => {
    expect(matchesSearch('silva', 'Zé', null, 'José Silva')).toBe(true)
    expect(matchesSearch('maria', 'Zé', undefined)).toBe(false)
    expect(matchesSearch('', 'Zé')).toBe(true)
  })
})
