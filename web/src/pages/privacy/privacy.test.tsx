import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { AccountDeletion } from '../../api/types'
import { me } from '../../test/fixtures'
import { button, openSite, signIn } from '../../test/render'
import { Problem, serve, writes } from '../../test/server'
import { policy } from './policy'

const deletion = (change: Partial<AccountDeletion> = {}): AccountDeletion => ({ hasPassword: true, clubsToHandOver: [], clubsLeftAlone: [], tournamentsLeftAlone: [], ...change })
const privacy = { version: '2026-12-30', controller: null, contact: null }

async function openDeletion(info: AccountDeletion) {
  signIn()
  serve({ 'GET /api/me/deletion': info, 'GET /api/auth/providers': { google: false } })
  const user = openSite('/perfil')
  await user.click(await screen.findByRole('button', { name: 'Excluir minha conta' }))
  const drawer = within(await screen.findByRole('dialog', { name: 'Excluir minha conta' }))
  return { user, drawer, submit: drawer.getByRole('button', { name: 'Excluir conta' }) }
}

afterEach(() => vi.restoreAllMocks())

describe('política de privacidade', () => {
  it('abre sem login, com a versão e o responsável', async () => {
    serve({ 'GET /api/privacy': { ...privacy, controller: 'Fulano de Tal', contact: 'contato@example.com' } })
    openSite('/privacidade')
    expect(await screen.findByText('Versão de 30/12/2026')).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1, name: 'Política de privacidade' })).toBeInTheDocument()
    for (const { title } of policy) expect(screen.getByRole('heading', { level: 2, name: title })).toBeInTheDocument()
    expect(screen.getByText('Fulano de Tal')).toBeInTheDocument()
    expect(screen.getByText('Contato: contato@example.com')).toBeInTheDocument()
  })

  it('avisa que falta o responsável e não mostra contato vazio', async () => {
    serve({ 'GET /api/privacy': privacy })
    openSite('/privacidade')
    expect(await screen.findByText('O responsável ainda não foi informado.')).toBeInTheDocument()
    expect(screen.queryByText(/^Contato:/)).not.toBeInTheDocument()
  })

  it('só cria a conta depois do aceite', async () => {
    serve({ 'GET /api/auth/providers': { google: true }, 'POST /api/auth/register': undefined, 'GET /api/me': { ...me, profile: null } })
    const user = openSite('/cadastro')
    await user.type(await screen.findByLabelText(/^E-mail/), 'novo@example.com')
    await user.type(screen.getByLabelText(/^Senha/), 'senha-de-teste')
    expect(button('Criar conta')).toBeDisabled()
    expect(screen.getByRole('link', { name: /^Ler a política/ })).toHaveAttribute('href', '/privacidade')
    expect(await screen.findByText(/Ao criar a conta com o Google, você aceita/)).toBeInTheDocument()

    await user.click(screen.getByRole('checkbox', { name: /Li e aceito a política de privacidade/ }))
    await user.click(button('Criar conta'))
    await screen.findByRole('heading', { name: 'Complete seu cadastro' })
    expect(writes()).toEqual([{ method: 'POST', url: '/api/auth/register', body: { email: 'novo@example.com', password: 'senha-de-teste', acceptedPrivacy: true } }])
    // Quem desiste antes de completar o cadastro também consegue excluir a conta.
    expect(button('Excluir minha conta')).toBeInTheDocument()
  })
})

describe('meus dados', () => {
  it('baixa o arquivo e, se der erro, mostra a mensagem sem sair da tela', async () => {
    signIn()
    serve({ 'GET /api/me/export': { conta: { email: 'ana@example.com' } } })
    URL.createObjectURL = vi.fn(() => 'blob:dados')
    URL.revokeObjectURL = vi.fn()
    const names: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) { names.push(`${this.download} ${this.href}`) })
    const user = openSite('/perfil')
    await user.click(await screen.findByRole('button', { name: 'Baixar meus dados' }))
    await screen.findByText('Arquivo baixado.')
    expect(names).toEqual(['meus-dados.json blob:dados'])

    serve({ 'GET /api/me/export': new Problem(404, 'Esta conta não existe mais.') })
    await user.click(button('Baixar meus dados'))
    expect(await screen.findByText('Esta conta não existe mais.')).toBeInTheDocument()
    expect(names).toHaveLength(1)
  })

  it('exclui a conta com a senha e volta para a entrada', async () => {
    const { user, drawer, submit } = await openDeletion(deletion({ clubsLeftAlone: ['Clube Aurora'], tournamentsLeftAlone: ['Copa Verão'] }))
    const password = await drawer.findByLabelText(/^Sua senha/)
    expect(drawer.getByText('Clube Aurora')).toBeInTheDocument()
    expect(drawer.getByText('Copa Verão')).toBeInTheDocument()
    expect(submit).toBeDisabled()

    serve({ 'POST /api/me/deletion': new Problem(422, 'Senha incorreta.') })
    await user.type(password, 'errada')
    await user.click(submit)
    expect(await screen.findByText('Senha incorreta.')).toBeInTheDocument()
    expect(location.pathname).toBe('/perfil')

    serve({ 'POST /api/me/deletion': () => { serve({ 'GET /api/me': new Problem(401, '') }) } })
    await user.clear(password)
    await user.type(password, 'senha-de-teste')
    await user.click(submit)
    await waitFor(() => expect(location.pathname).toBe('/entrar'))
    expect(writes().at(-1)).toEqual({ method: 'POST', url: '/api/me/deletion', body: { password: 'senha-de-teste' } })
  })

  it('o presidente precisa passar a presidência antes', async () => {
    const { drawer, submit } = await openDeletion(deletion({ clubsToHandOver: ['Clube Aurora'] }))
    expect(await drawer.findByText(/Você é presidente de Clube Aurora/)).toBeInTheDocument()
    expect(drawer.queryByLabelText(/^Sua senha/)).not.toBeInTheDocument()
    expect(submit).toBeDisabled()
  })

  it('quem entra com o Google confirma escrevendo a palavra', async () => {
    const { user, drawer, submit } = await openDeletion(deletion({ hasPassword: false }))
    serve({ 'POST /api/me/deletion': () => { serve({ 'GET /api/me': new Problem(401, '') }) } })
    const word = await drawer.findByLabelText(/^Escreva EXCLUIR/)
    await user.type(word, 'exclui')
    expect(submit).toBeDisabled()
    await user.type(word, 'r')
    await user.click(submit)
    await waitFor(() => expect(location.pathname).toBe('/entrar'))
    expect(writes().at(-1)?.body).toEqual({ password: null })
  })
})
