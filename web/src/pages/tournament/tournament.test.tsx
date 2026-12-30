import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import type { TournamentDetails } from '../../api/types'
import { ana, bia, caio, clubSummary, davi } from '../../test/fixtures'
import { button, choose, chooseColor, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'
import { entrant, fixture, teamEntrant, tournament, tournamentSummary } from '../../test/tournament'

const url = '/api/tournaments/t1'
/** O campeonato é da Bia, e eu não organizo. */
const visitor = { isOrganizer: false, canDelete: false, creatorId: bia.id, organizers: [bia] }

function open(details: TournamentDetails) {
  serve({ [`GET ${url}`]: details })
  return openSite('/torneios/t1')
}

beforeEach(() => signIn('Member'))

describe('lista de campeonatos', () => {
  it('fica no menu, separa os meus dos públicos e procura', async () => {
    serve({
      'GET /api/tournaments': [tournamentSummary({ name: 'Liga da Ana', myRole: 'Organizer', isPublic: false }), tournamentSummary({ id: 't2', name: 'Copa Convite', myRole: 'Invited' })],
      'GET /api/tournaments/public': [tournamentSummary({ id: 't3', name: 'Aberto de Tênis', kind: 'Individual', modality: null, sport: 'Tênis', competitors: 4 })],
      'GET /api/tournaments/public?text=sinuca': [],
    })
    const user = openSite('/')
    await user.click(await screen.findByRole('link', { name: /^Campeonatos/ }))

    expect(await screen.findByText('Liga da Ana')).toBeInTheDocument()
    expect(screen.getByText('Você organiza')).toBeInTheDocument()
    expect(screen.getByText('Privado')).toBeInTheDocument()
    expect(screen.getByText('Convite para responder')).toBeInTheDocument()
    expect(screen.getByText('Tênis · Individual · Pontos corridos')).toBeInTheDocument()
    expect(screen.getByText('4 competidores')).toBeInTheDocument()

    await user.type(screen.getByRole('searchbox', { name: 'Nome ou esporte' }), 'sinuca{Enter}')
    expect(await screen.findByText('Nenhum campeonato encontrado')).toBeInTheDocument()
  })

  it('qualquer pessoa cria, com outro esporte e só para convidados', async () => {
    serve({ 'GET /api/tournaments': [], 'GET /api/tournaments/public': [], 'POST /api/tournaments': { id: 't1' }, [`GET ${url}`]: tournament() })
    const user = openSite('/torneios')
    await user.click(await screen.findByRole('button', { name: 'Criar campeonato' }))
    const drawer = within(await screen.findByRole('dialog'))
    await user.type(drawer.getByRole('textbox', { name: /Nome do campeonato/ }), 'Aberto da Rua')
    await user.click(drawer.getByRole('radio', { name: /Um contra um/ }))
    await user.click(drawer.getByRole('radio', { name: /Privado/ }))
    await choose(user, 'Modalidade', 'Outra')
    await user.type(drawer.getByRole('textbox', { name: /Esporte ou jogo/ }), 'Tênis')
    await user.click(drawer.getByRole('group', { name: /Data de fim/ }))
    await user.keyboard('31122050')
    await user.click(drawer.getByRole('button', { name: 'Criar campeonato' }))

    await waitFor(() => expect(writes()).toHaveLength(1))
    expect(writes()[0]).toMatchObject({ method: 'POST', url: '/api/tournaments', body: { name: 'Aberto da Rua', kind: 'Individual', isPublic: false, modality: null, sport: 'Tênis', allowsDraw: false, endsOn: '2050-12-31' } })
    expect(await screen.findByRole('heading', { level: 1, name: 'Copa do Bairro' })).toBeInTheDocument()
  })
})

describe('campeonato aberto', () => {
  it('o organizador aceita e recusa pedidos', async () => {
    const user = open(tournament({ entrants: [teamEntrant('e1', 'Raios', bia, [bia], { status: 'Requested' }), teamEntrant('e2', 'Trovões', caio, [caio], { status: 'Requested' })] }))
    serve({ [`POST ${url}/entrants/e1/accept`]: undefined, [`DELETE ${url}/entrants/e2`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Aceitar Raios' }))
    await waitFor(() => expect(button('Recusar Trovões')).toBeEnabled())
    await user.click(button('Recusar Trovões'))
    await waitFor(() => expect(writes().map((w) => `${w.method} ${w.url}`)).toEqual([`POST ${url}/entrants/e1/accept`, `DELETE ${url}/entrants/e2`]))
    expect(button('Sortear e começar')).toBeDisabled()
  })

  it('chama outros organizadores, e quem criou não pode sair', async () => {
    const user = open(tournament({ organizers: [ana, bia] }))
    serve({ 'GET /api/tournaments/people?text=ca': [bia, caio], [`PUT ${url}/organizers/${caio.id}`]: undefined, [`DELETE ${url}/organizers/${bia.id}`]: undefined })
    const list = within(await screen.findByRole('list', { name: 'Organizadores' }))
    expect(list.queryByRole('button', { name: /Tirar Ana/ })).not.toBeInTheDocument()
    await user.click(list.getByRole('button', { name: 'Tirar Bia da organização' }))
    await user.click(button('Adicionar'))
    await user.type(await screen.findByRole('searchbox', { name: 'Procurar pessoa' }), 'ca')
    await user.click(await screen.findByRole('button', { name: 'Adicionar Caio' }))
    expect(screen.queryByRole('button', { name: 'Adicionar Bia' })).not.toBeInTheDocument()
    await waitFor(() => expect(writes().map((w) => w.method)).toEqual(['DELETE', 'PUT']))
  })

  it('no individual, quem foi convidado aceita', async () => {
    const user = open(tournament({ ...visitor, entrants: [entrant('e1', 'Ana', { status: 'Invited', isMine: true, personId: ana.id })] }, { kind: 'Individual' }))
    serve({ [`POST ${url}/entry`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Aceitar' }))
    await waitFor(() => expect(writes()).toHaveLength(1))
    expect(screen.queryByRole('button', { name: 'Pedir para entrar' })).not.toBeInTheDocument()
  })

  it('no individual público, quem não foi convidado pede para entrar', async () => {
    const user = open(tournament(visitor, { kind: 'Individual' }))
    serve({ [`POST ${url}/entry`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Pedir para entrar' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: `${url}/entry`, body: {} }]))
  })

  it('quem recusa o convite de um privado volta para a lista', async () => {
    const user = open(tournament({ ...visitor, entrants: [entrant('e1', 'Ana', { status: 'Invited', isMine: true, personId: ana.id })] }, { kind: 'Individual', isPublic: false }))
    serve({ [`DELETE ${url}/entrants/e1`]: undefined, 'GET /api/tournaments': [], 'GET /api/tournaments/public': [] })
    await user.click(await screen.findByRole('button', { name: 'Recusar' }))
    expect(await screen.findByText('Você ainda não está em nenhum campeonato')).toBeInTheDocument()
  })

  it('a pessoa inscreve a equipe com jogadores com e sem conta', async () => {
    const user = open(tournament({ ...visitor, entrants: [teamEntrant('e1', 'Raios', bia, [bia])] }))
    serve({ 'GET /api/tournaments/people?text=da': [bia, davi], [`POST ${url}/entry`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Inscrever minha equipe' }))
    const drawer = within(await screen.findByRole('dialog'))
    await user.type(drawer.getByRole('textbox', { name: /Nome da equipe/ }), 'Trovões')
    await chooseColor(user, 'Cor da equipe', 'Azul')
    // Enter na busca não envia a inscrição, e um formulário não pode ficar dentro de outro.
    await user.type(drawer.getByRole('searchbox', { name: 'Procurar jogador com conta' }), 'da{Enter}')
    expect(document.querySelector('form form')).toBeNull()
    await user.click(await drawer.findByRole('button', { name: 'Adicionar Davi' }))
    expect(drawer.queryByRole('button', { name: 'Adicionar Bia' })).not.toBeInTheDocument()
    await user.type(drawer.getByRole('textbox', { name: 'Jogador sem conta' }), 'Zeca{Enter}')
    await user.click(drawer.getByRole('button', { name: 'Inscrever' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: `${url}/entry`, body: { team: { name: 'Trovões', color: '#1D4ED8', personIds: [ana.id, davi.id], guestNames: ['Zeca'] } } }]))
  })

  it('quem foi posto numa equipe vê os jogadores e pode sair', async () => {
    const user = open(tournament({ ...visitor, entrants: [teamEntrant('e1', 'Raios', bia, [bia, ana])] }))
    serve({ [`DELETE ${url}/players/me`]: undefined })
    await user.click(await screen.findByRole('button', { name: /^Raios/ }))
    const drawer = within(await screen.findByRole('dialog'))
    expect(drawer.getByText('2 jogadores')).toBeInTheDocument()
    expect(drawer.queryByRole('button', { name: 'Editar equipe' })).not.toBeInTheDocument()
    await user.click(drawer.getByRole('button', { name: 'Sair da equipe' }))
    await waitFor(() => expect(writes()).toHaveLength(1))
  })

  it('entre clubes, só a diretoria inscreve o clube', async () => {
    const details = tournament({ ...visitor }, { kind: 'Clubs' })
    signIn('President')
    serve({ 'GET /api/clubs': [clubSummary('President'), { ...clubSummary('Member'), id: 'c2' }], [`POST ${url}/entry`]: undefined })
    const user = open(details)
    await user.click(await screen.findByRole('button', { name: 'Inscrever meu clube' }))
    expect(await optionsOf(user, 'Clube')).toEqual(['Clube Aurora'])
    await user.click(button('Inscrever'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: `${url}/entry`, body: { clubId: 'c1' } }]))
  })

  it('avisa que os pedidos sem resposta ficam de fora do sorteio', async () => {
    const user = open(tournament({ entrants: [entrant('e1', 'Bia'), entrant('e2', 'Caio'), entrant('e3', 'Davi', { status: 'Requested' })] }, { kind: 'Individual' }))
    await user.click(await screen.findByRole('button', { name: 'Sortear e começar' }))
    expect(await screen.findByText(/se encerram com 2 competidores/)).toBeInTheDocument()
    expect(screen.getByText(/Há 1 pedido ou convite sem resposta/)).toBeInTheDocument()
  })

  it('em outro esporte sem empate, o placar igual não passa', async () => {
    const user = open(tournament(
      { status: 'Rounds', entrants: [entrant('e1', 'Bia'), entrant('e2', 'Caio')], fixtures: [fixture('e1', 'e2')] },
      { kind: 'Individual', modality: null, sport: 'Tênis', allowsDraw: false },
    ))
    serve({ [`PUT ${url}/fixtures/x1/result`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Lançar placar: Bia x Caio' }))
    await user.type(screen.getByRole('spinbutton', { name: 'Bia' }), '2')
    await user.type(screen.getByRole('spinbutton', { name: 'Caio' }), '2')
    expect(screen.getByText('Este campeonato não tem empate.')).toBeInTheDocument()
    expect(button('Salvar placar')).toBeDisabled()
    await user.clear(screen.getByRole('spinbutton', { name: 'Caio' }))
    await user.type(screen.getByRole('spinbutton', { name: 'Caio' }), '1')
    await user.click(button('Salvar placar'))
    await waitFor(() => expect(writes()[0].body).toEqual({ homeScore: 2, awayScore: 1, penalties: null, stats: [] }))
  })

  it('o placar aceita quantos gols cada jogador fez, sem obrigar', async () => {
    const none = { goals: 0, assists: 0, yellowCards: 0, redCards: 0 }
    const played = fixture('e1', 'e2', { homeScore: 4, awayScore: 1, winnerId: 'e1', stats: [{ ...none, playerId: 'e1-p-bia', goals: 3 }, { ...none, playerId: 'e2-p-caio', yellowCards: 1 }] })
    const user = open(tournament({ status: 'Rounds', entrants: [teamEntrant('e1', 'Raios', bia, [bia, ana]), teamEntrant('e2', 'Trovões', caio, [caio])], fixtures: [played] }))
    serve({ [`PUT ${url}/fixtures/x1/result`]: undefined })
    expect(await screen.findByText('Bia (3)')).toBeInTheDocument()
    expect(screen.getByText('Amarelos: Caio')).toBeInTheDocument()
    // A soma dos jogos, com os artilheiros primeiro.
    await user.click(screen.getByRole('tab', { name: 'Estatísticas' }))
    const rows = within(screen.getByRole('table', { name: 'Gols, assistências e cartões' })).getAllByRole('row').slice(1)
    expect(rows.map((row) => row.textContent)).toEqual(['BiaRaios3000', 'CaioTrovões0010'])
    await user.click(screen.getByRole('tab', { name: 'Jogos' }))
    await user.click(button('Corrigir placar: Raios x Trovões'))
    const drawer = within(await screen.findByRole('dialog'))
    expect(drawer.getByText('3 de 4 com autor')).toBeInTheDocument()
    await user.click(drawer.getByRole('button', { name: 'Mais um gol de Ana' }))
    expect(drawer.getByText('4 de 4 com autor')).toBeInTheDocument()
    expect(drawer.getByText('0 de 1 com autor')).toBeInTheDocument()

    // Baixar o placar depois não pode deixar gols sobrando.
    await user.clear(drawer.getByRole('spinbutton', { name: 'Raios (gols)' }))
    await user.type(drawer.getByRole('spinbutton', { name: 'Raios (gols)' }), '2')
    expect(drawer.getByText('Passou do placar: 4 de 2')).toBeInTheDocument()
    expect(button('Salvar placar')).toBeDisabled()
    await user.click(drawer.getByRole('button', { name: 'Tirar gol de Bia' }))
    await user.click(drawer.getByRole('button', { name: 'Tirar gol de Bia' }))
    await user.click(button('Salvar placar'))
    await waitFor(() => expect(writes()[0].body).toEqual({ homeScore: 2, awayScore: 1, penalties: null, stats: [
      { ...none, playerId: 'e1-p-bia', goals: 1 }, { ...none, playerId: 'e2-p-caio', yellowCards: 1 }, { ...none, playerId: 'e1-p-ana', goals: 1 },
    ] }))
  })

  it('excluir pede confirmação e volta para a lista', async () => {
    const user = open(tournament())
    serve({ [`DELETE ${url}`]: undefined, 'GET /api/tournaments': [], 'GET /api/tournaments/public': [] })
    await user.click(await screen.findByRole('button', { name: 'Excluir' }))
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Excluir' }))
    expect(await screen.findByText('Você ainda não está em nenhum campeonato')).toBeInTheDocument()
  })
})

describe('campeonato interno do clube', () => {
  const internal = (change: Partial<TournamentDetails> = {}) => tournament({
    club: { id: 'c1', name: 'Clube Aurora' }, creatorId: null, organizers: [],
    candidates: [{ person: ana, age: 45 }, { person: bia, age: 41 }, { person: caio, age: 22 }, { person: davi, age: null }], ...change,
  }, { isPublic: false })

  it('monta a equipe só com membros e marca por faixa de idade', async () => {
    const user = open(internal({ entrants: [teamEntrant('e1', 'Novos', null, [caio])] }))
    serve({ [`POST ${url}/entrants`]: { id: 'e2' } })
    await user.click(await screen.findByRole('button', { name: 'Criar equipe' }))
    const drawer = within(await screen.findByRole('dialog'))
    expect(drawer.queryByRole('searchbox')).not.toBeInTheDocument()
    expect(await optionsOf(user, 'Jogadores')).toEqual(['Ana · 45 anos', 'Bia · 41 anos', 'Caio · 22 anos · Novos', 'Davi'])
    expect(drawer.getByText(/1 sem idade no cadastro/)).toBeInTheDocument()

    await user.type(drawer.getByRole('textbox', { name: /Nome da equipe/ }), 'Mais de 40')
    await chooseColor(user, 'Cor da equipe', 'Verde')
    await user.type(drawer.getByRole('spinbutton', { name: /^De/ }), '40')
    await user.click(await drawer.findByRole('button', { name: 'Marcar 2 jogadores' }))
    await user.click(drawer.getByRole('button', { name: 'Criar equipe' }))
    await waitFor(() => expect(writes()[0].body).toEqual({ team: { name: 'Mais de 40', color: '#15803D', personIds: [ana.id, bia.id], guestNames: [] } }))
  })

  it('não tem convites, organizadores nem visibilidade', async () => {
    open(internal())
    expect(await screen.findByText('Sem equipes por enquanto')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Convidar' })).not.toBeInTheDocument()
    expect(screen.queryByText('Organizadores')).not.toBeInTheDocument()
    expect(screen.queryByText('Público')).not.toBeInTheDocument()
    expect(screen.queryByText('Privado')).not.toBeInTheDocument()
  })

  it('a aba do clube mostra os dois tipos', async () => {
    signIn('President')
    serve({ 'GET /api/clubs/c1/tournaments': [tournamentSummary({ name: 'Titulares x Reservas', competitors: 2 })] })
    const user = openSite('/clubes/c1?aba=campeonatos')
    expect(await screen.findByText('Titulares x Reservas')).toBeInTheDocument()
    expect(screen.getByText('2 equipes')).toBeInTheDocument()
    expect(button('Criar individual')).toBeInTheDocument()
    await user.click(button('Criar por equipes'))
    const drawer = within(await screen.findByRole('dialog'))
    expect(drawer.queryByRole('radio')).not.toBeInTheDocument()
    expect(await optionsOf(user, 'Modalidade')).toEqual(['Futsal', 'Vôlei'])
  })
})

it('o aviso do Início leva ao campeonato', async () => {
  serve({ 'GET /api/home': { games: [], friendlies: [], championships: [], alerts: [{ kind: 'Tournament', clubId: null, title: 'Copa do Bairro', tournamentId: 't1', text: 'Você foi convidado para o campeonato.' }] }, [`GET ${url}`]: tournament() })
  const user = openSite('/')
  await user.click(await screen.findByRole('button', { name: 'Responder' }))
  expect(await screen.findByRole('heading', { level: 1, name: 'Copa do Bairro' })).toBeInTheDocument()
})
