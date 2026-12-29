import { describe, expect, it } from 'vitest'
import { exceedsScore, fromGoals, hasScorers, scorersText } from './goals'

const team = { name: 'Raios', score: 4, players: [{ id: 'b', name: 'Bia' }, { id: 'z', name: 'Zeca' }, { id: 'a', name: 'Ana' }] }

describe('gols por jogador', () => {
  it('só vale para placar em gols', () => {
    expect(['Futsal', 'Football7', 'Football11'].every((m) => hasScorers(m as 'Futsal'))).toBe(true)
    expect([hasScorers('Volleyball'), hasScorers('Basketball'), hasScorers(null)]).toEqual([false, false, false])
  })

  it('pode faltar autor, mas não pode passar do placar', () => {
    expect(exceedsScore(team, { z: 3 })).toBe(false)
    expect(exceedsScore(team, { z: 4, b: 1 })).toBe(true)
    expect(exceedsScore({ ...team, score: null }, { z: 1 })).toBe(true)
  })

  it('mostra primeiro quem fez mais e envia sem os zerados', () => {
    expect(scorersText(team.players, { b: 1, z: 3, a: 1 })).toBe('Zeca (3), Ana, Bia')
    expect(fromGoals({ z: 3, b: 0 })).toEqual([{ playerId: 'z', goals: 3 }])
  })
})
