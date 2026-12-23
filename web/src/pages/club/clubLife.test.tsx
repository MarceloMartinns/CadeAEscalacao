import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { BetMarket, ClubBets, ClubDetails, ClubRecords, TopicDetails, TopicSummary } from '../../api/types'
import { ana, bia, caio, clubDetails } from '../../test/fixtures'
import { choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const club: ClubDetails = { ...clubDetails('Member'), members: [ana, bia, caio].map((person) => ({ person, role: 'Member' })) }

function openTab(tab: string, answers: Record<string, unknown>, details = club) {
  signIn(details.myRole)
  serve({ 'GET /api/clubs/c1': details, ...answers })
  return openSite(`/clubes/c1?aba=${tab}`)
}

const topic = (change: Partial<TopicSummary> = {}): TopicSummary => ({
  id: 't1', title: 'Camisa de 2027', author: bia, createdAt: '2026-12-20T22:00:00Z', lastActivityAt: '2026-12-20T22:00:00Z', isPoll: true, comments: 1, likes: 2, likedByMe: false, ...change,
})

const details = (change: Partial<TopicDetails> = {}): TopicDetails => ({
  id: 't1', title: 'Camisa de 2027', body: 'Escolham a de 2027', author: bia, createdAt: '2026-12-20T22:00:00Z', likes: 2, likedByMe: false, canDelete: false,
  options: [{ id: 'o1', text: 'Verde', votes: 3 }, { id: 'o2', text: 'Branca', votes: 1 }], myOptionId: null,
  comments: [{ id: 'k1', author: caio, text: 'Verde, claro', createdAt: '2026-12-20T23:00:00Z', likes: 0, likedByMe: false, canDelete: true }],
  ...change,
})

describe('resenha', () => {
  it('cria uma enquete só com as opções preenchidas e abre o tópico criado', async () => {
    const user = openTab('resenha', { 'GET /api/clubs/c1/topics': [], 'POST /api/clubs/c1/topics': { id: 't1' }, 'GET /api/topics/t1': details() })
    expect(await screen.findByText('Nenhum tópico ainda')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Novo tópico' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Novo tópico' }))
    await user.type(drawer.getByRole('textbox', { name: /Título/ }), 'Camisa de 2027')
    await user.click(drawer.getByRole('switch', { name: 'Fazer uma enquete' }))
    await user.type(drawer.getByRole('textbox', { name: 'Opção 1' }), 'Verde')
    expect(drawer.getByRole('button', { name: 'Publicar' })).toBeDisabled()
    await user.click(drawer.getByRole('button', { name: 'Adicionar opção' }))
    await user.type(drawer.getByRole('textbox', { name: 'Opção 3' }), 'Branca')
    await user.click(drawer.getByRole('button', { name: 'Publicar' }))

    await waitFor(() => expect(writes()).toEqual([
      { method: 'POST', url: '/api/clubs/c1/topics', body: { title: 'Camisa de 2027', body: null, options: ['Verde', 'Branca'] } },
    ]))
    expect(await screen.findByRole('dialog', { name: 'Camisa de 2027' })).toBeInTheDocument()
  })

  it('no tópico, vota, curte, comenta e apaga o próprio comentário', async () => {
    const user = openTab('resenha', {
      'GET /api/clubs/c1/topics': [topic()], 'GET /api/topics/t1': details(),
      'PUT /api/topics/t1/vote': undefined, 'PUT /api/topics/t1/like': undefined, 'POST /api/topics/t1/comments': { id: 'k2' }, 'DELETE /api/topics/t1/comments/k1': undefined,
    })
    await user.click(await screen.findByRole('button', { name: /Camisa de 2027/ }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Camisa de 2027' }))
    expect(await drawer.findByText('Escolham a de 2027')).toBeInTheDocument()
    expect(drawer.getByRole('progressbar', { name: 'Verde: 3 votos' })).toHaveAttribute('aria-valuenow', '75')
    expect(drawer.queryByRole('button', { name: 'Apagar tópico' })).not.toBeInTheDocument()

    await user.click(drawer.getByRole('button', { name: 'Votar em Branca' }))
    await user.click(drawer.getByRole('button', { name: 'Curtir o tópico (2 curtidas)' }))
    await user.type(drawer.getByRole('textbox', { name: 'Seu comentário' }), 'Branca!')
    await user.click(drawer.getByRole('button', { name: 'Comentar' }))
    await user.click(drawer.getByRole('button', { name: 'Apagar o comentário de Caio' }))

    await waitFor(() => expect(writes()).toEqual([
      { method: 'PUT', url: '/api/topics/t1/vote', body: { optionId: 'o2' } },
      { method: 'PUT', url: '/api/topics/t1/like', body: { liked: true } },
      { method: 'POST', url: '/api/topics/t1/comments', body: { text: 'Branca!' } },
      { method: 'DELETE', url: '/api/topics/t1/comments/k1', body: undefined },
    ]))
    expect(drawer.getByRole('textbox', { name: 'Seu comentário' })).toHaveValue('')
  })

  it('quem pode apagar o tópico confirma antes', async () => {
    const user = openTab('resenha', { 'GET /api/clubs/c1/topics': [topic()], 'GET /api/topics/t1': details({ canDelete: true }), 'DELETE /api/topics/t1': undefined })
    await user.click(await screen.findByRole('button', { name: /Camisa de 2027/ }))
    await user.click(await screen.findByRole('button', { name: 'Apagar tópico' }))
    const confirm = within(await screen.findByRole('dialog', { name: 'Apagar tópico' }))
    await user.click(confirm.getByRole('button', { name: 'Apagar' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'DELETE', url: '/api/topics/t1', body: undefined }]))
  })
})

const market = (change: Partial<BetMarket> = {}): BetMarket => ({
  kind: 'Friendly', id: 'f1', title: 'Amistoso contra Bairro', subtitle: '10/01/2027 09:00', closesAt: '2027-01-10T12:00:00Z', status: 'Open', pool: 400,
  options: [{ key: 'Win', label: 'Vitória do Clube', stake: 100, bettors: 1 }, { key: 'Draw', label: 'Empate', stake: 0, bettors: 0 }, { key: 'Loss', label: 'Vitória do Bairro', stake: 300, bettors: 1 }],
  mine: null, winningKeys: [], ...change,
})

const bets = (change: Partial<ClubBets> = {}): ClubBets => ({
  available: 900, markets: [market()], bettors: [{ person: ana, balance: 1300, hits: 1 }, { person: bia, balance: 900, hits: 0 }], ...change,
})

describe('bets', () => {
  it('aposta no amistoso dentro do saldo', async () => {
    const user = openTab('bets', { 'GET /api/clubs/c1/bets': bets(), 'PUT /api/clubs/c1/bets/friendlies/f1': undefined })
    expect(await screen.findByText('Seus pontos: 900')).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'Ranking dos apostadores' })).getAllByRole('listitem').map((item) => item.textContent)).toEqual([
      expect.stringMatching(/1º Ana1 acerto1\.300 pontos$/), expect.stringMatching(/2º Bia0 acertos900 pontos$/),
    ])

    await user.click(screen.getByRole('button', { name: 'Apostar: Amistoso contra Bairro' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Amistoso contra Bairro' }))
    await user.click(drawer.getByRole('radio', { name: 'Vitória do Bairro (300 pontos apostados)' }))
    await user.type(drawer.getByLabelText(/Pontos/), '901')
    expect(drawer.getByRole('button', { name: 'Apostar' })).toBeDisabled()
    await user.clear(drawer.getByLabelText(/Pontos/))
    await user.type(drawer.getByLabelText(/Pontos/), '150')
    await user.click(drawer.getByRole('button', { name: 'Apostar' }))

    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/clubs/c1/bets/friendlies/f1', body: { pick: 'Loss', amount: 150 } }]))
  })

  it('na temporada escolhe quem termina em 1º, e pode retirar a aposta', async () => {
    const season = market({
      kind: 'Season', id: 's1', title: 'Quem termina em 1º: Domingo', subtitle: 'Temporada 2027', closesAt: null,
      options: [{ key: 'p-ana', label: 'Ana', stake: 200, bettors: 1 }, { key: 'p-bia', label: 'Bia', stake: 0, bettors: 0 }], mine: { pick: 'p-ana', amount: 200, payout: null },
    })
    const user = openTab('bets', { 'GET /api/clubs/c1/bets': bets({ markets: [season] }), 'DELETE /api/clubs/c1/bets/seasons/s1': undefined })
    expect(await screen.findByText('Sua aposta: 200 pontos em Ana')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Mudar a aposta: Quem termina em 1º: Domingo' }))
    expect(await optionsOf(user, /Quem termina em 1º/)).toEqual(['Ana (200 pontos apostados)', 'Bia'])
    await user.click(screen.getByRole('button', { name: 'Retirar minha aposta' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'DELETE', url: '/api/clubs/c1/bets/seasons/s1', body: undefined }]))
  })

  it('depois do resultado mostra quem ganhou e quanto voltou', async () => {
    openTab('bets', { 'GET /api/clubs/c1/bets': bets({ markets: [market({ status: 'Settled', winningKeys: ['Win'], mine: { pick: 'Win', amount: 100, payout: 400 } })] }) })
    expect(await screen.findByText('Resultado: Vitória do Clube')).toBeInTheDocument()
    expect(screen.getByText('Você recebeu 400 pontos')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Apostar/ })).not.toBeInTheDocument()
  })
})

const records = (change: Partial<ClubRecords> = {}): ClubRecords => ({
  canManage: false,
  seasons: [
    { championshipId: 'ch1', championshipName: 'Domingo', seasonId: 's26', seasonName: 'Temporada 2026', startsOn: '2026-01-01' },
    { championshipId: 'ch1', championshipName: 'Domingo', seasonId: 's25', seasonName: 'Temporada 2025', startsOn: '2025-01-01' },
  ],
  records: [{
    id: 'r1', title: 'Gols em 1 jogo',
    marks: [{ id: 'm1', person: ana, value: 8, seasonId: 's25', date: null }, { id: 'm2', person: bia, value: 5, seasonId: 's26', date: '2026-10-27' }],
  }],
  ...change,
})

describe('recordes', () => {
  it('mostra o recorde de todos os tempos e o de cada temporada', async () => {
    const user = openTab('recordes', { 'GET /api/clubs/c1/records': records() })
    const list = await screen.findByRole('list', { name: 'Recordes' })
    expect(within(list).getByText('8')).toBeInTheDocument()
    expect(within(list).getByText('Ana')).toBeInTheDocument()
    expect(within(list).getByText('Temporada 2025')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Novo recorde' })).not.toBeInTheDocument()

    await choose(user, /Temporada/, 'Domingo · Temporada 2026')
    expect(within(list).getByText('5')).toBeInTheDocument()
    expect(within(list).getByText('Bia')).toBeInTheDocument()
    expect(within(list).getByText('27/10/2026')).toBeInTheDocument()
  })

  it('a diretoria cria o recorde e lança uma marca numa temporada', async () => {
    const board = { ...club, myRole: 'President' as const }
    const user = openTab('recordes', {
      'GET /api/clubs/c1/records': records({ canManage: true, records: [] }),
      'POST /api/clubs/c1/records': { id: 'r1' },
    }, board)
    await user.click(await screen.findByRole('button', { name: 'Novo recorde' }))
    await user.type(await screen.findByRole('textbox', { name: /Recorde/ }), 'Gols em 1 jogo')
    serve({ 'GET /api/clubs/c1/records': records({ canManage: true, records: [{ id: 'r1', title: 'Gols em 1 jogo', marks: [] }] }), 'POST /api/records/r1/marks': { id: 'm9' } })
    await user.click(screen.getByRole('button', { name: 'Criar' }))

    const drawer = within(await screen.findByRole('dialog', { name: 'Gols em 1 jogo' }))
    await choose(user, /Jogador/, 'Caio')
    await user.type(drawer.getByLabelText(/Valor/), '6')
    await choose(user, /^Temporada/, 'Domingo · Temporada 2026')
    await user.click(drawer.getByRole('button', { name: 'Lançar marca' }))

    await waitFor(() => expect(writes()).toEqual([
      { method: 'POST', url: '/api/clubs/c1/records', body: { title: 'Gols em 1 jogo' } },
      { method: 'POST', url: '/api/records/r1/marks', body: { personId: 'p-caio', value: 6, seasonId: 's26', date: null } },
    ]))
  })
})
