import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { ChampionshipAwards, GameAwards } from '../../api/types'
import { bia, caio, championship } from '../../test/fixtures'
import { choose, openSite, signIn } from '../../test/render'
import { serve } from '../../test/server'
import { monthsOf } from './AwardsTab'

// Só nos testes, a biblioteca de gráficos carrega outra cópia do React e falha.
vi.mock('@tessera-ts/assets', async (original) => ({ ...await original<typeof import('@tessera-ts/assets')>(), Chart: () => null }))

const game = (id: string, date: string): GameAwards => ({ gameDayId: id, date, isOpen: false, best: { people: [bia], votes: 2 }, worst: { people: [caio], votes: 1 } })

describe('craques e perebas', () => {
  it('mostra a temporada atual e troca para outra ou para todos os jogos', async () => {
    const details = championship({
      seasons: [
        { ...championship().seasons[0], id: 's2', name: '2026/27', startsOn: '2026-08-01', endsOn: '2027-07-31' },
        { ...championship().seasons[0], id: 's1', name: '2025/26', startsOn: '2025-08-01', endsOn: '2026-07-31' },
      ],
    })
    const awards = (games: GameAwards[]): ChampionshipAwards => ({ games, hiddenGames: 0 })
    signIn()
    serve({
      'GET /api/championships/k1': details,
      'GET /api/championships/k1/awards?seasonId=s2': awards([game('g2', '2026-12-13')]),
      'GET /api/championships/k1/awards?seasonId=s1': awards([game('g1', '2026-03-01')]),
      'GET /api/championships/k1/awards': awards([game('g1', '2026-03-01'), game('g2', '2026-12-13')]),
    })
    const user = openSite('/campeonatos/k1?aba=craques')

    expect(await screen.findByRole('link', { name: '13/12/2026' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Craques da temporada' })).toBeInTheDocument()
    await choose(user, /Temporada/, '2025/26')
    expect(await screen.findByRole('link', { name: '01/03/2026' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: '13/12/2026' })).not.toBeInTheDocument()
    await choose(user, /Temporada/, 'Todos os jogos')
    expect(await screen.findByRole('link', { name: '13/12/2026' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: '01/03/2026' })).toBeInTheDocument()
  })

  it('o gráfico por mês vai do primeiro ao último jogo, com o ano quando a temporada vira o ano', () => {
    expect(monthsOf([game('a', '2026-11-08'), game('b', '2027-01-10')]).map((m) => m.label)).toEqual(['nov/26', 'dez/26', 'jan/27'])
    expect(monthsOf([game('a', '2026-03-01'), game('b', '2026-05-03')]).map((m) => m.label)).toEqual(['mar', 'abr', 'mai'])
    expect(monthsOf([])).toEqual([])
  })
})
