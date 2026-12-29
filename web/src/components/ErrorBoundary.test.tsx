import { screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { championship } from '../test/fixtures'
import { openSite, signIn } from '../test/render'
import { serve } from '../test/server'

afterEach(() => vi.restoreAllMocks())

it('um erro na tela mostra um aviso com "Recarregar", e não uma tela branca', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => undefined)
  signIn()
  // Resposta num formato que a tela não conhece, como na troca de versão com a página aberta.
  serve({ 'GET /api/championships/k1': { ...championship(), players: undefined }, 'GET /api/championships/k1/game-days': [] })
  openSite('/campeonatos/k1?aba=jogos')
  expect(await screen.findByText('Não deu para mostrar esta tela')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Recarregar' })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Ir para o Início' })).toHaveAttribute('href', '/')
})
