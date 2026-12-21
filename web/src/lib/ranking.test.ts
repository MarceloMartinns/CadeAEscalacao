import { describe, expect, it } from 'vitest'
import type { Season } from '../api/types'
import { defaultRanking, describeRanking, rankingOf } from './ranking'

describe('critérios da classificação', () => {
  it('em texto, com o saldo da modalidade e o mínimo do aproveitamento', () => {
    expect(describeRanking(defaultRanking, 'Futsal')).toBe('pontos, mais jogos e saldo de gols')
    expect(describeRanking({ criteria: ['Performance', 'Difference'], minimumGames: 8 }, 'Volleyball')).toBe('aproveitamento (mínimo de 8 jogos) e saldo de sets')
  })

  it('somando todos os jogos, valem os da última temporada que começou', () => {
    const season = (id: string, hasStarted: boolean): Season => ({ id, name: id, startsOn: '', endsOn: '', hasStarted, ranking: { criteria: ['Wins'], minimumGames: id === 'atual' ? 1 : 2 } })
    const seasons = [season('futura', false), season('atual', true), season('antiga', true)]
    expect(rankingOf(seasons)).toBe(seasons[1].ranking)
    expect(rankingOf(seasons, 'antiga')).toBe(seasons[2].ranking)
    expect(rankingOf([])).toBe(defaultRanking)
  })
})
