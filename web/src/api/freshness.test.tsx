import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ChampionshipAwards } from './types'
import { ana, bia, caio, championship, gameDay, gameEntry, gameSummary, voting } from '../test/fixtures'
import { button, choose, openSite, signIn } from '../test/render'
import { Problem, serve } from '../test/server'

// Só nos testes, a biblioteca de gráficos carrega outra cópia do React e falha. O jogo a jogo, abaixo do gráfico, basta aqui.
vi.mock('@tessera-ts/assets', async (original) => ({ ...await original<typeof import('@tessera-ts/assets')>(), Chart: () => null }))

afterEach(() => vi.useRealTimers())

const noAwards: ChampionshipAwards = { year: 2026, years: [2026], games: [], hiddenGames: 1 }
const withAwards: ChampionshipAwards = {
  ...noAwards, hiddenGames: 0,
  games: [{ gameDayId: 'g1', date: '2026-12-13', isOpen: true, best: { people: [bia], votes: 1 }, worst: { people: [caio], votes: 1 } }],
}

describe('atualização das telas', () => {
  it('depois de votar, a aba de craques não mostra o que tinha antes', async () => {
    let hasVoted = false
    let answerAwards = () => {}
    signIn()
    serve({
      'GET /api/championships/k1': championship(),
      'GET /api/championships/k1/awards': () => (hasVoted ? withAwards : noAwards),
      'GET /api/championships/k1/game-days': [gameSummary()],
      'GET /api/game-days/g1/voting': () => voting(hasVoted ? { hasVoted, ballots: 1, myBestEntryId: 'e-bia' } : {}),
      'POST /api/game-days/g1/ballot': () => { hasVoted = true },
    })
    const user = openSite('/campeonatos/k1?aba=craques')
    await screen.findByText('Nenhum craque ou pereba para mostrar')

    await user.click(screen.getByRole('tab', { name: 'Jogos' }))
    await user.click(await screen.findByRole('button', { name: /^Ver jogadores e votação/ }))
    await screen.findByRole('combobox', { name: /Craque da partida/ })
    await choose(user, /Craque da partida/, 'Bia')
    await user.click(button('Votar'))
    await user.click(button('Confirmar voto'))
    await screen.findByText('Voto salvo.')
    await screen.findByText(/Você já votou/)
    await user.click(button('Fechar'))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    // A API demora: enquanto isso a aba mostra o carregamento, e nunca a resposta de antes do voto.
    const realFetch = fetch
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => {
      if (url.endsWith('/awards')) await new Promise<void>((resolve) => { answerAwards = resolve })
      return realFetch(url, init)
    })
    await user.click(screen.getByRole('tab', { name: 'Craques e perebas' }))
    expect(screen.queryByText('Nenhum craque ou pereba para mostrar')).not.toBeInTheDocument()
    answerAwards()
    expect(await screen.findByText('Jogo a jogo')).toBeInTheDocument()
  })

  it('a tela aberta busca sozinha o que mudou em outro celular', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    let day = gameDay({ playing: [gameEntry(ana)] })
    signIn()
    serve({ 'GET /api/championships/k1': championship(), 'GET /api/game-days/g1': () => day })
    openSite('/jogos/g1')
    const list = () => screen.getByRole('list', { name: /^Vão jogar/ })
    await screen.findByRole('list', { name: /^Vão jogar/ })
    expect(within(list()).queryByText('Bia')).not.toBeInTheDocument()

    day = gameDay({ playing: [gameEntry(ana), gameEntry(bia)] })
    await vi.advanceTimersByTimeAsync(5_100)
    await waitFor(() => expect(within(list()).getByText('Bia')).toBeInTheDocument())
  })

  it('a recusa da API aparece com a mensagem dela, e a tela continua como estava', async () => {
    signIn()
    serve({
      'GET /api/championships/k1': championship(),
      'GET /api/game-days/g1': gameDay(),
      'DELETE /api/game-days/g1/entries/e-caio': new Problem(422, 'A lista já fechou.'),
    })
    const user = openSite('/jogos/g1')
    await user.click(await screen.findByRole('button', { name: 'Tirar Caio da lista' }))
    expect(await screen.findByText('A lista já fechou.')).toBeInTheDocument()
    expect(button('Tirar Caio da lista')).toBeInTheDocument()
  })
})
