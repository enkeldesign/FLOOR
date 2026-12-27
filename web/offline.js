// Generated into the published root. Never store saves, API calls or credentials here.
const scope = self.registration.scope
const prefix = 'floor-stories:' + scope + ':'
const current = prefix + '__VERSION__'
const assets = new Set(__ENTRIES__.map(file => new URL(file, scope).href))
const entry = new URL('index.html', scope).href

self.addEventListener('install', event => {
  // Leave the previous version active if even one new asset is unavailable.
  event.waitUntil(caches.open(current).then(cache =>
    cache.addAll([...assets].map(url => new Request(url, { cache: 'reload' })))))
})

self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    for (const key of await caches.keys()) {
      if (key.startsWith(prefix) && key !== current) await caches.delete(key)
    }
    await self.clients.claim()
  })())
})

self.addEventListener('fetch', event => {
  const request = event.request
  if (request.method !== 'GET' || request.headers.has('authorization')) return
  const url = new URL(request.url)
  if (url.origin !== self.location.origin) return
  if (request.mode === 'navigate') url.search = ''
  const key = url.href === scope ? entry : url.href
  if (!assets.has(key)) return
  event.respondWith(caches.open(current).then(async cache => (await cache.match(key)) || fetch(request)))
})
