import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ChampionshipDetails, GameVoting } from '../../api/types'
import { championship, gameSummary, voting } from '../../test/fixtures'
import { button, choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

function openGames(change: Partial<ChampionshipDetails> = {}, ballot: GameVoting = voting()) {
  signIn()
  serve({
    'GET /api/championships/k1': championship(change),
    'GET /api/championships/k1/game-days': [gameSummary()],
    'GET /api/game-days/g1/voting': ballot,
  })
  return openSite('/campeonatos/k1?aba=jogos')
}

async function openVoting(ballot?: GameVoting) {
  const user = openGames({}, ballot)
  await user.click(await screen.findByRole('button', { name: /^Ver jogadores e votação/ }))
  await screen.findByRole('list', { name: 'Time A' })
  return user
}

/** As estrelas que dá para marcar na linha de um jogador. */
function starsOf(name: string) {
  const row = screen.getAllByRole('listitem').find((item) => within(item).queryByText(name))
  return within(row!).queryAllByRole('radio', { name: /^[1-5] de 5 estrelas/ })
}

describe('votação do jogo', () => {
  it('ninguém vota em si mesmo', async () => {
    const user = await openVoting()
    expect(starsOf('Ana')).toHaveLength(0)
    expect(starsOf('Bia')).toHaveLength(5)
    expect(within(screen.getByRole('list', { name: 'Time A' })).getByText('você')).toBeInTheDocument()
    expect(await optionsOf(user, /Craque da partida/)).toEqual(['Sem voto', 'Bia', 'Caio', 'Davi'])
    expect(await optionsOf(user, /Pereba da partida/)).toEqual(['Sem voto', 'Bia', 'Caio', 'Davi'])
  })

  it('o craque não pode ser também o pereba', async () => {
    const user = await openVoting()
    await choose(user, /Craque da partida/, 'Bia')
    expect(await optionsOf(user, /Pereba da partida/)).toEqual(['Sem voto', 'Caio', 'Davi'])
  })

  it('só grava depois da confirmação, com estrelas, craque e pereba', async () => {
    const user = await openVoting()
    serve({ 'POST /api/game-days/g1/ballot': undefined })
    expect(button('Votar')).toBeDisabled()
    await choose(user, /Craque da partida/, 'Bia')
    await choose(user, /Pereba da partida/, 'Caio')
    // Com o mouse, a nota depende da posição do ponteiro, que o jsdom não calcula.
    fireEvent.click(starsOf('Davi')[3])
    await user.click(button('Votar'))
    expect(await screen.findByText(/não dá para mudar nem completar o voto/)).toBeInTheDocument()
    expect(writes()).toEqual([])

    await user.click(button('Confirmar voto'))
    await waitFor(() => expect(writes()).toHaveLength(1))
    expect(writes()[0].body).toEqual({ scores: [{ entryId: 'e-davi', score: 4 }], bestEntryId: 'e-bia', worstEntryId: 'e-caio' })
  })

  it.each([
    ['quem já votou', voting({ hasVoted: true, ballots: 1, myBestEntryId: 'e-bia' }), /Você já votou, e o voto não pode ser mudado/],
    ['quem não jogou', voting({ canVote: false, myEntryId: null }), /Só quem jogou pode votar/],
    ['votação fechada', voting({ isOpen: false, canVote: false }), /A votação fechou em 20\/12\/2026/],
  ])('%s não tem como votar', async (_, ballot, message) => {
    await openVoting(ballot)
    expect(screen.getByText(message)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Votar' })).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: /da partida/ })).not.toBeInTheDocument()
    expect(starsOf('Bia')).toHaveLength(0)
  })
})

describe('excluir jogo', () => {
  it('só o presidente vê a lixeira; o vice não', async () => {
    openGames({ isPresident: false })
    await screen.findByRole('button', { name: /^Ver jogadores e votação/ })
    expect(screen.queryByRole('button', { name: /^Excluir o jogo/ })).not.toBeInTheDocument()
  })

  it('exclui só depois da confirmação', async () => {
    const user = openGames()
    serve({ 'DELETE /api/game-days/g1': undefined })
    await user.click(await screen.findByRole('button', { name: 'Excluir o jogo de Domingo, 13 de dezembro' }))
    expect(await screen.findByText(/os votos somem de vez/)).toBeInTheDocument()
    expect(writes()).toEqual([])
    await user.click(button('Excluir jogo'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'DELETE', url: '/api/game-days/g1', body: undefined }]))
  })
})
