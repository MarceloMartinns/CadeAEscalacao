import { describe, expect, it } from 'vitest'
import { fromStats, hasPlayerStats, statsProblems, statText, sumStats, toStats } from './stats'

const team = { name: 'Raios', score: 4, players: [{ id: 'b', name: 'Bia' }, { id: 'z', name: 'Zeca' }, { id: 'a', name: 'Ana' }] }
const line = { goals: 0, assists: 0, yellowCards: 0, redCards: 0 }

describe('gols, assistências e cartões', () => {
  it('só vale para placar em gols', () => {
    expect(['Futsal', 'Football7', 'Football11'].every((m) => hasPlayerStats(m as 'Futsal'))).toBe(true)
    expect([hasPlayerStats('Volleyball'), hasPlayerStats('Basketball'), hasPlayerStats(null)]).toEqual([false, false, false])
  })

  it('pode faltar autor, mas gols e assistências não passam do placar', () => {
    expect(statsProblems([team], { z: { goals: 3, assists: 1 }, b: { yellowCards: 2, redCards: 1 } })).toEqual([])
    expect(statsProblems([team], { z: { goals: 4 }, b: { goals: 1 } })).toEqual(['Raios: os gols passam do placar (5 de 4).'])
    expect(statsProblems([{ ...team, score: null }], { z: { assists: 1 } })).toEqual(['Raios: as assistências passam do placar (1 de 0).'])
  })

  it('ninguém dá assistência para o próprio gol', () => {
    expect(statsProblems([team], { z: { goals: 3, assists: 2 } })).toEqual([expect.stringMatching(/^Zeca: ninguém dá assistência/)])
  })

  it('mostra primeiro quem fez mais e envia sem os zerados', () => {
    expect(statText(team.players, { b: { goals: 1 }, z: { goals: 3 }, a: { goals: 1, assists: 2 } }, 'goals')).toBe('Zeca (3), Ana, Bia')
    expect(fromStats({ z: { goals: 3 }, b: { goals: 0 }, a: { redCards: 1 } })).toEqual([{ ...line, playerId: 'z', goals: 3 }, { ...line, playerId: 'a', redCards: 1 }])
    expect(fromStats(toStats([{ ...line, playerId: 'z', assists: 2 }]))).toEqual([{ ...line, playerId: 'z', assists: 2 }])
  })

  it('soma os jogos de cada um', () => {
    const totals = sumStats([{ ...line, playerId: 'z', goals: 2 }, { ...line, playerId: 'b', yellowCards: 1 }, { ...line, playerId: 'z', goals: 1, assists: 1 }])
    expect(totals.get('z')).toEqual({ ...line, goals: 3, assists: 1 })
    expect(totals.get('b')).toEqual({ ...line, yellowCards: 1 })
  })
})
