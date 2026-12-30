import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ClubRole, PersonSkills } from '../../api/types'
import { ana, bia, caio, championship, clubDetails, davi, member, playerProfile } from '../../test/fixtures'
import { button, choose, openSite, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

const skill = { id: 's-passe', name: 'Passe' }
const votes: PersonSkills[] = [ana, bia, caio].map((person) => ({ person, skills: [{ skillId: skill.id, average: person === bia ? 4 : null, votes: 1, myScore: null }] }))

/** Clube com Ana, a Bia mensalista com nota e o Caio suplente. Quem vê é a Ana. */
function openMembers(role: ClubRole = 'President', hasAccount = true) {
  signIn(role)
  const rating = role === 'Member' ? null : 3
  serve({
    'GET /api/clubs/c1': {
      ...clubDetails(role), skills: [skill],
      members: [member(ana, { role }), member({ ...bia, hasAccount }, { positions: [{ modality: 'Futsal', position: 'RightAla' }], rating }), member(caio, { kind: 'OccasionalSubstitute' })],
    },
    'GET /api/clubs/c1/votes': votes,
    'GET /api/clubs/c1/profiles': { seasonName: null, usesFeet: true, hiddenGames: 0, players: [playerProfile(bia, { age: 30 })] },
    'PUT /api/clubs/c1/members/p-bia': undefined,
    'PUT /api/clubs/c1/regulars': undefined,
  })
  return openSite('/clubes/c1?aba=membros')
}

describe('membros do clube', () => {
  it('mostram o tipo e a média, e a ficha abre sem precisar de campeonato', async () => {
    const user = openMembers()
    await user.click(await screen.findByRole('button', { name: 'Ver a ficha de Bia' }))
    expect(await screen.findByText('30 anos')).toBeInTheDocument()
    expect(screen.getByLabelText('Ala Direito')).toHaveTextContent('ALA D')
    const row = within(screen.getByRole('row', { name: /Caio/ }))
    expect(row.getByText('Suplente esporádico')).toBeInTheDocument()
  })

  it('separam mensalistas e suplentes, cada grupo em ordem alfabética', async () => {
    signIn('President')
    const angela = { ...davi, id: 'p-angela', name: 'Ângela' }
    serve({
      'GET /api/clubs/c1': {
        ...clubDetails('President'),
        members: [member(davi, { kind: 'FixedSubstitute' }), member(caio), member(bia, { kind: 'OccasionalSubstitute' }), member(angela, { kind: 'OccasionalSubstitute' }), member(ana, { role: 'President' })],
      },
    })
    openSite('/clubes/c1?aba=membros')
    const namesIn = (table: HTMLElement) => within(table).getAllByRole('button', { name: /^Ver a ficha de/ }).map((item) => item.getAttribute('aria-label')?.replace('Ver a ficha de ', ''))
    expect(namesIn(await screen.findByRole('table', { name: 'Mensalistas' }))).toEqual(['Ana', 'Caio'])
    expect(namesIn(screen.getByRole('table', { name: 'Suplentes' }))).toEqual(['Ângela', 'Bia', 'Davi'])
    expect(screen.getByRole('heading', { name: 'Suplentes (3)' })).toBeInTheDocument()
  })

  it('a diretoria muda o tipo e, de quem não tem conta, as posições de cada esporte', async () => {
    const user = openMembers('President', false)
    await user.click(await screen.findByRole('button', { name: 'Ver a ficha de Bia' }))
    await user.click(await screen.findByRole('button', { name: 'Editar Bia' }))
    await screen.findByRole('dialog', { name: 'Editar Bia' })
    await choose(user, /^Tipo/, 'Suplente fixo')
    await user.click(screen.getByRole('checkbox', { name: 'GOL, Goleiro' }))
    await user.click(screen.getByRole('tab', { name: 'Vôlei' }))
    await user.click(screen.getByText('Líbero'))
    await user.click(button('Salvar'))
    await waitFor(() => expect(writes()).toEqual([
      { method: 'PUT', url: '/api/clubs/c1/members/p-bia', body: { kind: 'FixedSubstitute', rating: 3, positions: [
        { modality: 'Futsal', position: 'RightAla' }, { modality: 'Futsal', position: 'Goalkeeper' }, { modality: 'Volleyball', position: 'Libero' },
      ] } },
    ]))
  })

  it('quem tem conta escolhe as próprias posições, e a diretoria só vê', async () => {
    const user = openMembers()
    await user.click(await screen.findByRole('button', { name: 'Ver a ficha de Bia' }))
    await user.click(await screen.findByRole('button', { name: 'Editar Bia' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Editar Bia' }))
    expect(drawer.getByLabelText('Ala Direito')).toBeInTheDocument()
    expect(drawer.queryByRole('checkbox')).not.toBeInTheDocument()
    await user.click(button('Salvar'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/clubs/c1/members/p-bia', body: { kind: 'Regular', positions: null, rating: 3 } }]))
  })

  it('define todos os mensalistas de uma vez, a partir dos atuais', async () => {
    const user = openMembers()
    await user.click(await screen.findByRole('button', { name: 'Definir mensalistas' }))
    await screen.findByRole('dialog', { name: 'Definir mensalistas' })
    await choose(user, /Mensalistas/, 'Ana', 'Caio')
    await user.click(button('Salvar'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'PUT', url: '/api/clubs/c1/regulars', body: { personIds: [bia.id, caio.id] } }]))
  })

  it('quem é só membro vê a ficha e avalia, mas não administra; e pode sair do clube', async () => {
    const user = openMembers('Member')
    await user.click(await screen.findByRole('button', { name: 'Avaliar Bia' }))
    await screen.findByRole('dialog', { name: 'Avaliar Bia' })
    await user.keyboard('{Escape}')
    await user.click(await screen.findByRole('button', { name: 'Ver a ficha de Bia' }))
    await screen.findByText('30 anos')
    for (const name of ['Editar Bia', 'Remover Bia', 'Eleger vice', 'Definir mensalistas', 'Adicionar jogador']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.getByRole('button', { name: 'Sair do clube', hidden: true })).toBeInTheDocument()
  })

  it('o campeonato não tem mais a aba Elenco', async () => {
    signIn()
    serve({ 'GET /api/championships/k1': championship(), 'GET /api/championships/k1/game-days': [] })
    openSite('/campeonatos/k1?aba=jogos')
    expect((await screen.findAllByRole('tab')).map((tab) => tab.textContent)).toEqual(['Classificação', 'Jogos', 'Histórico', 'Estatísticas', 'Craques e perebas', 'Duplas e rodízio', 'Configuração'])
  })
})
