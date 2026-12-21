import { screen, waitFor, within } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { ClubDetails, Friendly, Home } from '../../api/types'
import { ana, bia, caio, clubDetails, clubProfile, clubSummary, friendly, homeFriendly } from '../../test/fixtures'
import { button, choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const club: ClubDetails = { ...clubDetails(), members: [ana, bia, caio].map((person) => ({ person, role: 'Member' })) }
const attendance = '/api/clubs/c1/friendlies/f1/attendance'

function openTab(list: Friendly[], details = club) {
  signIn()
  serve({ 'GET /api/clubs/c1': details, 'GET /api/clubs/c1/friendlies': list })
  return openSite('/clubes/c1?aba=amistosos')
}

async function typeWhen(user: UserEvent, date: string, time: string) {
  await user.click(screen.getByRole('spinbutton', { name: /^(Dia|Day)/ }))
  await user.keyboard(date)
  await user.type(screen.getByLabelText(/Horário/), time)
}

describe('amistosos do clube', () => {
  it('abre contra um time de fora do sistema, em qualquer modalidade e com limite', async () => {
    const user = openTab([])
    serve({ 'POST /api/clubs/c1/friendlies': { id: 'f1' } })
    await user.click(await screen.findByRole('button', { name: 'Abrir amistoso' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Abrir amistoso' }))
    await user.click(drawer.getByRole('radio', { name: 'Outro time, só pelo nome' }))
    await user.type(drawer.getByRole('textbox', { name: /Nome do adversário/ }), 'Bairro Novo')
    expect(await optionsOf(user, /Modalidade/)).toEqual(['Futebol 11', 'Futebol 7', 'Futsal', 'Vôlei', 'Basquete'])
    await choose(user, /Modalidade/, 'Basquete')
    expect(drawer.getByRole('button', { name: 'Abrir amistoso' })).toBeDisabled()
    await typeWhen(user, '10012050', '19:30')
    await user.type(drawer.getByLabelText(/Máximo de jogadores/), '12')
    await user.click(drawer.getByRole('button', { name: 'Abrir amistoso' }))
    await waitFor(() => expect(writes()).toEqual([{
      method: 'POST', url: '/api/clubs/c1/friendlies',
      body: { opponentClubId: null, opponentName: 'Bairro Novo', modality: 'Basketball', playsAt: new Date(2050, 0, 10, 19, 30).toISOString(), location: null, maxPlayers: 12 },
    }]))
  })

  it('abre contra um clube do sistema, e sem limite a lista é livre', async () => {
    const user = openTab([])
    serve({
      'POST /api/clubs/c1/friendlies': { id: 'f1' },
      ...Object.fromEntries(['es', 'est', 'estr', 'estre', 'estrel', 'estrela'].map((text) => [`GET /api/clubs/search?text=${text}`, [clubSummary(), { ...clubSummary('Member', clubProfile({ name: 'Estrela' })), id: 'c2' }]])),
    })
    await user.click(await screen.findByRole('button', { name: 'Abrir amistoso' }))
    await user.type(await screen.findByRole('textbox', { name: 'Procurar clube' }), 'estrela')
    // O próprio clube não aparece.
    await waitFor(async () => expect(await optionsOf(user, /Clube adversário/)).toEqual(['Estrela']))
    await choose(user, /Clube adversário/, 'Estrela')
    await typeWhen(user, '10012050', '19:30')
    await user.click(within(screen.getByRole('dialog', { name: 'Abrir amistoso' })).getByRole('button', { name: 'Abrir amistoso' }))
    await waitFor(() => expect(writes()[0]?.body).toMatchObject({ opponentClubId: 'c2', opponentName: null, modality: 'Futsal', maxPlayers: null }))
  })

  it('o membro põe o próprio nome, mas não abre amistoso nem mexe nos outros', async () => {
    const user = openTab([friendly({ canManage: false, canManageList: false, going: [bia] })], { ...club, myRole: 'Member' })
    serve({ [`PUT ${attendance}`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Colocar meu nome no amistoso contra Bairro Novo' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: attendance, body: { isGoing: true } }]))
    expect(screen.queryByRole('button', { name: 'Abrir amistoso' })).not.toBeInTheDocument()
    await user.click(button('Ver a lista do amistoso contra Bairro Novo'))
    await screen.findByRole('list', { name: 'Vão jogar (1)' })
    for (const name of ['Tirar Bia da lista', 'Colocar jogadores', 'Editar', 'Lançar placar', 'Cancelar amistoso']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
  })

  it('a diretoria vê as vagas e a suplência, tira e coloca nomes', async () => {
    const user = openTab([friendly({ maxPlayers: 1, isGoing: true, going: [bia], waiting: [ana] })])
    serve({ [`PUT ${attendance}`]: undefined })
    expect(await screen.findByText('1 de 1 vagas')).toBeInTheDocument()
    expect(screen.getByText('Você está na suplência')).toBeInTheDocument()
    await user.click(button('Ver a lista do amistoso contra Bairro Novo'))
    expect(within(await screen.findByRole('list', { name: 'Suplência' })).getByText('Ana (você)')).toBeInTheDocument()
    await user.click(button('Tirar Bia da lista'))
    await waitFor(() => expect(writes()).toHaveLength(1))
    await user.click(button('Colocar jogadores'))
    await screen.findByRole('dialog', { name: 'Colocar jogadores na lista' })
    expect(await optionsOf(user, /Membros do clube/)).toEqual(['Caio'])
    await choose(user, /Membros do clube/, 'Caio')
    await user.click(button('Colocar na lista'))
    await waitFor(() => expect(writes().map((w) => w.body)).toEqual([{ isGoing: false, personIds: ['p-bia'] }, { isGoing: true, personIds: ['p-caio'] }]))
  })

  it('editar mantém o que já estava preenchido', async () => {
    const user = openTab([friendly({ maxPlayers: 12 })])
    serve({ 'PUT /api/friendlies/f1': undefined })
    await user.click(await screen.findByRole('button', { name: 'Ver a lista do amistoso contra Bairro Novo' }))
    await user.click(await screen.findByRole('button', { name: 'Editar' }))
    await screen.findByRole('dialog', { name: 'Editar amistoso' })
    await user.click(button('Salvar'))
    await waitFor(() => expect(writes()).toEqual([{
      method: 'PUT', url: '/api/friendlies/f1',
      body: { opponentClubId: null, opponentName: 'Bairro Novo', modality: 'Volleyball', playsAt: '2050-01-10T12:00:00.000Z', location: 'Quadra 2', maxPlayers: 12 },
    }]))
  })

  it('o clube convidado aceita ou recusa, e o encerrado vai para os anteriores', async () => {
    const user = openTab([
      friendly({ status: 'Proposed', isHost: false, canManage: false, canAnswer: true, canAttend: false, canManageList: false }),
      friendly({ id: 'f2', opponentName: 'Antigo', status: 'Finished', score: 3, opponentScore: 1, canAttend: false, canManageList: false }),
    ])
    serve({ 'POST /api/friendlies/f1/answer': undefined })
    expect(within(await screen.findByRole('list', { name: 'Amistosos anteriores' })).getByText('Aurora 3 x 1 Antigo')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Colocar meu nome/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ver a lista do amistoso contra Bairro Novo' })).not.toBeInTheDocument()
    await user.click(button('Aceitar o amistoso contra Bairro Novo'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/friendlies/f1/answer', body: { accept: true } }]))
  })
})

it('a diretoria cria um jogador sem conta e ele já entra marcado', async () => {
  const user = openTab([friendly()])
  serve({ 'POST /api/clubs/c1/members': { id: 'p-novo' }, [`PUT ${attendance}`]: undefined })
  await user.click(await screen.findByRole('button', { name: 'Ver a lista do amistoso contra Bairro Novo' }))
  await user.click(await screen.findByRole('button', { name: 'Colocar jogadores' }))
  const drawer = within(await screen.findByRole('dialog', { name: 'Colocar jogadores na lista' }))
  await user.type(drawer.getByRole('textbox', { name: 'Jogador sem conta' }), ' Zeca ')
  await user.click(drawer.getByRole('button', { name: 'Criar' }))
  await waitFor(() => expect(drawer.getByRole('textbox', { name: 'Jogador sem conta' })).toHaveValue(''))
  await user.click(drawer.getByRole('button', { name: 'Colocar na lista' }))
  await waitFor(() => expect(writes()).toEqual([
    { method: 'POST', url: '/api/clubs/c1/members', body: { name: 'Zeca' } },
    { method: 'PUT', url: attendance, body: { isGoing: true, personIds: ['p-novo'] } },
  ]))
})

describe('aviso do amistoso no Início', () => {
  function openHome(home: Partial<Home>) {
    signIn('Member')
    serve({ 'GET /api/home': { games: [], friendlies: [], championships: [], alerts: [], ...home } satisfies Home })
    return openSite('/')
  }

  it('quem não respondeu recebe o aviso e responde ali mesmo', async () => {
    const user = openHome({ friendlies: [homeFriendly()] })
    serve({ [`PUT ${attendance}`]: undefined })
    expect(await screen.findByText('Amistoso do Clube Aurora contra Bairro Novo')).toBeInTheDocument()
    expect(screen.getByText(/Vôlei · Quadra 2 · 3 de 12 vagas/)).toBeInTheDocument()
    expect(screen.getByText('Falta responder')).toBeInTheDocument()
    await user.click(button(/^Não vou/))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: attendance, body: { isGoing: false } }]))
  })

  it('depois de responder, o aviso some e o amistoso fica nos próximos jogos', async () => {
    openHome({ friendlies: [homeFriendly({ isGoing: true })] })
    expect(await screen.findByRole('heading', { name: 'Amistoso contra Bairro Novo' })).toBeInTheDocument()
    expect(screen.getByText('Seu nome está na lista')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Colocar meu nome/ })).not.toBeInTheDocument()
  })

  it('o convite leva a diretoria para a aba de amistosos', async () => {
    const user = openHome({ alerts: [{ kind: 'FriendlyInvitation', clubId: 'c1', clubName: 'Clube Aurora', tournamentId: null, text: 'Estrela convidou o clube para um amistoso.' }] })
    serve({ 'GET /api/clubs/c1/friendlies': [] })
    await user.click(await screen.findByRole('button', { name: 'Responder' }))
    expect(await screen.findByText('Nenhum amistoso aberto')).toBeInTheDocument()
  })
})
