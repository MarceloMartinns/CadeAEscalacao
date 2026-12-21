import { getContrastRatio } from '@mui/material/styles'
import { describe, expect, it } from 'vitest'
import { colorSwatches } from './colors'
import { teamsOf } from './teams'

const none = { name: null, color: null }

describe('times do jogo', () => {
  it('sem configuração, valem os nomes e as cores padrão', () => {
    expect(teamsOf({ teamA: none, teamB: none })).toMatchObject({
      A: { name: 'Time A', short: 'A', color: '#166534' }, B: { name: 'Time B', short: 'B', color: '#9A3412' },
    })
  })

  it('dá para definir só o nome ou só a cor', () => {
    expect(teamsOf({ teamA: { name: 'Preto', color: null }, teamB: { name: null, color: '#1D4ED8' } })).toMatchObject({
      A: { name: 'Preto', short: 'P', color: '#166534' }, B: { name: 'Time B', short: 'B', color: '#1D4ED8' },
    })
  })

  it('com a mesma inicial, os botões voltam a A e B', () => {
    const { A, B } = teamsOf({ teamA: { name: 'Amarelo', color: null }, teamB: { name: 'Azul', color: null } })
    expect([A.short, B.short]).toEqual(['A', 'B'])
  })

  it('qualquer cor deixa os textos legíveis', () => {
    for (const { color } of [...colorSwatches, { color: '#FFFFFF' }, { color: '#00FF00' }]) {
      const { A } = teamsOf({ teamA: { name: null, color }, teamB: none })
      expect(getContrastRatio(A.text, A.color)).toBeGreaterThanOrEqual(4.5)
      expect(getContrastRatio(A.ink, '#FFFFFF')).toBeGreaterThanOrEqual(4.5)
      expect(getContrastRatio(A.button.text, A.button.color)).toBeGreaterThanOrEqual(4.5)
    }
  })

  it('o botão usa a cor do time, menos quando ela sumiria no branco', () => {
    const { A, B } = teamsOf({ teamA: { name: null, color: '#FACC15' }, teamB: { name: null, color: '#FFFFFF' } })
    expect(A.button).toEqual({ color: '#FACC15', text: '#000000' })
    expect(B.button.color).toBe(B.ink)
  })
})
