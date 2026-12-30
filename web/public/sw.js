/*
 * Service worker do app: deixa o sistema instalável, mostra "Sem conexão" quando a internet cai
 * e recebe os avisos no celular.
 * Os dados (listas, classificação) nunca ficam guardados aqui: vêm sempre da API, atualizados.
 */
const CACHE = 'cade-v1'
const OFFLINE = '/offline.html'
const STATIC = [OFFLINE, '/icons/icon-192.png', '/favicon.svg']

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(STATIC)).then(() => self.skipWaiting()))
})

self.addEventListener('activate', (event) => {
  // Versão nova do app: apaga o que a anterior guardou.
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((key) => key !== CACHE).map((key) => caches.delete(key))))
      .then(() => self.clients.claim()),
  )
})

self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)
  if (request.method !== 'GET' || url.origin !== self.location.origin || url.pathname.startsWith('/api/')) return

  if (request.mode === 'navigate') {
    event.respondWith(fetch(request).catch(() => caches.match(OFFLINE)))
    return
  }

  // Arquivos do build têm o conteúdo no nome: o que já foi baixado não muda e pode abrir direto do aparelho.
  if (url.pathname.startsWith('/assets/') || url.pathname.startsWith('/icons/')) {
    event.respondWith(
      caches.match(request).then((cached) => cached ?? fetch(request).then((response) => {
        if (response.ok) {
          const copy = response.clone()
          void caches.open(CACHE).then((cache) => cache.put(request, copy))
        }
        return response
      })),
    )
  }
})

self.addEventListener('push', (event) => {
  let data = {}
  try {
    data = event.data ? event.data.json() : {}
  } catch {
    data = { body: event.data ? event.data.text() : '' }
  }

  event.waitUntil(self.registration.showNotification(data.title || 'Cadê a escalação?', {
    body: data.body || '',
    icon: '/icons/icon-192.png',
    badge: '/icons/icon-192.png',
    lang: 'pt-BR',
    // O mesmo aviso, se chegar duas vezes, fica no lugar do primeiro.
    tag: data.tag || '',
    data: { url: data.url || '/' },
  }))
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const target = new URL(event.notification.data?.url || '/', self.location.origin).href
  // Se o app já está aberto, usa a mesma janela; senão, abre uma.
  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windows) => {
      const open = windows.find((client) => new URL(client.url).origin === self.location.origin)
      return open ? open.focus().then((client) => client.navigate(target)) : self.clients.openWindow(target)
    }),
  )
})
