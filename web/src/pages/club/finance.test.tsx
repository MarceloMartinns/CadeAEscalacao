import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ClubDetails, ClubFinance, ClubRole, SheetRow, Statement } from '../../api/types'
import { toIsoDate } from '../../lib/format'
import { ana, bia, caio, clubDetails, davi } from '../../test/fixtures'
import { choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const URL = '/api/clubs/c1/finance'
const today = () => toIsoDate(new Date())

const row = (change: Partial<SheetRow> & Pick<SheetRow, 'person'>): SheetRow => ({ opening: 0, paid: 0, adjustments: 0, otherGames: 0, charges: [], closing: 0, due: 0, ...change })

const finance = (change: Partial<ClubFinance> = {}): ClubFinance => ({
  canManage: true, myBalance: 0, championshipId: 'ch1',
  championships: [{ id: 'ch1', name: 'Domingo', billing: { startsOn: '2026-12-01', noticeDays: 2, regularPrice: 13, guestPrice: 15 } }],
  sheet: {
    month: '2026-12', upcomingGames: 1,
    games: [{ id: 'g1', date: '2026-12-13', status: 'Finished' }, { id: 'g2', date: '2026-12-27', status: 'ListOpen' }],
    rows: [
      row({ person: ana, opening: 10, paid: 52, charges: [{ gameDayId: 'g1', amount: 13, isLate: false, isManual: false }], closing: 49 }),
      row({ person: bia, charges: [{ gameDayId: 'g1', amount: 13, isLate: true, isManual: false }], closing: -13, due: 26 }),
    ],
  },
  guests: [{ person: caio, balance: -45, openGames: ['2026-12-06', '2026-12-13'], older: 15 }],
  regularIds: ['p-ana', 'p-bia'], openings: [], splits: [], ...change,
})

const statement = (change: Partial<Statement> = {}): Statement => ({
  person: bia, balance: -13, lines: [
    { date: '2026-12-13', description: 'Jogo · Domingo', note: 'Saiu fora do prazo', amount: -13, balance: -13, entryId: null },
    { date: '2026-12-05', description: 'Pagamento', note: null, amount: 20, balance: 0, entryId: 'e1' },
  ],
  games: [
    { id: 'g1', date: '2026-12-13', championship: 'Domingo', score: 3, against: 5, difference: -2 },
    { id: 'g0', date: '2026-11-15', championship: 'Quarta', score: null, against: null, difference: 4 },
  ], ...change,
})

function openTab(answers: Record<string, unknown>, role: ClubRole = 'President') {
  const club: ClubDetails = { ...clubDetails(role), members: [ana, bia, caio].map((person) => ({ person, role: 'Member' })) }
  signIn(role)
  serve({ 'GET /api/clubs/c1': club, [`GET ${URL}`]: finance(), ...answers })
  return openSite('/clubes/c1?aba=pagamentos')
}

/** O valor em reais tem um espaço que não quebra. */
const plain = (element: HTMLElement) => element.textContent!.replace(/\u00a0/g, ' ')
const cells = (name: string) => within(screen.getByRole('row', { name: new RegExp(`^${name}`) })).getAllByRole('cell').map(plain)

describe('pagamentos', () => {
  it('mostra o mês dos mensalistas e o que os avulsos devem', async () => {
    const user = openTab({ [`GET ${URL}?month=2026-11`]: finance({ sheet: { month: '2026-11', upcomingGames: 0, games: [], rows: [row({ person: ana, closing: 10 })] } }) })
    await screen.findByRole('table')
    expect(cells('Ana')).toEqual(['R$ 10,00', 'R$ 52,00', 'R$ 13,00', '–', 'R$ 49,00', 'R$ 0,00'])
    expect(cells('Bia')).toEqual(['R$ 0,00', 'R$ 0,00', 'R$ 13,00fora do prazo', '–', '-R$ 13,00', 'R$ 26,00'])
    expect(cells('Total')).toEqual(['Total', 'R$ 10,00', 'R$ 52,00', 'R$ 26,00', '–', 'R$ 36,00', 'R$ 26,00'])
    expect(plain(screen.getByRole('list', { name: 'Avulsos' }))).toContain('2 jogos: 06/12, 13/12 · R$ 15,00 de antes')

    await user.click(screen.getByRole('button', { name: 'Mês anterior' }))
    expect(await screen.findByRole('heading', { name: 'novembro de 2026' })).toBeInTheDocument()
    await waitFor(() => expect(cells('Ana')).toEqual(['R$ 0,00', 'R$ 0,00', 'R$ 10,00']))
  })

  it('mostra o Pix do clube embaixo de Mensalistas', async () => {
    const club = { ...clubDetails('Member'), contact: { pixKey: 'pix@example.com', contact: null, isContactHidden: false } }
    openTab({ 'GET /api/clubs/c1': club, [`GET ${URL}`]: finance({ canManage: false }) }, 'Member')
    expect(await screen.findByText('pix@example.com')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Copiar Pix' })).toBeInTheDocument()
  })

  it('registra o pagamento do avulso já com o que ele deve', async () => {
    const user = openTab({ [`GET ${URL}/people/p-caio`]: statement({ person: caio, balance: -45 }), [`POST ${URL}/entries`]: { id: 'e9' } })
    await user.click(await screen.findByRole('button', { name: 'Registrar pagamento de Caio' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Registrar pagamento' }))
    await user.click(drawer.getByRole('button', { name: 'Registrar' }))
    await waitFor(() => expect(writes()).toEqual([
      { method: 'POST', url: `${URL}/entries`, body: { personId: 'p-caio', kind: 'Payment', amount: 45, date: today(), note: null } },
    ]))
  })

  it('o acerto contra precisa de motivo e vai negativo', async () => {
    const user = openTab({ [`GET ${URL}/people/p-bia`]: statement(), [`POST ${URL}/entries`]: { id: 'e9' } })
    await user.click(await screen.findByRole('button', { name: 'Registrar pagamento' }))
    await user.click(await screen.findByRole('button', { name: 'Acerto contra' }))
    const drawer = within(screen.getByRole('dialog', { name: 'Registrar acerto' }))
    await choose(user, /Pessoa/, 'Bia')
    await user.type(drawer.getByLabelText(/Valor/), '7,5')
    expect(drawer.getByRole('button', { name: 'Registrar' })).toBeDisabled()
    await user.type(drawer.getByRole('textbox', { name: /Motivo/ }), 'Camisa')
    await user.click(drawer.getByRole('button', { name: 'Registrar' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ personId: 'p-bia', kind: 'Adjustment', amount: -7.5, date: today(), note: 'Camisa' }))
  })

  it('no dia do jogo, a diretoria muda quem paga ou volta ao automático', async () => {
    const who = (person: typeof ana, change = {}) => ({ person, isRegular: true, price: 13, isCharged: false, isLate: false, isManual: false, ...change })
    const user = openTab({
      'GET /api/game-days/g1/charges': { gameDayId: 'g1', date: '2026-12-13', status: 'Cancelled', people: [who(ana, { isManual: true }), who(bia), who(caio, { isRegular: false, price: 15 })] },
      'PUT /api/game-days/g1/charges': undefined,
    })
    const day = await screen.findByRole('button', { name: 'Quem paga o jogo de 13/12/2026' })
    await user.click(day)
    await user.click(await screen.findByRole('button', { name: 'Cobrar todos os mensalistas' }))
    await user.click(screen.getByRole('checkbox', { name: 'Bia' }))
    await user.click(screen.getByRole('button', { name: 'Salvar' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ charges: [{ personId: 'p-ana', isCharged: true }, { personId: 'p-bia', isCharged: false }, { personId: 'p-caio', isCharged: false }] }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await user.click(screen.getByRole('button', { name: 'Quem paga o jogo de 13/12/2026' }))
    await user.click(await screen.findByRole('button', { name: 'Voltar ao automático' }))
    await waitFor(() => expect(writes()[1]?.body).toEqual({ charges: [] }))
  })

  it('liga a cobrança e, ao mudar o preço depois, pergunta a partir de quando', async () => {
    const off = finance({ sheet: null, guests: [], championships: [{ id: 'ch1', name: 'Domingo', billing: null }] })
    const user = openTab({ [`GET ${URL}`]: off, 'PUT /api/championships/ch1/billing': undefined })
    expect(await screen.findByText('A cobrança ainda não foi ligada')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Valores e regras' }))
    await user.type(await screen.findByLabelText(/Mensalista, por jogo/), '13')
    await user.type(screen.getByLabelText(/Avulso, por jogo/), '15,5')
    serve({ [`GET ${URL}`]: finance() })
    await user.click(screen.getByRole('button', { name: 'Ligar a cobrança' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ startsOn: today(), noticeDays: 2, regularPrice: 13, guestPrice: 15.5, priceFrom: null }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await user.click(screen.getByRole('button', { name: 'Valores e regras' }))
    const price = await screen.findByLabelText(/Mensalista, por jogo/)
    expect(screen.queryByText(/Novos valores a partir de/)).not.toBeInTheDocument()
    await user.clear(price)
    await user.type(price, '14')
    await user.click(screen.getByRole('button', { name: 'Salvar' }))
    await waitFor(() => expect(writes()[1]?.body).toEqual({ startsOn: '2026-12-01', noticeDays: 2, regularPrice: 14, guestPrice: 15, priceFrom: today() }))
  })

  it('os saldos iniciais vão com sinal e mantêm quem já saiu do clube', async () => {
    const user = openTab({ [`GET ${URL}`]: finance({ openings: [{ personId: davi.id, amount: -30, note: 'antigo' }] }), [`PUT ${URL}/openings`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Saldos iniciais' }))
    const list = within(await screen.findByRole('list', { name: 'Saldos' }))
    await user.type(list.getByLabelText('Ana'), '12')
    await user.click(within(list.getByRole('group', { name: 'Situação de Ana' })).getByRole('button', { name: 'Tem saldo' }))
    await user.type(list.getByLabelText('Bia'), '39')
    await user.click(screen.getByRole('button', { name: 'Salvar saldos' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ date: today(), items: [
      { personId: 'p-davi', amount: -30, note: 'antigo' }, { personId: 'p-ana', amount: 12, note: null }, { personId: 'p-bia', amount: -39, note: null },
    ] }))
  })

  it('no extrato, só lançamentos podem ser apagados, com confirmação', async () => {
    const user = openTab({ [`GET ${URL}/people/p-bia`]: statement(), 'DELETE /api/ledger/e1': undefined })
    await user.click(await screen.findByRole('button', { name: 'Bia' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Extrato: Bia' }))
    expect(drawer.getAllByRole('button', { name: /^Apagar/ })).toHaveLength(1)
    await user.click(drawer.getByRole('button', { name: 'Apagar pagamento de 05/12/2026' }))
    expect(writes()).toEqual([])
    await user.click(await screen.findByRole('button', { name: 'Apagar' }))
    await waitFor(() => expect(writes()).toEqual([expect.objectContaining({ method: 'DELETE', url: '/api/ledger/e1' })]))
  })

  it('o extrato mostra os jogos e os pagamentos do mês da tabela, e dá para mudar o mês', async () => {
    const november = finance({ sheet: { month: '2026-11', upcomingGames: 0, games: [], rows: [row({ person: bia })] } })
    const user = openTab({ [`GET ${URL}?month=2026-11`]: november, [`GET ${URL}/people/p-bia`]: statement() })
    await user.click(await screen.findByRole('button', { name: 'Mês anterior' }))
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Ana' })).not.toBeInTheDocument())
    await user.click(await screen.findByRole('button', { name: 'Bia' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Extrato: Bia' }))
    expect(drawer.getByRole('list', { name: 'Jogos de novembro de 2026' })).toHaveTextContent('15/11DomQuartaVenceupor 4')
    // O mês vale também para os pagamentos.
    expect(drawer.getByText('Nada lançado em novembro de 2026.')).toBeInTheDocument()
    expect(drawer.getByRole('button', { name: 'Pagamentos e cobranças 0' })).toBeInTheDocument()
    await user.click(drawer.getByRole('button', { name: 'Próximo mês' }))
    expect(drawer.getByRole('list', { name: 'Jogos de dezembro de 2026' })).toHaveTextContent('13/12DomDomingoPerdeu3 x 5')
    expect(drawer.getByRole('button', { name: 'Jogos jogados 1' })).toBeInTheDocument()
    expect(within(drawer.getByRole('list', { name: 'Lançamentos de dezembro de 2026' })).getAllByRole('listitem')).toHaveLength(2)
    await user.click(drawer.getByRole('button', { name: 'Próximo mês' }))
    expect(drawer.getByText('Nenhum jogo em janeiro de 2027.')).toBeInTheDocument()
  })

  it('a tabela dos mensalistas mostra a foto ao lado do nome', async () => {
    const rows = [row({ person: { ...ana, photoUrl: '/ana.webp' } }), row({ person: bia })]
    openTab({ [`GET ${URL}`]: finance({ sheet: { month: '2026-12', upcomingGames: 0, games: [], rows } }) })
    const table = await screen.findByRole('table')
    expect([...table.querySelectorAll('img')].map((image) => image.getAttribute('src'))).toEqual(['/ana.webp'])
    // A foto não muda o nome lido do botão.
    expect(within(table).getByRole('button', { name: 'Ana' })).toBeInTheDocument()
    expect(within(table).getByRole('button', { name: 'Bia' })).toBeInTheDocument()
  })

  it('no rateio, desmarca quem foi marcado por engano', async () => {
    const splits = [{ id: 's1', title: 'Churrasco', date: '2026-12-20', total: 25, people: 1, shares: [{ person: ana, amount: 25, isPaid: true }] }]
    const user = openTab({ [`GET ${URL}`]: finance({ splits }), 'PUT /api/splits/s1/people/p-ana/paid': undefined })
    expect(await screen.findByText('Tudo pago')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Editar Churrasco' }))
    await user.click(await screen.findByRole('checkbox', { name: /Ana/ }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ isPaid: false }))
  })

  it.each([['Registrar pagamento', /Pessoa/], ['Adicionar avulso', /Quem jogou/], ['Novo rateio', /Quem divide/]])('em "%s", a lista separa mensalistas e suplentes', async (name, label) => {
    const user = openTab({ [`GET ${URL}`]: finance({ regularIds: ['p-caio', 'p-bia'] }) })
    await user.click(await screen.findByRole('button', { name }))
    await user.click(await screen.findByRole('combobox', { name: label }))
    const list = within(await screen.findByRole('listbox'))
    const namesIn = (group: string) => within(list.getByRole('group', { name: group })).getAllByRole('option').map((option) => option.textContent)
    expect([namesIn('Mensalistas'), namesIn('Suplentes')]).toEqual([['Bia', 'Caio'], ['Ana']])
  })

  it('adiciona à mão um avulso com os dias que jogou', async () => {
    const user = openTab({ [`GET ${URL}`]: finance({ guests: [] }), [`POST ${URL}/guest-games`]: undefined })
    await user.click(await screen.findByRole('button', { name: 'Adicionar avulso' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Adicionar avulso' }))
    expect(await optionsOf(user, /Quem jogou/)).toEqual(['Ana', 'Bia', 'Caio'])
    await choose(user, /Quem jogou/, 'Caio')
    const typeDay = async (digits: string) => {
      await user.click(within(drawer.getByRole('group', { name: /Dia que jogou/ })).getAllByRole('spinbutton')[0])
      await user.keyboard(digits)
    }
    await typeDay('15112026')
    await user.click(drawer.getByRole('button', { name: 'Mais um dia' }))
    // O segundo dia fica só no campo e conta mesmo assim.
    await typeDay('22112026')
    expect(plain(drawer.getByText(/Vai dever/))).toBe('Vai dever R$ 30,00 (2 jogos)')
    await user.click(drawer.getByRole('button', { name: 'Adicionar' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ personId: 'p-caio', dates: ['2026-11-15', '2026-11-22'], amount: 15, note: null }))
  })

  it('cria um rateio e marca quem pagou', async () => {
    const user = openTab({ [`POST ${URL}/splits`]: { id: 's1' }, 'PUT /api/splits/s1/people/p-bia/paid': undefined })
    await user.click(await screen.findByRole('button', { name: 'Novo rateio' }))
    const form = within(await screen.findByRole('dialog', { name: 'Novo rateio' }))
    await user.type(form.getByRole('textbox', { name: /^Rateio/ }), 'Churrasco')
    await user.type(form.getByLabelText(/Valor total/), '50')
    await choose(user, /Quem divide/, 'Ana', 'Bia')
    expect(plain(form.getByText(/para cada um/))).toBe('R$ 25,00 para cada um')
    serve({ [`GET ${URL}`]: finance({ splits: [{ id: 's1', title: 'Churrasco', date: '2026-12-20', total: 50, people: 2, shares: [{ person: ana, amount: 25, isPaid: true }, { person: bia, amount: 25, isPaid: false }] }] }) })
    await user.click(form.getByRole('button', { name: 'Criar rateio' }))
    await waitFor(() => expect(writes()[0]?.body).toEqual({ title: 'Churrasco', date: today(), total: 50, personIds: ['p-ana', 'p-bia'] }))

    // Quem deve aparece sem abrir nada, e a diretoria marca ali mesmo.
    expect(plain(await screen.findByRole('list', { name: 'Falta pagar Churrasco' }))).toContain('BiaR$ 25,00')
    expect(within(screen.getByRole('list', { name: 'Já pagaram Churrasco' })).getByText('Ana')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Marcar que Bia pagou Churrasco' }))
    await waitFor(() => expect(writes()[1]).toEqual({ method: 'PUT', url: '/api/splits/s1/people/p-bia/paid', body: { isPaid: true } }))
  })

  it('o membro vê o próprio saldo e a sua parte, sem nada para editar', async () => {
    openTab({
      [`GET ${URL}`]: finance({
        canManage: false, myBalance: -15, sheet: { month: '2026-12', upcomingGames: 0, games: [], rows: [] }, guests: [{ person: ana, balance: -15, openGames: ['2026-12-13'], older: 0 }],
        splits: [{ id: 's1', title: 'Churrasco', date: '2026-12-20', total: 50, people: 2, shares: [{ person: ana, amount: 25, isPaid: false }] }],
      }),
    }, 'Member')
    expect(await screen.findByText(/Jogos em aberto: 13\/12/)).toBeInTheDocument()
    expect(screen.getByText(/Você deve/)).toBeInTheDocument()
    for (const name of ['Registrar pagamento', 'Saldos iniciais', 'Valores e regras', 'Novo rateio']) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Avulsos' })).not.toBeInTheDocument()
  })
})
