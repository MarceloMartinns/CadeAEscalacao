import { describe, expect, it } from 'vitest'
import type { SportPosition } from '../api/types'
import { modalityOrder, positionCodes, positionsOf, sharePosition } from './positions'

const right: SportPosition = { modality: 'Futsal', position: 'RightAla' }

describe('posições', () => {
  it('não repetem sigla nem posição no mesmo esporte', () => {
    expect(modalityOrder.map((modality) => positionsOf[modality].length)).toEqual([5, 11, 13, 5, 5])
    for (const list of Object.values(positionsOf)) {
      expect(new Set(list.map((p) => p.code)).size).toBe(list.length)
      expect(new Set(list.map((p) => p.position)).size).toBe(list.length)
    }
  })

  it('viram siglas na ordem do esporte, cada uma com a sigla dele', () => {
    expect(positionCodes([right, { modality: 'Futsal', position: 'Goalkeeper' }])).toBe('GOL/ALA D')
    expect(positionCodes([{ modality: 'Football7', position: 'RightBack' }, { modality: 'Football11', position: 'RightBack' }])).toBe('LAT D/LD')
  })

  it('os dois lados da ala são a mesma posição para sugerir a dupla, mas não em outro esporte', () => {
    expect(sharePosition([right], [{ modality: 'Futsal', position: 'LeftAla' }])).toBe(true)
    expect(sharePosition([right], [{ modality: 'Football7', position: 'RightAla' }])).toBe(false)
    expect(sharePosition([right], [{ modality: 'Futsal', position: 'Pivo' }])).toBe(false)
  })
})
