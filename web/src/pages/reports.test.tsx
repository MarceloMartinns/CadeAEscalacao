import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { ana, bia, championship, clubSummary } from '../test/fixtures'
import { button, choose, openSite, signIn } from '../test/render'
import { serve, writes } from '../test/server'

const photo = 'https://example.com/foto.jpg'
const reported = { id: 'r1', name: 'Bia', isCrest: false, imageUrl: photo, reports: 2, reasons: ['Nudity', 'Offensive'], firstReportedAt: '2026-12-20T12:00:00Z' }
const row = { games: 3, goals: 2, assists: 1, yellowCards: 0, redCards: 0 }

describe('denúncia de fotos', () => {
  beforeEach(() => signIn('Member'))

  it('a ficha de um colega com foto deixa denunciar, com o motivo', async () => {
    serve({
      'GET /api/championships/k1': championship(),
      'GET /api/championships/k1/stats?seasonId=s1': [{ person: { ...bia, photoUrl: photo }, ...row }, { person: { ...ana, photoUrl: photo }, ...row, goals: 1 }],
      'GET /api/championships/k1/profiles?seasonId=s1': { seasonName: 'Temporada 2026', usesFeet: true, hiddenGames: 0, players: [] },
      'POST /api/image-reports': undefined,
    })
    const user = openSite('/campeonatos/k1?aba=estatisticas')
    // A própria foto se troca no cadastro.
    await user.click(await screen.findByRole('button', { name: 'Ana' }))
    expect(await screen.findByRole('dialog', { name: 'Ficha do jogador' })).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('button', { name: /^Denunciar/ })).not.toBeInTheDocument())
    await user.keyboard('{Escape}')
    await user.click(await screen.findByRole('button', { name: 'Bia' }))
    await user.click(await screen.findByRole('button', { name: 'Denunciar foto de Bia' }))
    expect(button('Denunciar')).toBeDisabled()
    await choose(user, /Motivo/, 'Violência')
    await user.click(button('Denunciar'))
    await waitFor(() => expect(writes()).toEqual([{ method: 'POST', url: '/api/image-reports', body: { personId: bia.id, clubId: null, reason: 'Violence' } }]))
  })

  it('a busca de clubes deixa denunciar o escudo', async () => {
    serve({ 'GET /api/clubs/search?text=aurora': [{ ...clubSummary(), myRole: null, crestUrl: photo }], 'POST /api/image-reports': undefined })
    const user = openSite('/clubes')
    await user.type(await screen.findByRole('textbox', { name: 'Nome do clube' }), 'aurora{Enter}')
    await user.click(await screen.findByRole('button', { name: 'Denunciar escudo de Clube Aurora' }))
    await choose(user, /Motivo/, 'Outro motivo')
    await user.click(button('Denunciar'))
    await waitFor(() => expect(writes()[0].body).toEqual({ personId: null, clubId: 'c1', reason: 'Other' }))
  })

  it('quem analisa chega pelo Início e mantém ou remove, com confirmação', async () => {
    serve({
      'GET /api/home': { games: [], friendlies: [], championships: [], alerts: [{ kind: 'ImageReport', clubId: null, tournamentId: null, title: 'Fotos denunciadas', text: '2 imagens esperam a sua análise.' }] },
      'GET /api/image-reports': [reported, { ...reported, id: 'r2', name: 'Clube Aurora', isCrest: true, reports: 1, reasons: ['Other'] }],
      'POST /api/image-reports/r1/removal': undefined, 'POST /api/image-reports/r2/dismissal': undefined,
    })
    const user = openSite('/')
    await user.click(await screen.findByRole('button', { name: 'Analisar' }))
    const card = within(await screen.findByRole('article', { name: 'Bia' }))
    expect(card.getByText('Nudez ou conteúdo sexual')).toBeInTheDocument()
    expect(card.getByText(/2 denúncias/)).toBeInTheDocument()
    await user.click(button('Manter o escudo do Clube Aurora'))
    await user.click(await screen.findByRole('button', { name: 'Remover a foto de Bia' }))
    expect(writes()).toHaveLength(1)
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Remover' }))
    await waitFor(() => expect(writes().map((w) => w.url)).toEqual(['/api/image-reports/r2/dismissal', '/api/image-reports/r1/removal']))
  })
})

describe('estatísticas do campeonato', () => {
  it('no vôlei não existe a aba', async () => {
    signIn()
    const volleyball = championship()
    serve({ 'GET /api/championships/k1': { ...volleyball, settings: { ...volleyball.settings, modality: 'Volleyball' } }, 'GET /api/championships/k1/ranking?seasonId=s1': [] })
    openSite('/campeonatos/k1')
    expect(await screen.findByRole('tab', { name: 'Histórico' })).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: 'Estatísticas' })).not.toBeInTheDocument()
  })
})
