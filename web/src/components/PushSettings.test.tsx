import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { keyBytes, pushSupport } from '../lib/push'
import { notificationSettings } from '../test/fixtures'
import { openSite, signIn } from '../test/render'
import { serve, writes } from '../test/server'

const endpoint = 'https://push.example.com/aparelho'

/** Navegador com service worker e push, como o Chrome. O jsdom não tem nenhum dos dois. */
function browserWithPush({ subscribed = false, answer = 'granted' as NotificationPermission } = {}) {
  const subscription = {
    endpoint,
    toJSON: () => ({ endpoint, expirationTime: null, keys: { p256dh: 'chave', auth: 'segredo' } }),
    unsubscribe: vi.fn(async () => true),
  }
  let current = subscribed ? subscription : null
  const pushManager = {
    getSubscription: vi.fn(async () => current),
    subscribe: vi.fn(async () => (current = subscription)),
  }
  Object.defineProperty(navigator, 'serviceWorker', { configurable: true, value: { ready: Promise.resolve({ pushManager }) } })
  vi.stubGlobal('PushManager', class {})
  const notification = { permission: 'default' as NotificationPermission, requestPermission: vi.fn(async () => (notification.permission = answer)) }
  vi.stubGlobal('Notification', notification)
  return { subscription, pushManager, notification }
}

afterEach(() => {
  Reflect.deleteProperty(navigator, 'serviceWorker')
  vi.unstubAllGlobals()
  localStorage.clear()
})

describe('avisos no celular', () => {
  it('a chave pública vira os bytes que o navegador pede', () => {
    expect([...keyBytes('AQID_-8')]).toEqual([1, 2, 3, 255, 239])
  })

  it('no iPhone fora do app instalado, pede para instalar antes', () => {
    vi.spyOn(navigator, 'userAgent', 'get').mockReturnValue('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Safari')
    expect(pushSupport()).toBe('install-first')
  })

  it('o cartão do Início ativa os avisos e cadastra o aparelho', async () => {
    signIn()
    const { notification } = browserWithPush()
    serve({ 'PUT /api/notifications/devices': undefined })
    const user = openSite('/')

    await user.click(await screen.findByRole('button', { name: 'Ativar' }))

    await waitFor(() => expect(writes()).toEqual([
      { method: 'PUT', url: '/api/notifications/devices', body: { endpoint, expirationTime: null, keys: { p256dh: 'chave', auth: 'segredo' } } },
    ]))
    expect(notification.requestPermission).toHaveBeenCalledOnce()
    expect(await screen.findByText('Avisos ativados neste aparelho.')).toBeInTheDocument()
    expect(screen.queryByText('Receber avisos no celular')).not.toBeInTheDocument()
  })

  it('"Agora não" esconde o cartão sem perguntar nada ao navegador, e ele não volta', async () => {
    signIn()
    const { notification } = browserWithPush()
    const user = openSite('/')

    await user.click(await screen.findByRole('button', { name: 'Agora não' }))

    expect(screen.queryByText('Receber avisos no celular')).not.toBeInTheDocument()
    expect(notification.requestPermission).not.toHaveBeenCalled()
    expect(localStorage.getItem('avisos-dispensados')).toBe('1')
  })

  it('quem bloqueia no navegador vê como liberar, e nada é cadastrado', async () => {
    signIn()
    browserWithPush({ answer: 'denied' })
    const user = openSite('/')

    await user.click(await screen.findByRole('button', { name: 'Ativar' }))

    expect(await screen.findByText(/Os avisos foram bloqueados neste navegador/)).toBeInTheDocument()
    expect(writes()).toEqual([])
  })

  it('sem as chaves de envio no servidor, o cartão não aparece', async () => {
    signIn()
    browserWithPush()
    serve({ 'GET /api/notifications': notificationSettings({ publicKey: null }) })
    openSite('/')

    expect(await screen.findByRole('heading', { name: /Olá|Início/ })).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText('Receber avisos no celular')).not.toBeInTheDocument())
  })

  it('no cadastro, desliga um assunto e desativa o aparelho', async () => {
    signIn()
    const { subscription } = browserWithPush({ subscribed: true })
    serve({ 'PUT /api/notifications/preferences/VotingOpened': undefined, 'POST /api/notifications/devices/remove': undefined })
    const user = openSite('/perfil')

    const section = within((await screen.findByRole('heading', { name: 'Avisos no celular' })).closest('section')!)
    expect(await section.findByText('Este aparelho recebe avisos.')).toBeInTheDocument()
    await user.click(section.getByRole('switch', { name: 'Votação aberta' }))
    await user.click(section.getByRole('button', { name: 'Desativar neste aparelho' }))

    await waitFor(() => expect(writes()).toEqual([
      { method: 'PUT', url: '/api/notifications/preferences/VotingOpened', body: { enabled: false } },
      { method: 'POST', url: '/api/notifications/devices/remove', body: { endpoint } },
    ]))
    expect(subscription.unsubscribe).toHaveBeenCalledOnce()
    expect(await section.findByRole('button', { name: 'Ativar neste aparelho' })).toBeInTheDocument()
  })

  it('ao sair da conta, o aparelho deixa de receber os avisos', async () => {
    signIn()
    browserWithPush({ subscribed: true })
    serve({ 'POST /api/notifications/devices/remove': undefined, 'POST /api/auth/logout': undefined, 'GET /api/auth/providers': { google: false } })
    const user = openSite('/')

    await user.click(await screen.findByRole('button', { name: 'Sair' }))

    // Primeiro o aparelho, enquanto a pessoa ainda está logada; depois a saída.
    await waitFor(() => expect(writes().map(({ url }) => url)).toEqual(['/api/notifications/devices/remove', '/api/auth/logout']))
  })
})
