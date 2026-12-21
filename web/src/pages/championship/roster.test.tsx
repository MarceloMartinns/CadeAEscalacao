import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { championship } from '../../test/fixtures'
import { choose, openSite, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'

describe('elenco do campeonato', () => {
  it('a diretoria cria quem não tem conta, que já entra no elenco, e escolhe o tipo', async () => {
    signIn()
    serve({
      'GET /api/championships/k1': championship({ roster: [] }), 'GET /api/clubs/c1/votes': [],
      'POST /api/clubs/c1/members': { id: 'p-novo' }, 'PUT /api/championships/k1/players/p-novo': undefined,
    })
    const user = openSite('/campeonatos/k1?aba=elenco')
    await user.click(await screen.findByRole('button', { name: 'Colocar no elenco' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Colocar no elenco' }))
    await user.type(drawer.getByRole('textbox', { name: 'Jogador sem conta' }), 'Zeca{Enter}')
    await waitFor(() => expect(writes()).toHaveLength(1))
    await choose(user, /Entram como/, 'Suplente fixo')
    await user.click(drawer.getByRole('button', { name: 'Colocar' }))
    await waitFor(() => expect(writes()).toEqual([
      { method: 'POST', url: '/api/clubs/c1/members', body: { name: 'Zeca' } },
      { method: 'PUT', url: '/api/championships/k1/players/p-novo', body: { kind: 'FixedSubstitute', positions: [], rating: null } },
    ]))
  })
})
