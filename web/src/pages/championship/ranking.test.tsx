import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ChampionshipDetails, Season } from '../../api/types'
import { ana, bia, caio, championship, davi, gameSummary, rankingRow } from '../../test/fixtures'
import { button, choose, openSite, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const next: Season = {
  id: 's2', name: 'Temporada 2050', startsOn: '2050-01-01', endsOn: '2050-12-31', hasStarted: false,
  ranking: { criteria: ['Points', 'Games', 'Difference'], minimumGames: 5 },
}

function openTab(tab: string, change: Partial<ChampionshipDetails> = {}) {
  signIn()
  serve({ 'GET /api/championships/k1': championship(change) })
  return openSite(`/campeonatos/k1?aba=${tab}`)
}

const order = () => within(screen.getByRole('list', { name: 'Ordem dos critérios' })).getAllByRole('listitem').map((item) => item.textContent)

describe('critérios da classificação', () => {
  it('antes de começar, dá para mudar a ordem, tirar, colocar e definir o mínimo', async () => {
    const user = openTab('configuracao', { seasons: [next, ...championship().seasons] })
    serve({ 'PUT /api/championships/k1/seasons/s2': undefined })
    await user.click(await screen.findByRole('button', { name: 'Editar Temporada 2050' }))
    await screen.findByRole('dialog', { name: 'Editar temporada' })
    expect(order()).toEqual(['1ºPontos', '2ºMais jogos', '3ºSaldo de gols'])
    expect(button('Subir Pontos')).toBeDisabled()
    expect(button('Descer Saldo de gols')).toBeDisabled()

    await user.click(button('Subir Saldo de gols'))
    await user.click(button('Tirar Mais jogos'))
    expect(screen.queryByRole('textbox', { name: /Mínimo de jogos/ })).not.toBeInTheDocument()
    await choose(user, 'Colocar critério', 'Aproveitamento')
    expect(order()).toEqual(['1ºPontos', '2ºSaldo de gols', '3ºAproveitamento'])
    await user.click(button('Salvar'))
    await waitFor(() => expect(writes()).toEqual([{
      method: 'PUT', url: '/api/championships/k1/seasons/s2',
      body: { name: 'Temporada 2050', startsOn: '2050-01-01', endsOn: '2050-12-31', ranking: { criteria: ['Points', 'Difference', 'Performance'], minimumGames: 5 } },
    }]))
  })

  it('o modelo pronto preenche a lista', async () => {
    const user = openTab('configuracao', { seasons: [next] })
    await user.click(await screen.findByRole('button', { name: 'Editar Temporada 2050' }))
    await user.click(await screen.findByRole('button', { name: 'Rendimento' }))
    expect(order()).toEqual(['1ºAproveitamento', '2ºPontos', '3ºSaldo de gols'])
    expect(screen.getByLabelText(/Mínimo de jogos para o aproveitamento/)).toHaveValue('5')
  })

  it('depois que começa, só mostra a ordem', async () => {
    const user = openTab('configuracao')
    await user.click(await screen.findByRole('button', { name: 'Editar Temporada 2026' }))
    expect(await screen.findByText(/A temporada já começou, por isso os critérios não mudam mais/)).toBeInTheDocument()
    expect(order()).toEqual(['1ºPontos', '2ºMais jogos', '3ºSaldo de gols'])
    expect(screen.queryByRole('button', { name: /^(Subir|Descer|Tirar) / })).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: 'Colocar critério' })).not.toBeInTheDocument()
  })

  it('a classificação diz a ordem usada, e o pódio mostra quem divide a posição', async () => {
    signIn()
    serve({
      'GET /api/championships/k1': championship(),
      'GET /api/championships/k1/ranking?seasonId=s1': [rankingRow(ana, 1), rankingRow(bia, 2), rankingRow(caio, 2), rankingRow(davi, 4)],
    })
    openSite('/campeonatos/k1')
    expect(await screen.findByText(/Critérios, em ordem: pontos, mais jogos e saldo de gols\. Quem empata em todos divide a posição/)).toBeInTheDocument()
    const podium = within(await screen.findByRole('list', { name: 'Três primeiros' })).getAllByRole('listitem')
    expect(podium.map((item) => within(item).getByRole('img').getAttribute('aria-label'))).toEqual(['1º lugar', '2º lugar', '2º lugar'])
  })
})

describe('temporada escolhida', () => {
  const seasons: Season[] = [
    { ...championship().seasons[0], id: 's2', name: '2027/1', startsOn: '2026-12-20', endsOn: '2090-06-30' },
    { ...championship().seasons[0], id: 's1', name: '2026/2', startsOn: '2026-07-01', endsOn: '2026-12-19' },
  ]
  const answers = {
    'GET /api/championships/k1/ranking?seasonId=s2': [rankingRow(ana, 1)],
    'GET /api/championships/k1/ranking?seasonId=s1': [rankingRow(bia, 1)],
    'GET /api/championships/k1/history?seasonId=s1': { games: [], rows: [] },
    'GET /api/championships/k1/game-days': [gameSummary({ id: 'g2', date: '2026-12-27', coachName: 'Caio' }), gameSummary({ id: 'g1', date: '2026-12-13', coachName: 'Davi' })],
  }
  const season = () => screen.getByRole('combobox', { name: 'Temporada' })

  it('os jogos começam na temporada atual e seguem a escolha', async () => {
    const user = openTab('jogos', { seasons })
    serve(answers)
    expect(await screen.findByText('Caio')).toBeInTheDocument()
    expect(season()).toHaveTextContent('2027/1')
    expect(screen.queryByText('Davi')).not.toBeInTheDocument()

    await choose(user, 'Temporada', '2026/2')
    expect(await screen.findByText('Davi')).toBeInTheDocument()
    expect(screen.queryByText('Caio')).not.toBeInTheDocument()

    await choose(user, 'Temporada', 'Todos os jogos')
    expect(await screen.findByText('Caio')).toBeInTheDocument()
    expect(screen.getByText('Davi')).toBeInTheDocument()
  })

  it('avisa quando a temporada não tem jogos', async () => {
    openTab('jogos', { seasons })
    serve({ 'GET /api/championships/k1/game-days': [gameSummary({ date: '2026-12-13' })] })
    expect(await screen.findByText('Nenhum jogo nesta temporada')).toBeInTheDocument()
  })

  it('continua a mesma ao trocar de aba', async () => {
    const user = openTab('classificacao', { seasons })
    serve(answers)
    await screen.findByRole('combobox', { name: 'Temporada' })
    await choose(user, 'Temporada', '2026/2')
    for (const tab of ['Histórico', 'Duplas e rodízio', 'Jogos']) await user.click(screen.getByRole('tab', { name: tab }))
    expect(await screen.findByText('Davi')).toBeInTheDocument()
    expect(season()).toHaveTextContent('2026/2')
    await user.click(screen.getByRole('tab', { name: 'Histórico' }))
    expect(season()).toHaveTextContent('2026/2')
  })
})
