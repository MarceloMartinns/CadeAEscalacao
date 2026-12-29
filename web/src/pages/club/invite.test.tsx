import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ClubDetails, Home } from '../../api/types'
import { bia, caio, clubDetails } from '../../test/fixtures'
import { button, choose, openSite, optionsOf, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

function openMembers(details: ClubDetails = clubDetails()) {
  signIn()
  serve({ 'GET /api/clubs/c1': details })
  return openSite('/clubes/c1?aba=membros')
}

describe('adicionar jogador ao clube', () => {
  it('sem conta, cria pelo apelido, com o tipo escolhido', async () => {
    const user = openMembers()
    serve({ 'POST /api/clubs/c1/members': { id: 'p-novo' } })
    await user.click(await screen.findByRole('button', { name: 'Adicionar jogador' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Adicionar jogador' }))
    expect(await optionsOf(user, /Tipo de jogador/)).toEqual(['Jogador sem conta', 'Jogador com conta'])
    await user.type(drawer.getByRole('textbox', { name: /Apelido/ }), ' Zeca ')
    await choose(user, /Joga como/, 'Suplente fixo')
    await user.click(drawer.getByRole('button', { name: 'Adicionar' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/clubs/c1/members', body: { name: 'Zeca', kind: 'FixedSubstitute' } }]))
  })

  it('com conta, mostra um cartão por pessoa e convida pelo "+"', async () => {
    const user = openMembers()
    serve({
      // Cada letra digitada faz uma busca; só o e-mail completo acha.
      ...Object.fromEntries([...'bia@example.com'].map((_, i, all) => all.slice(0, i + 1).join('')).filter((text) => text.length >= 2)
        .map((text) => [`GET /api/clubs/c1/people?text=${encodeURIComponent(text)}`, text === 'bia@example.com' ? [{ ...bia, fullName: 'Beatriz Souza' }] : []])),
      'POST /api/clubs/c1/invitations': { joined: false },
    })
    await user.click(await screen.findByRole('button', { name: 'Adicionar jogador' }))
    await choose(user, /Tipo de jogador/, 'Jogador com conta')
    const drawer = within(screen.getByRole('dialog', { name: 'Adicionar jogador' }))
    await user.type(drawer.getByRole('searchbox', { name: 'E-mail ou apelido' }), 'bia@example.com')
    const card = within(await drawer.findByRole('list', { name: 'Jogadores encontrados' }))
    expect(card.getByText('Beatriz Souza')).toBeInTheDocument()
    await user.click(card.getByRole('button', { name: 'Convidar Bia' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/clubs/c1/invitations', body: { personId: bia.id } }]))
    expect(await screen.findByText('Convite enviado. Bia vai ver o aviso no Início.')).toBeInTheDocument()
    expect(within(drawer.getByRole('list', { name: 'Convidados agora' })).getByText('Convite enviado')).toBeInTheDocument()
  })

  it('sem resultado, oferece criar como jogador sem conta com o que foi digitado', async () => {
    const user = openMembers()
    serve({ 'GET /api/clubs/c1/people?text=Ze': [], 'GET /api/clubs/c1/people?text=Zec': [], 'GET /api/clubs/c1/people?text=Zeca': [] })
    await user.click(await screen.findByRole('button', { name: 'Adicionar jogador' }))
    await choose(user, /Tipo de jogador/, 'Jogador com conta')
    await user.type(screen.getByRole('searchbox', { name: 'E-mail ou apelido' }), 'Zeca')
    await user.click(await screen.findByRole('button', { name: 'Adicionar como jogador sem conta' }))
    expect(screen.getByRole('textbox', { name: /Apelido/ })).toHaveValue('Zeca')
  })

  it('a diretoria vê os convites enviados e pode cancelar', async () => {
    const user = openMembers({ ...clubDetails(), invitations: [{ id: 'i1', person: caio }] })
    serve({ 'DELETE /api/clubs/c1/invitations/i1': undefined })
    await user.click(await screen.findByRole('button', { name: 'Cancelar o convite de Caio' }))
    await waitFor(() => expect(writes()).toEqual([{ method: 'DELETE', url: '/api/clubs/c1/invitations/i1', body: undefined }]))
  })
})

describe('convite no Início', () => {
  it('quem foi convidado aceita ou recusa ali mesmo', async () => {
    signIn('Member')
    serve({
      'GET /api/home': { games: [], friendlies: [], championships: [], alerts: [{ kind: 'ClubInvitation', clubId: 'c9', title: 'Clube Estrela', tournamentId: null, text: 'Você foi convidado para entrar no clube.' }] } satisfies Home,
      'POST /api/clubs/c9/invitations/answer': undefined,
    })
    const user = openSite('/')
    expect(await screen.findByText('Você foi convidado para entrar no clube.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Responder' })).not.toBeInTheDocument()
    await user.click(button('Aceitar o convite do Clube Estrela'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/clubs/c9/invitations/answer', body: { accept: true } }]))
  })
})
