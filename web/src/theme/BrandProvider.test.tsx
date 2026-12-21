import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Problem, serve } from '../test/server'
import { openSite, signIn } from '../test/render'
import { siteBrand } from './brand'

/** Cor do topo da tela aberta. */
const heroOf = (title: string) => screen.getByRole('heading', { level: 1, name: title }).closest('header')

describe('tema do clube', () => {
  it('o clube usa as cores dele, e fora dele voltam as do site', async () => {
    signIn()
    const user = openSite('/clubes/c1')
    await screen.findByRole('heading', { level: 1, name: 'Clube Aurora' })
    expect(heroOf('Clube Aurora')).toHaveStyle({ backgroundColor: '#B91C1C' })

    await user.click(screen.getByRole('link', { name: 'Início' }))
    await screen.findByRole('heading', { level: 1, name: 'Olá, Ana' })
    expect(heroOf('Olá, Ana')).toHaveStyle({ backgroundColor: siteBrand.hero.background })
  })

  it('ao recarregar a página, já começa nas cores do clube', async () => {
    sessionStorage.setItem('cores-do-clube', '#B91C1C,#FACC15')
    signIn()
    openSite('/clubes/c1')
    // Antes de o clube carregar, o título ainda é o provisório.
    await screen.findByRole('heading', { level: 1, name: 'Clube' })
    expect(heroOf('Clube')).toHaveStyle({ backgroundColor: '#B91C1C' })
  })

  it('a tela de entrada usa as cores do site', async () => {
    sessionStorage.setItem('cores-do-clube', '#B91C1C,#FACC15')
    serve({ 'GET /api/me': new Problem(401, 'Entre na sua conta.'), 'GET /api/auth/providers': { google: false } })
    openSite('/clubes/c1')
    await screen.findByRole('heading', { name: 'Entrar' })
    await waitFor(() => expect(sessionStorage.getItem('cores-do-clube')).toBe(''))
  })
})
