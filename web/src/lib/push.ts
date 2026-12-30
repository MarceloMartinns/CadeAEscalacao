import { api } from '../api/client'

/**
 * - `supported`: este navegador recebe avisos.
 * - `install-first`: iPhone ou iPad fora do app instalado; lá os avisos só funcionam pelo ícone na Tela de Início.
 * - `unsupported`: navegador sem avisos.
 */
export type PushSupport = 'supported' | 'install-first' | 'unsupported'

/** Registra o service worker, que deixa o app instalável e recebe os avisos. */
export function registerServiceWorker() {
  if ('serviceWorker' in navigator) void navigator.serviceWorker.register('/sw.js').catch(() => undefined)
}

export function pushSupport(): PushSupport {
  if ('serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window) return 'supported'
  const isApple = /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
  const isInstalled = window.matchMedia?.('(display-mode: standalone)').matches || (navigator as Navigator & { standalone?: boolean }).standalone === true
  return isApple && !isInstalled ? 'install-first' : 'unsupported'
}

/** Permissão do navegador para mostrar avisos: `default` quer dizer que ainda não foi perguntado. */
export function pushPermission(): NotificationPermission {
  return 'Notification' in window ? Notification.permission : 'default'
}

/** A chave pública vem em base64 de URL; o navegador quer os bytes. */
export function keyBytes(base64Url: string): Uint8Array<ArrayBuffer> {
  const base64 = (base64Url + '='.repeat((4 - (base64Url.length % 4)) % 4)).replace(/-/g, '+').replace(/_/g, '/')
  const text = atob(base64)
  const bytes = new Uint8Array(new ArrayBuffer(text.length))
  for (let i = 0; i < text.length; i++) bytes[i] = text.charCodeAt(i)
  return bytes
}

export async function currentSubscription(): Promise<PushSubscription | null> {
  if (pushSupport() !== 'supported') return null
  const registration = await navigator.serviceWorker.ready
  return registration.pushManager.getSubscription()
}

/**
 * Pede a permissão e cadastra este aparelho na API. Devolve a resposta da pessoa:
 * `granted` cadastrou; `denied` ela bloqueou; `default` ela fechou a pergunta sem responder.
 */
export async function enablePush(publicKey: string): Promise<NotificationPermission> {
  const permission = await Notification.requestPermission()
  if (permission !== 'granted') return permission
  const { pushManager } = await navigator.serviceWorker.ready
  const options = { userVisibleOnly: true, applicationServerKey: keyBytes(publicKey) }
  let subscription: PushSubscription
  try {
    subscription = (await pushManager.getSubscription()) ?? (await pushManager.subscribe(options))
  } catch {
    // Inscrição antiga com outra chave do servidor: descarta e faz de novo.
    await (await pushManager.getSubscription())?.unsubscribe()
    subscription = await pushManager.subscribe(options)
  }

  await api.put('/api/notifications/devices', subscription.toJSON())
  return 'granted'
}

/** Para de receber avisos neste aparelho: tira da API e cancela no navegador. */
export async function disablePush() {
  const subscription = await currentSubscription()
  if (!subscription) return
  await api.post('/api/notifications/devices/remove', { endpoint: subscription.endpoint })
  await subscription.unsubscribe()
}

/** Desliga só no navegador, para quem excluiu a conta: a API já apagou os aparelhos dela. */
export const forgetPush = async () => void await (await currentSubscription())?.unsubscribe()
