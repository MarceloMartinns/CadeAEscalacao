import { screen, waitFor, within } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { GameDayDetails, Person, PersonSkills, SeasonProfiles } from '../../api/types'
import { ana, bia, caio, championship, clubDetails, davi, enzo, fabi, gameDay, gameEntry, gameSummary, playerProfile } from '../../test/fixtures'
import { button, choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const skills = [{ id: 's1', name: 'Passe' }, { id: 's2', name: 'Força' }]
const rated = (who: Person, passe: number | null, forca: number | null): PersonSkills => ({
  person: who, skills: [passe, forca].map((average, index) => ({ skillId: skills[index].id, average, votes: average === null ? 0 : 1, myScore: null })),
})
const season: SeasonProfiles = {
  seasonName: 'Temporada 2026', usesFeet: true, hiddenGames: 0,
  players: [
    playerProfile(caio, { age: 30, weightKg: 80, heightCm: 180, preferredFoot: 'Left', seasonAverage: 3.5, ratedGames: 2 }),
    playerProfile(davi, { age: 41, weightKg: 71.5, heightCm: 171, preferredFoot: 'Right' }),
    playerProfile(enzo), playerProfile(fabi),
  ],
}

function openGame(day: GameDayDetails) {
  signIn()
  serve({
    'GET /api/game-days/g1': day,
    'GET /api/championships/k1': championship(),
    'GET /api/championships/k1/profiles?seasonId=s1': season,
    'GET /api/clubs/c1': { ...clubDetails(), skills },
    'GET /api/clubs/c1/votes': [rated(caio, 4, 5), rated(davi, 3, null), rated(enzo, null, null)],
  })
  return openSite('/jogos/g1')
}

const pickSide = (user: UserEvent, name: string, side: 'A' | 'B') =>
  user.click(within(screen.getByRole('group', { name: `Time de ${name}` })).getByRole('button', { name: `Time ${side}` }))

/** Ana e Bia (professora e dupla) mais quatro para dividir. */
const six = [ana, bia, caio, davi, enzo, fabi].map((who) => gameEntry(who))

describe('enviar no WhatsApp', () => {
  it('qualquer membro confere e muda o texto, e o WhatsApp abre com ele', async () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null)
    const user = openGame(gameDay({}, { isBoard: false, canManageList: false, canSetPartner: false, canAssignSides: false }))
    await user.click(await screen.findByRole('button', { name: 'Enviar no WhatsApp' }))
    const message = await screen.findByRole<HTMLTextAreaElement>('textbox', { name: 'Mensagem' })
    expect(message.value).toMatch(/^\*Domingo\*[^]*1\. Ana\n2\. Bia/)
    // No computador local, o endereço não serviria para os outros.
    expect(message.value).not.toContain('localhost')

    await user.type(message, ' Bora & sem atraso!')
    await user.click(button('Copiar texto'))
    expect(await navigator.clipboard.readText()).toBe(message.value)
    await user.click(button('Abrir WhatsApp'))
    const address = new URL(String(open.mock.calls[0][0]))
    expect(address.origin + address.pathname).toBe('https://wa.me/')
    expect(address.searchParams.get('text')).toBe(message.value)
    expect(message.value).toContain('Bora & sem atraso!')
    expect(writes()).toEqual([])
    open.mockRestore()
  })
})

describe('lista do jogo', () => {
  it('coloca vários jogadores de uma vez, na ordem marcada, e só quem está fora da lista', async () => {
    const user = openGame(gameDay())
    serve({ 'POST /api/game-days/g1/entries': undefined })
    await user.click(await screen.findByRole('button', { name: 'Colocar jogadores' }))
    await screen.findByRole('dialog', { name: 'Colocar jogadores na lista' })
    expect(await optionsOf(user, /Membros do clube/)).toEqual(['Enzo (mensalista)', 'Fabi (mensalista)'])
    await choose(user, /Membros do clube/, 'Fabi (mensalista)', 'Enzo (mensalista)')
    await user.click(button('Colocar 2 na lista'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/game-days/g1/entries', body: { personIds: ['p-fabi', 'p-enzo'] } }]))
  })

  it('a diretoria cria quem não tem conta, que entra no clube e já fica marcado', async () => {
    const user = openGame(gameDay())
    serve({
      'POST /api/clubs/c1/members': { id: 'p-novo' },
      'POST /api/game-days/g1/entries': undefined,
    })
    await user.click(await screen.findByRole('button', { name: 'Colocar jogadores' }))
    await user.type(await screen.findByRole('textbox', { name: 'Jogador sem conta' }), 'Zeca{Enter}')
    await waitFor(() => expect(writes()).toHaveLength(1))
    await user.click(button('Colocar na lista'))
    await waitFor(() => expect(writes()).toEqual([
      { method: 'POST', url: '/api/clubs/c1/members', body: { name: 'Zeca' } },
      { method: 'POST', url: '/api/game-days/g1/entries', body: { personIds: ['p-novo'] } },
    ]))
  })

  it('quem não é professor nem da diretoria só mexe no próprio nome', async () => {
    openGame(gameDay({}, { isBoard: false, canManageList: false, canSetPartner: false, canAssignSides: false, myEntryId: 'e-caio' }))
    expect(await screen.findByRole('button', { name: 'Não vou, tirar meu nome' })).toBeInTheDocument()
    expect(button('Tirar Caio da lista')).toBeInTheDocument()
    for (const name of ['Tirar Davi da lista', 'Colocar jogadores', 'Cancelar jogo', 'Iniciar escalação']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.queryByRole('combobox', { name: 'Professor' })).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: 'Dupla' })).not.toBeInTheDocument()
  })

  it('o professor coloca e tira qualquer jogador, mas não cancela o jogo', async () => {
    const user = openGame(gameDay({}, { isBoard: false }))
    serve({ 'POST /api/game-days/g1/entries': undefined, 'DELETE /api/game-days/g1/entries/e-davi': undefined })
    await user.click(await screen.findByRole('button', { name: 'Tirar Davi da lista' }))
    await waitFor(() => expect(writes()).toHaveLength(1))
    await user.click(button('Colocar jogadores'))
    await screen.findByRole('dialog', { name: 'Colocar jogadores na lista' })
    // Criar jogador sem conta é da diretoria.
    expect(screen.queryByRole('textbox', { name: 'Jogador sem conta' })).not.toBeInTheDocument()
    await choose(user, /Membros do clube/, 'Enzo (mensalista)')
    await user.click(button('Colocar na lista'))
    await waitFor(() => expect(writes()).toEqual([
      { method: 'DELETE', url: '/api/game-days/g1/entries/e-davi', body: undefined },
      { method: 'POST', url: '/api/game-days/g1/entries', body: { personIds: ['p-enzo'] } },
    ]))
    expect(await screen.findByRole('button', { name: 'Goleiro de aluguel' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancelar jogo' })).not.toBeInTheDocument()
  })

  it('o professor troca a dupla, mas não o professor', async () => {
    const user = openGame(gameDay({}, { isBoard: false }))
    serve({ 'PUT /api/game-days/g1/partner': undefined })
    await screen.findByRole('combobox', { name: 'Dupla' })
    expect(screen.queryByRole('combobox', { name: 'Professor' })).not.toBeInTheDocument()
    await choose(user, 'Dupla', 'Caio')
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/partner', body: { entryId: 'e-caio' } }]))
  })

  it('sem dupla, avisa e não deixa iniciar a escalação', async () => {
    openGame(gameDay({ partnerEntryId: null }, { canAssignSides: false }))
    expect(await screen.findByText('Indique a dupla para iniciar a escalação.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Iniciar escalação' })).not.toBeInTheDocument()
  })
})

describe('data do jogo', () => {
  /** Digita a data no campo, parte por parte. */
  async function typeDate(user: UserEvent, digits: string) {
    await user.click(screen.getByRole('spinbutton', { name: /^(Dia|Day)/ }))
    await user.keyboard(digits)
  }

  it('a diretoria muda a data pela tela do jogo, sem sair da temporada', async () => {
    const user = openGame(gameDay())
    serve({ 'PUT /api/game-days/g1/date': undefined })
    await user.click(await screen.findByRole('button', { name: 'Alterar data' }))
    await screen.findByRole('dialog', { name: 'Alterar a data do jogo' })
    expect(button('Salvar data')).toBeDisabled()
    await typeDate(user, '03012027')
    expect(await screen.findByText(/^Fora da temporada: Temporada 2026/)).toBeInTheDocument()
    expect(button('Salvar data')).toBeDisabled()
    await typeDate(user, '27122026')
    await user.click(button('Salvar data'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/date', body: { date: '2026-12-27' } }]))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('quem não é da diretoria não vê o botão', async () => {
    openGame(gameDay({}, { isBoard: false }))
    await screen.findByRole('button', { name: 'Iniciar escalação' })
    expect(screen.queryByRole('button', { name: 'Alterar data' })).not.toBeInTheDocument()
  })

  it.each([[true, true, 2], [true, false, 0], [false, false, 0]])('na lista de jogos: diretoria %s, presidente %s', async (isBoard, isPresident, trash) => {
    signIn()
    serve({
      'GET /api/championships/k1': championship({ isBoard, isPresident }),
      'GET /api/championships/k1/game-days': [gameSummary(), gameSummary({ id: 'g2', date: '2026-12-06', status: 'Cancelled', scoreA: null, scoreB: null, difference: null })],
    })
    openSite('/campeonatos/k1?aba=jogos')
    await screen.findByRole('link', { name: 'Domingo, 13 de dezembro' })
    // O jogo cancelado não muda de data.
    expect(screen.queryAllByRole('button', { name: /^Alterar a data/ }).map((b) => b.getAttribute('aria-label'))).toEqual(isBoard ? ['Alterar a data do jogo de Domingo, 13 de dezembro'] : [])
    expect(screen.queryAllByRole('button', { name: /^Excluir o jogo/ })).toHaveLength(trash)
  })
})

describe('escalação', () => {
  it('mostra as posições de cada jogador na lista, na divisão dos times e no time dele', async () => {
    const user = openGame(gameDay({
      playing: [
        ...six.slice(0, 2),
        gameEntry(caio, { positions: [{ modality: 'Futsal', position: 'Pivo' }, { modality: 'Futsal', position: 'Goalkeeper' }] }),
        gameEntry(davi, { positions: [] }),
        gameEntry(enzo, { id: 'e-aluguel', person: null, positions: [] }),
      ],
    }))
    const rowIn = (list: HTMLElement, name: string) => within(list).getByText(name).closest('li')
    const list = await screen.findByRole('list', { name: /^Vão jogar/ })
    expect(rowIn(list, 'Caio')).toHaveTextContent('GOLPIV')
    expect(rowIn(list, 'Davi')).toHaveTextContent('sem posição')
    // Goleiro de aluguel não tem cadastro para marcar posição.
    expect(rowIn(list, 'Goleiro de aluguel')).not.toHaveTextContent('sem posição')

    await user.click(button('Iniciar escalação'))
    const toSplit = screen.getByRole('list', { name: 'Jogadores para dividir' })
    expect(rowIn(toSplit, 'Caio')).toHaveTextContent('GOLPIV')
    expect(rowIn(toSplit, 'Davi')).toHaveTextContent('sem posição')

    await pickSide(user, 'Caio', 'A')
    expect(rowIn(screen.getByRole('list', { name: 'Time A' }), 'Caio')).toHaveTextContent('GOLPIV')
  })

  it('mostra os dados de cada jogador e o que falta fica claro', async () => {
    const user = openGame(gameDay({ playing: [...six.slice(0, 4), gameEntry({ ...enzo, hasAccount: false }), six[5]] }))
    await user.click(await screen.findByRole('button', { name: 'Iniciar escalação' }))
    const rowOf = (name: string) => screen.getByRole('group', { name: `Time de ${name}` }).closest('li')
    await waitFor(() => expect(rowOf('Caio')).toHaveTextContent('Canhoto · 80 kg · 30 anos'))
    expect(rowOf('Caio')).toHaveTextContent('Média geral 4,5 · Temporada 3,5')
    expect(rowOf('Davi')).toHaveTextContent('Destro · 71,5 kg · 41 anos')
    expect(rowOf('Davi')).toHaveTextContent('Média geral 3,0 · Temporada –')
    expect(rowOf('Enzo')).toHaveTextContent('sem cadastro')
    expect(rowOf('Enzo')).toHaveTextContent('Média geral – · Temporada –')
  })

  it('as médias dos times mudam a cada escolha e contam só quem tem o dado', async () => {
    const user = openGame(gameDay({ playing: six }))
    await user.click(await screen.findByRole('button', { name: 'Iniciar escalação' }))
    const table = within(await screen.findByRole('table', { name: 'Médias dos times' }))
    const averages = () => table.getAllByRole('row').slice(1).map((row) => [...row.children].map((cell) => cell.textContent))
    expect(averages()).toEqual([['Idade', '–', '–'], ['Peso', '–', '–'], ['Altura', '–', '–'], ['Passe', '–', '–'], ['Força', '–', '–']])

    for (const name of ['Caio', 'Davi', 'Enzo']) await pickSide(user, name, 'A')
    expect(averages()).toEqual([['Idade', '35,5 anos', '–'], ['Peso', '75,8 kg', '–'], ['Altura', '1,76 m', '–'], ['Passe', '3,5', '–'], ['Força', '5,0', '–']])
    expect(screen.getByText(/2 de 3 \(Time A\) e 0 de 0 \(Time B\)/)).toBeInTheDocument()

    await pickSide(user, 'Davi', 'B')
    expect(averages()).toEqual([['Idade', '30,0 anos', '41,0 anos'], ['Peso', '80,0 kg', '71,5 kg'], ['Altura', '1,80 m', '1,71 m'], ['Passe', '4,0', '3,0'], ['Força', '5,0', '–']])
  })

  it('o professor divide os outros e só envia com todos escalados e times equilibrados', async () => {
    const user = openGame(gameDay({ playing: six }))
    serve({ 'PUT /api/game-days/g1/sides': undefined })
    await user.click(await screen.findByRole('button', { name: 'Iniciar escalação' }))
    const send = () => button('Enviar times para a dupla')
    expect(screen.queryByRole('group', { name: 'Time de Ana' })).not.toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'Time de Bia' })).not.toBeInTheDocument()

    await pickSide(user, 'Caio', 'A')
    await pickSide(user, 'Davi', 'A')
    await pickSide(user, 'Enzo', 'A')
    expect(screen.getByText('Falta 1 jogador')).toBeInTheDocument()
    expect(send()).toBeDisabled()

    await pickSide(user, 'Fabi', 'B')
    expect(screen.getByText('Os times podem ter no máximo um jogador de diferença.')).toBeInTheDocument()
    expect(send()).toBeDisabled()

    await pickSide(user, 'Enzo', 'B')
    await user.click(send())
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/sides', body: { sideA: ['e-caio', 'e-davi'], sideB: ['e-enzo', 'e-fabi'] } }]))
  })

  const waiting = (permissions: Partial<GameDayDetails['permissions']>) => gameDay({
    status: 'WaitingPartnerChoice',
    playing: [gameEntry(ana), gameEntry(bia), gameEntry(caio, { side: 'A' }), gameEntry(davi, { side: 'B' })],
  }, permissions)

  it('a dupla escolhe o time em que joga', async () => {
    const user = openGame(waiting({ isBoard: false, canAssignSides: false, canSetPartner: false, canChooseSide: true, myEntryId: 'e-bia' }))
    serve({ 'PUT /api/game-days/g1/choice': undefined })
    await user.click(await screen.findByRole('button', { name: 'Escolher Time B' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/choice', body: { side: 'B' } }]))
  })

  it('usa os nomes que o campeonato deu aos times', async () => {
    const day = waiting({ isBoard: false, canAssignSides: false, canManageList: false, canSetPartner: false, canChooseSide: true, myEntryId: 'e-bia' })
    const user = openGame({ ...day, teamA: { name: 'Preto', color: '#111111' } })
    serve({ 'PUT /api/game-days/g1/choice': undefined })
    expect(await screen.findByRole('heading', { name: 'Preto' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Time B' })).toBeInTheDocument()
    expect(await screen.findByRole('columnheader', { name: 'Preto' })).toBeInTheDocument()
    expect(screen.queryByText('Time A')).not.toBeInTheDocument()
    await user.click(button('Escolher Preto'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/choice', body: { side: 'A' } }]))
  })

  it('quem não é a dupla nem da diretoria só vê os times montados', async () => {
    openGame(waiting({ isBoard: false, canAssignSides: false, canSetPartner: false, myEntryId: 'e-caio' }))
    expect(await screen.findByText('Bia escolhe um time; Ana vai para o outro.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Time [AB]$/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Editar times' })).not.toBeInTheDocument()
  })

  it('o placar aceita gols, assistências e cartões, e a escalação mostra', async () => {
    const none = { goals: 0, assists: 0, yellowCards: 0, redCards: 0 }
    const playing = [gameEntry(ana, { side: 'A', goals: 2 }), gameEntry(bia, { side: 'B', yellowCards: 1 }), gameEntry(caio, { side: 'A' }), gameEntry(davi, { side: 'B' })]
    const user = openGame(gameDay({ status: 'Finished', playing, scoreA: 4, scoreB: 0, difference: 4 }, { canAssignSides: false }))
    serve({ 'PUT /api/game-days/g1/result': undefined })
    expect(await screen.findByText('2 gols')).toBeInTheDocument()
    expect(screen.getByText('1 amarelo')).toBeInTheDocument()
    await user.click(button('Corrigir placar'))
    // Quem não marcou não aparece: o Time B ficou em zero.
    const caioGoals = await screen.findByRole('spinbutton', { name: 'Gols de Caio' })
    expect(screen.queryByRole('spinbutton', { name: 'Gols de Bia' })).not.toBeInTheDocument()
    await user.clear(caioGoals)
    await user.type(caioGoals, '1')
    await user.click(screen.getByRole('tab', { name: 'Assistências' }))
    await user.click(button('Mais uma assistência de Ana'))
    expect(screen.getByText('1 de 4 com assistência')).toBeInTheDocument()
    // O cartão vale para os dois times, também para o que não marcou.
    await user.click(screen.getByRole('tab', { name: 'Amarelos (1)' }))
    expect(screen.getByRole('spinbutton', { name: 'Cartões amarelos de Bia' })).toHaveValue('1')
    await user.click(screen.getByRole('tab', { name: 'Vermelhos' }))
    await user.click(button('Mais um cartão vermelho de Davi'))
    expect(button('Mais um cartão vermelho de Davi')).toBeDisabled()
    await user.click(button('Salvar placar'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/game-days/g1/result', body: { scoreA: 4, scoreB: 0, stats: [
      { ...none, playerId: 'e-ana', goals: 2, assists: 1 }, { ...none, playerId: 'e-bia', yellowCards: 1 }, { ...none, playerId: 'e-caio', goals: 1 }, { ...none, playerId: 'e-davi', redCards: 1 },
    ] } }]))
  })

  it('com a escalação pronta, o placar é só da diretoria', async () => {
    const ready = gameDay({ status: 'LineupReady', playing: six.map((entry, index) => ({ ...entry, side: index % 2 ? 'B' : 'A' })) }, { isBoard: false })
    openGame(ready)
    expect(await screen.findByRole('button', { name: 'Editar times' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Lançar placar' })).not.toBeInTheDocument()
  })
})
