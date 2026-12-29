import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ClubContact, ClubProfile } from '../../api/types'
import { ana, bia, caio, clubDetails, clubProfile, clubSummary, davi, member } from '../../test/fixtures'
import { button, choose, chooseColor, chooseFile, openSite, optionsOf, signIn } from '../../test/render'
import { Problem, sentImage, serve, writes } from '../../test/server'

/** Imagens dos escudos na tela, que são decorativas. */
const crests = () => [...document.querySelectorAll('img')].map((image) => image.getAttribute('src')).filter((src) => src !== '/favicon.svg')

describe('escudo do clube', () => {
  async function openForm(crestUrl: string | null) {
    signIn()
    serve({ 'GET /api/clubs/c1': { ...clubDetails(), crestUrl }, 'PUT /api/clubs/c1': undefined, 'PUT /api/clubs/c1/crest': undefined, 'DELETE /api/clubs/c1/crest': undefined })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    await screen.findByRole('dialog', { name: 'Editar clube' })
    return user
  }

  it('aparece no topo, no menu e na lista de clubes', async () => {
    signIn()
    serve({ 'GET /api/clubs': [{ ...clubSummary(), crestUrl: '/lista.png' }], 'GET /api/clubs/c1': { ...clubDetails(), crestUrl: '/clube.png' } })
    const user = openSite('/clubes/c1')
    await screen.findByRole('heading', { level: 1, name: 'Clube Aurora' })
    await waitFor(() => expect(crests().sort()).toEqual(['/clube.png', '/lista.png']))
    await user.click(screen.getAllByRole('link', { name: 'Clubes' })[0])
    await screen.findByRole('heading', { level: 1, name: 'Clubes' })
    await waitFor(() => expect(crests()).toEqual(['/lista.png', '/lista.png']))
  })

  it('a imagem escolhida aparece na prévia e é enviada depois dos dados', async () => {
    const user = await openForm(null)
    expect(screen.queryByRole('button', { name: 'Tirar escudo' })).not.toBeInTheDocument()
    await chooseFile(user)
    await waitFor(() => expect(crests()).toEqual([expect.stringMatching(/^data:image\/webp/)]))
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes().map(({ method, url }) => `${method} ${url}`)).toEqual(['PUT /api/clubs/c1', 'PUT /api/clubs/c1/crest'])
    expect(await sentImage(1)).toBe('image/webp 512x256')
  })

  it('sem mexer no escudo, só os dados são enviados', async () => {
    const user = await openForm('/clube.png')
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes().map(({ url }) => url)).toEqual(['/api/clubs/c1'])
  })

  it('tira o escudo ao salvar', async () => {
    const user = await openForm('/clube.png')
    await user.click(button('Tirar escudo'))
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes()[1]).toMatchObject({ method: 'DELETE', url: '/api/clubs/c1/crest' })
  })

  it('avisa quando o arquivo não é uma imagem, e não envia', async () => {
    const user = await openForm(null)
    await chooseFile(user, 'estragada.png')
    await screen.findByText(/Não deu para abrir esta imagem/)
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes().map(({ url }) => url)).toEqual(['/api/clubs/c1'])
  })

  it('se o escudo falhar na criação, o clube não é criado de novo', async () => {
    signIn()
    serve({ 'POST /api/clubs': { id: 'c1' }, 'PUT /api/clubs/c1/crest': new Problem(422, 'O escudo não foi salvo.') })
    const user = openSite('/clubes')
    await user.click(await screen.findByRole('button', { name: 'Criar clube' }))
    const dialog = await screen.findByRole('dialog', { name: 'Criar clube' })
    await user.type(screen.getByRole('textbox', { name: /Nome do clube/ }), 'Estrela')
    await user.type(screen.getByRole('textbox', { name: /Apelido/ }), 'Estrela')
    await choose(user, /Modalidades/, 'Futsal')
    await chooseFile(user)
    await waitFor(() => expect(crests()).toContainEqual(expect.stringMatching(/^data:/)))
    await user.click(dialog.querySelector('button[type=submit]')!)

    expect(await screen.findByText('O escudo não foi salvo.')).toBeInTheDocument()
    expect(await screen.findByRole('heading', { level: 1, name: 'Clube Aurora' })).toBeInTheDocument()
    expect(screen.queryByRole('dialog', { name: 'Criar clube' })).not.toBeInTheDocument()
  })
})

describe('clube privado', () => {
  it('a diretoria muda para privado, e a tela mostra a etiqueta', async () => {
    signIn()
    let profile = clubProfile()
    serve({ 'GET /api/clubs/c1': () => clubDetails('President', profile), 'PUT /api/clubs/c1': (body: unknown) => { profile = body as ClubProfile } })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    expect(await screen.findByRole('radio', { name: /^Público/ })).toBeChecked()
    expect(screen.queryByText('Privado')).not.toBeInTheDocument()
    await user.click(screen.getByRole('radio', { name: /^Privado/ }))
    await user.click(button('Salvar'))
    expect(await screen.findByText('Privado')).toBeInTheDocument()
    expect(profile.isPublic).toBe(false)
  })
})

describe('clube', () => {
  it('só cria com nome, apelido e modalidade, e envia tudo o que foi escolhido', async () => {
    signIn()
    serve({ 'POST /api/clubs': { id: 'c1' } })
    const user = openSite('/clubes')
    await user.click(await screen.findByRole('button', { name: 'Criar clube' }))
    const dialog = await screen.findByRole('dialog', { name: 'Criar clube' })
    const submit = () => dialog.querySelector('button[type=submit]')

    await user.type(screen.getByRole('textbox', { name: /Nome do clube/ }), 'Estrela do Sul')
    await user.type(screen.getByRole('textbox', { name: /Apelido/ }), 'Estrela')
    expect(submit()).toBeDisabled()
    await choose(user, /Modalidades/, 'Futsal', 'Vôlei')
    await chooseColor(user, 'Cor principal', 'Azul')
    await chooseColor(user, 'Segunda cor', '#0ac8f0')
    expect(submit()).toBeEnabled()
    await user.click(submit()!)

    await waitFor(() => expect(writes()).toHaveLength(1))
    expect(writes()[0]).toEqual({
      method: 'POST', url: '/api/clubs',
      body: { name: 'Estrela do Sul', nickname: 'Estrela', colors: ['#1D4ED8', '#0AC8F0'], country: 'BR', region: null, modalities: ['Futsal', 'Volleyball'], isPublic: true },
    })
    expect(await screen.findByRole('heading', { level: 1, name: 'Clube Aurora' })).toBeInTheDocument()
  })

  it('a diretoria salva o Pix e o contato, e só envia quando mudam', async () => {
    signIn()
    let contact: ClubContact = { pixKey: null, contact: null, isContactHidden: false }
    serve({ 'GET /api/clubs/c1': () => ({ ...clubDetails('President'), contact }), 'PUT /api/clubs/c1': undefined, 'PUT /api/clubs/c1/contact': (body: unknown) => { contact = body as ClubContact } })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    await user.type(await screen.findByRole('textbox', { name: 'Chave Pix' }), 'pix@example.com')
    await user.type(screen.getByRole('textbox', { name: 'Contato' }), '(51) 90000-0000')
    await user.click(screen.getByRole('switch', { name: 'Não mostrar o contato aos membros' }))
    await user.click(button('Salvar'))
    await waitFor(() => expect(contact).toEqual({ pixKey: 'pix@example.com', contact: '(51) 90000-0000', isContactHidden: true }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await user.click(button('Editar clube'))
    await user.click(await screen.findByRole('button', { name: 'Salvar' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(writes().map(({ url }) => url)).toEqual(['/api/clubs/c1', '/api/clubs/c1/contact', '/api/clubs/c1'])
  })

  it('no topo, as informações mostram o Pix, o contato e só a diretoria', async () => {
    signIn('Member')
    serve({ 'GET /api/clubs/c1': { ...clubDetails('Member'), contact: { pixKey: 'pix@example.com', contact: null, isContactHidden: false }, members: [member(bia, { role: 'President' }), member(caio, { role: 'VicePresident' }), member(ana, { role: 'Member' })] } })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Informações do clube' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Informações do clube' }))
    expect(drawer.getByText('Nenhum contato informado.')).toBeInTheDocument()
    expect(within(drawer.getByRole('list', { name: 'Diretoria' })).getAllByRole('listitem').map((item) => item.textContent)).toEqual([expect.stringMatching(/Bia.*Presidente/), expect.stringMatching(/Caio.*Vice/)])
    await user.click(drawer.getByRole('button', { name: 'Copiar Pix' }))
    expect(await navigator.clipboard.readText()).toBe('pix@example.com')
    expect(await screen.findByText('Pix copiado.')).toBeInTheDocument()
  })

  it('tirar a segunda cor faz a terceira tomar o lugar dela', async () => {
    signIn()
    let profile = clubProfile({ colors: ['#B91C1C', '#FACC15', '#111111'] })
    serve({ 'GET /api/clubs/c1': () => clubDetails('VicePresident', profile), 'PUT /api/clubs/c1': (body: unknown) => { profile = body as ClubProfile } })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    await screen.findByRole('dialog', { name: 'Editar clube' })
    expect(screen.getAllByRole('button', { name: 'Limpar cor' })).toHaveLength(2)
    await user.click(screen.getAllByRole('button', { name: 'Limpar cor' })[0])
    expect(screen.getByRole('combobox', { name: /^Segunda cor/ })).toHaveValue('#111111')
    expect(screen.getByRole('combobox', { name: /^Terceira cor/ })).toHaveValue('')
    await user.click(button('Salvar'))

    await waitFor(() => expect(profile.colors).toEqual(['#B91C1C', '#111111']))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('cor repetida avisa e não deixa salvar', async () => {
    signIn()
    serve({ 'GET /api/clubs/c1': clubDetails('President', clubProfile({ colors: ['#B91C1C', '#FACC15'] })) })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    await chooseColor(user, 'Segunda cor', 'Vermelho')
    expect(screen.getByRole('combobox', { name: /^Segunda cor/ })).toHaveAccessibleDescription('O clube já tem esta cor.')
    expect(button('Salvar')).toBeDisabled()

    await chooseColor(user, 'Segunda cor', 'Preto')
    expect(screen.queryByText('O clube já tem esta cor.')).not.toBeInTheDocument()
    expect(button('Salvar')).toBeEnabled()
  })

  it('membro não edita o clube nem cria campeonato', async () => {
    signIn('Member')
    openSite('/clubes/c1')
    await screen.findByText('Nenhum campeonato individual')
    expect(screen.queryByRole('button', { name: 'Editar clube' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Configurações do clube' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Criar/ })).not.toBeInTheDocument()
  })

  it.each([['President', true], ['VicePresident', false]] as const)('nas configurações, %s vê o botão de excluir o clube: %s', async (role, sees) => {
    signIn(role)
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Configurações do clube' }))
    expect(await screen.findByRole('switch', { name: 'Bets' })).toBeChecked()
    expect(screen.queryByRole('button', { name: 'Excluir clube' }) !== null).toBe(sees)
  })

  it('a diretoria desliga uma aba, e ela some da tela', async () => {
    signIn('VicePresident')
    const user = openSite('/clubes/c1?aba=campeonatos')
    await user.click(await screen.findByRole('button', { name: 'Configurações do clube' }))
    serve({ 'PUT /api/clubs/c1/sections/Bets': undefined, 'GET /api/clubs/c1': { ...clubDetails('VicePresident'), hiddenSections: ['Bets'] } })
    await user.click(await screen.findByRole('switch', { name: 'Bets' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/clubs/c1/sections/Bets', body: { enabled: false } }]))
    await waitFor(() => expect(screen.getByRole('switch', { name: 'Bets' })).not.toBeChecked())
    await user.keyboard('{Escape}')
    await waitFor(() => expect(screen.getAllByRole('tab').map((tab) => tab.textContent)).toEqual(['Campeonatos', 'Membros', 'Amistosos', 'Habilidades', 'Resenha', 'Recordes', 'Pagamentos']))
  })

  it('só exclui o clube depois de digitar o nome dele', async () => {
    signIn()
    serve({ 'DELETE /api/clubs/c1': undefined })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Configurações do clube' }))
    await user.click(await screen.findByRole('button', { name: 'Excluir clube' }))
    const confirm = await screen.findByRole('textbox', { name: 'Digite "Clube Aurora" para confirmar' })
    await user.type(confirm, 'Clube')
    expect(button('Excluir para sempre')).toBeDisabled()
    await user.type(confirm, ' Aurora')
    await user.click(button('Excluir para sempre'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'DELETE', url: '/api/clubs/c1', body: undefined }]))
    await waitFor(() => expect(location.pathname).toBe('/clubes'))
  })

  it('procura membro pelo nome ou nome completo, sem ligar para acentos', async () => {
    signIn()
    serve({ 'GET /api/clubs/c1': { ...clubDetails(), members: [ana, { ...bia, name: 'Bia', fullName: 'Beatriz Souza' }, { ...caio, name: 'Caio Júnior' }].map((who) => member(who)) } })
    const user = openSite('/clubes/c1?aba=membros')
    const names = () => screen.getAllByRole('button', { name: /^Ver a ficha de/ }).map((item) => item.getAttribute('aria-label')?.replace('Ver a ficha de ', ''))
    await user.type(await screen.findByRole('searchbox', { name: 'Procurar membro' }), 'junior')
    expect(names()).toEqual(['Caio Júnior'])
    await user.clear(screen.getByRole('searchbox', { name: 'Procurar membro' }))
    await user.type(screen.getByRole('searchbox', { name: 'Procurar membro' }), 'SOUZA')
    expect(names()).toEqual(['Bia'])
    await user.type(screen.getByRole('searchbox', { name: 'Procurar membro' }), 'x')
    expect(screen.getByText('Ninguém com “SOUZAx” no clube.')).toBeInTheDocument()
    await user.click(button('Limpar busca'))
    expect(names()).toHaveLength(3)
  })

  it('campeonato novo oferece só as modalidades do clube', async () => {
    signIn()
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Criar individual' }))
    await screen.findByRole('dialog', { name: 'Criar campeonato' })
    expect(await optionsOf(user, /Modalidade/)).toEqual(['Futsal', 'Vôlei'])
    // Sem nome e sem data de fim não dá para criar.
    expect(button('Criar campeonato')).toBeDisabled()
  })
})

describe('abas do clube', () => {
  it('não tem mais a aba Equipes, e o endereço antigo abre a primeira', async () => {
    signIn()
    openSite('/clubes/c1?aba=equipes')
    await screen.findByText('Nenhum campeonato individual')
    expect(screen.getAllByRole('tab').map((tab) => tab.textContent)).toEqual(['Campeonatos', 'Membros', 'Amistosos', 'Habilidades', 'Resenha', 'Bets', 'Recordes', 'Pagamentos'])
  })
})

describe('busca de clubes', () => {
  it('quando não acha, mostra o aviso com o nome procurado', async () => {
    signIn()
    serve({ 'GET /api/clubs/search?text=Gordos': [] })
    const user = openSite('/clubes')
    await user.type(await screen.findByRole('textbox', { name: 'Nome do clube' }), 'Gordos')
    await user.click(button('Procurar'))
    expect(await screen.findByText('Nenhum clube encontrado')).toBeInTheDocument()
    expect(screen.getByText(/“Gordos”/)).toBeInTheDocument()
  })
})

describe('habilidades', () => {
  const passe = { id: 's1', name: 'Passe' }

  it('a diretoria cria e exclui no painel lateral, e a lista atualiza na hora', async () => {
    signIn('VicePresident')
    let skills = [passe]
    serve({
      'GET /api/clubs/c1': () => ({ ...clubDetails('VicePresident'), skills }),
      'GET /api/clubs/c1/votes': [],
      'POST /api/clubs/c1/skills': (body: unknown) => { skills = [...skills, { id: 's2', name: (body as { name: string }).name }] },
      'DELETE /api/clubs/c1/skills/s1': () => { skills = skills.filter(({ id }) => id !== 's1') },
    })
    const user = openSite('/clubes/c1?aba=habilidades')
    await user.click(await screen.findByRole('button', { name: 'Definir atributos' }))
    const drawer = await screen.findByRole('dialog', { name: 'Habilidades avaliadas' })
    expect(button('Criar')).toBeDisabled()
    await user.type(screen.getByRole('textbox', { name: 'Nova habilidade' }), 'Garra')
    await user.click(button('Criar'))
    expect(await within(drawer).findByText('Garra')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('textbox', { name: 'Nova habilidade' })).toHaveValue(''))

    await user.click(button('Excluir Passe'))
    await waitFor(() => expect(within(drawer).queryByText('Passe')).not.toBeInTheDocument())
  })

  it('avaliar um companheiro manda só as notas dadas e fecha o painel', async () => {
    signIn('Member')
    serve({
      'GET /api/clubs/c1': { ...clubDetails('Member'), skills: [passe, { id: 's2', name: 'Garra' }] },
      'GET /api/clubs/c1/votes': [{ person: bia, skills: [{ skillId: 's1', average: null, votes: 0, myScore: null }, { skillId: 's2', average: null, votes: 0, myScore: null }] }],
      'PUT /api/clubs/c1/votes/p-bia': undefined,
    })
    const user = openSite('/clubes/c1?aba=habilidades')
    await user.click(await screen.findByRole('button', { name: /^Avaliar/ }))
    const drawer = await screen.findByRole('dialog', { name: 'Avaliar Bia' })
    expect(button('Salvar avaliação')).toBeDisabled()
    // A quarta estrela da primeira habilidade; com o mouse, a nota depende da posição do ponteiro, que o jsdom não calcula.
    fireEvent.click(within(drawer).getAllByRole('radio', { name: /^4 de 5 estrelas/ })[0])
    await user.click(button('Salvar avaliação'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/clubs/c1/votes/p-bia', body: { scores: [{ skillId: 's1', score: 4 }] } }]))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('fora do painel nada aparece, e o membro não vê o botão', async () => {
    signIn('Member')
    serve({ 'GET /api/clubs/c1/votes': [] })
    openSite('/clubes/c1?aba=habilidades')
    await screen.findByText('Avaliação dos membros')
    expect(screen.queryByRole('button', { name: 'Definir atributos' })).not.toBeInTheDocument()
    expect(screen.queryByText('Habilidades avaliadas')).not.toBeInTheDocument()
  })
})

describe('vice-presidentes', () => {
  async function openForm(role: 'President' | 'VicePresident') {
    signIn(role)
    serve({
      'GET /api/clubs/c1': {
        ...clubDetails(role),
        members: [
          member(ana, { role: 'President' }), member(bia, { role: 'VicePresident' }), member(caio, { role: 'Member' }),
          member({ ...davi, hasAccount: false }),
        ],
      },
      'PUT /api/clubs/c1': undefined,
      'PUT /api/clubs/c1/vice-presidents': undefined,
    })
    const user = openSite('/clubes/c1')
    await user.click(await screen.findByRole('button', { name: 'Editar clube' }))
    await screen.findByRole('dialog', { name: 'Editar clube' })
    return user
  }

  it('o presidente elege vários de uma vez, só entre membros com conta', async () => {
    const user = await openForm('President')
    expect(await optionsOf(user, /Vice-presidentes/)).toEqual(['Bia', 'Caio'])
    await choose(user, /Vice-presidentes/, 'Caio')
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes()[1]).toEqual({ method: 'PUT', url: '/api/clubs/c1/vice-presidents', body: { personIds: ['p-bia', 'p-caio'] } })
  })

  it('sem mexer nos vices, a lista não é enviada', async () => {
    const user = await openForm('President')
    await user.click(button('Salvar'))
    await screen.findByText('Clube salvo.')
    expect(writes().map(({ url }) => url)).toEqual(['/api/clubs/c1'])
  })

  it('o vice edita o clube, mas não vê o campo', async () => {
    await openForm('VicePresident')
    expect(screen.queryByRole('combobox', { name: /Vice-presidentes/ })).not.toBeInTheDocument()
  })

  it('na criação o campo não aparece', async () => {
    signIn()
    const user = openSite('/clubes')
    await user.click(await screen.findByRole('button', { name: 'Criar clube' }))
    await screen.findByRole('dialog', { name: 'Criar clube' })
    expect(screen.queryByRole('combobox', { name: /Vice-presidentes/ })).not.toBeInTheDocument()
  })
})
