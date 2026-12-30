import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { button, openSite, signIn } from '../../test/render'
import { guideTabs } from './guide'

const topics = guideTabs.flatMap((tab) => tab.topics)

describe('tutorial', () => {
  it('o link do menu, em cima do usuário, abre o tutorial e fica marcado', async () => {
    signIn()
    const user = openSite('/')
    const link = await screen.findByRole('link', { name: 'Como usar' })
    expect(link).not.toHaveAttribute('aria-current')
    const account = await screen.findByRole('link', { name: 'Ana' })
    expect(link.compareDocumentPosition(account)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)

    await user.click(link)
    expect(await screen.findByRole('heading', { level: 1, name: 'Como usar o sistema' })).toBeInTheDocument()
    expect(location.pathname).toBe('/como-usar')
    expect(screen.getByRole('link', { name: 'Como usar' })).toHaveAttribute('aria-current', 'page')
  })

  it('começa com o primeiro assunto aberto; os outros abrem um a um ou todos juntos', async () => {
    signIn()
    const user = openSite('/como-usar')
    const first = await screen.findByRole('button', { name: /^1\. Complete seu cadastro/ })
    const club = button(/^2\. Entre no seu clube/)
    expect(first).toHaveAttribute('aria-expanded', 'true')
    expect(club).toHaveAttribute('aria-expanded', 'false')

    await user.click(club)
    const region = await screen.findByRole('region', { name: /^2\. Entre no seu clube/ })
    expect(within(region).getAllByRole('listitem')).toHaveLength(4)
    // Os asteriscos do texto viram negrito.
    expect(within(region).getByText('Pedir para entrar').tagName).toBe('STRONG')
    expect(within(region).getByRole('link', { name: 'Abrir Clubes' })).toHaveAttribute('href', '/clubes')

    await user.click(button('Abrir todos'))
    expect(button(/^4\. Acompanhe/)).toHaveAttribute('aria-expanded', 'true')
    await user.click(button('Fechar todos'))
    expect(first).toHaveAttribute('aria-expanded', 'false')
  })

  it('cada aba mostra os assuntos dela', async () => {
    signIn()
    const user = openSite('/como-usar')
    for (const tab of guideTabs) {
      await user.click(await screen.findByRole('tab', { name: tab.label }))
      await waitFor(() => expect(screen.getByRole('heading', { level: 2, name: tab.title })).toBeInTheDocument())
      expect(screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual(tab.topics.map((topic) => topic.title))
    }
  })

  it('o conteúdo não repete assunto nem deixa negrito aberto', () => {
    expect(new Set(topics.map((topic) => topic.id)).size).toBe(topics.length)
    for (const { intro, steps = [], tip = '' } of topics) {
      for (const text of [intro, ...steps, tip]) expect(text.split('**').length % 2, text).toBe(1)
    }
  })
})
