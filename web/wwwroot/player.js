import { transfer } from './transfer.js'
import { paint, sizeCanvas } from './painting.js'
import { announce, changeMode, controls, describe, focusActions } from './controls.js'
import { voices } from './voices.js'

const stage = document.querySelector('#stage')
const canvas = document.querySelector('#city')
const shortcuts = document.querySelector('#shortcuts')
// Old offline installations cannot read v3. Leave their original key intact.
const storageKey = 'floor-stories.tower.v3'
const legacyKey = 'floor-stories.tower.v1'
const readTower = () => load(storageKey) ?? load(legacyKey)
const viewKey = 'floor-stories.mode'
const keysKey = 'floor-stories.shortcuts'
const pilot = new URL('.', location.href).pathname.endsWith('/gemma/')
const demo = pilot && new URLSearchParams(location.search).get('torn') !== '1'
const temporary = new Map()

function warn(message) {
  const box = document.querySelector('#warning')
  box.hidden = false
  box.textContent = message
}

function load(key) {
  if (demo) return temporary.get(key) ?? null
  try {
    return localStorage.getItem(key)
  } catch {
    warn('Lagring är avstängd. Tornet finns kvar så länge sidan är öppen.')
    return null
  }
}

function store(key, value) {
  if (demo) { temporary.set(key, value); return true }
  try {
    localStorage.setItem(key, value)
    return true
  } catch {
    warn('Det gick inte att spara i webbläsaren. Tornet finns kvar så länge sidan är öppen.')
    return false
  }
}

function run(player) {
  const savedMode = load(viewKey)
  let textMode = savedMode === 'text' || (!savedMode && matchMedia('(forced-colors: active)').matches)
  let snapshot = readTower()
  let width, height, lastFrame = 0, lastSummary = 0, gesture
  let conflict = false

  function save() {
    // A backgrounded tab must not overwrite progress made in another one.
    if (readTower() !== snapshot) {
      if (conflict) return
      conflict = true
      warn('Tornet har ändrats i en annan flik. Ladda om sidan för att använda den sparningen.')
      return
    }
    const value = player.Save()
    if (store(storageKey, value)) snapshot = value
  }

  function draw(dt = 0) {
    if (player.Render(dt, width, height, !textMode)) save()
    if (textMode && (dt === 0 || performance.now() - lastSummary > 950)) {
      describe(player.Describe())
      lastSummary = performance.now()
    }
  }

  function resize() {
    width = Math.max(1, canvas.clientWidth || innerWidth)
    height = Math.max(1, canvas.clientHeight || innerHeight)
    if (!textMode) sizeCanvas(width, height)
    draw()
  }

  function frame(now) {
    if (!document.hidden) {
      const elapsed = now - lastFrame
      if (elapsed >= (textMode ? 125 : 32)) {
        draw(lastFrame && elapsed < 1000 ? Math.min(.25, elapsed / 1000) : 0)
        lastFrame = now
      }
    }
    requestAnimationFrame(frame)
  }

  const quiet = matchMedia('(prefers-reduced-motion: reduce)').matches
  function start(value) {
    player.Start(value, quiet)
    if (pilot) player.EnableVoices()
  }
  start(snapshot || '')
  const dialogue = document.querySelector('#dialogue')
  const openVoice = pilot && voices(player, dialogue, demo)
  if (demo) {
    document.querySelector('#transfer').hidden = true
    document.querySelector('#save-help').hidden = true
    const banner = document.querySelector('#demo')
    banner.hidden = false
    document.querySelector('#line-home').onclick = () => {
      if (!dialogue.open || !player.LiningLabel()) return
      player.Invoke('line-home')
      draw()
      openVoice()
    }
    const measure = () => stage.style.setProperty('--demo', banner.offsetHeight + 'px')
    measure()
    new ResizeObserver(measure).observe(banner)
    for (const id of ['lobby', 'build-2', 'build-5', 'tab-2', 'talk']) player.Invoke(id)
  }
  // Keep one last copy if the current version could not use the stored snapshot.
  if (snapshot && snapshot !== player.Save()) store(storageKey + '.recovery', snapshot)
  // A file can replace local progress only after confirmation and backup.
  const backupKey = storageKey + '.previous'
  if (!demo) transfer(player, () => load(backupKey) ?? load(legacyKey + '.previous'), candidate => {
    if (conflict || readTower() !== snapshot) return false
    const before = player.Save()
    if (!store(backupKey, before) || !store(storageKey, candidate)) return false
    start(candidate)
    snapshot = candidate
    lastFrame = 0
    draw()
    return true
  })
  shortcuts.checked = load(keysKey) !== 'off'
  shortcuts.addEventListener('change', () => store(keysKey, shortcuts.checked ? 'on' : 'off'))
  document.querySelector('#cover').hidden = true
  stage.hidden = false
  changeMode(textMode)
  resize()
  if (demo) openVoice()

  stage.addEventListener('click', event => {
    const button = event.target.closest('button')
    if (!button || button.closest('#transfer')) return
    const { action, room } = button.dataset
    if (action === 'voice' && pilot) { openVoice(); return }
    if (action === 'access') {
      textMode = !textMode
      changeMode(textMode)
      store(viewKey, textMode ? 'text' : 'picture')
      resize()
      return
    }
    player.Invoke(action || room)
    draw()
    if (room) focusActions()
  })

  addEventListener('keydown', event => {
    if (dialogue.open) return
    if (event.ctrlKey || event.metaKey || event.altKey || event.shiftKey && event.key !== '+') return
    if (event.target.matches('input, summary') || event.defaultPrevented) return
    const key = event.key
    if (!shortcuts.checked && key !== 'Escape') return
    const camera = ['ArrowUp', 'ArrowDown', 'Home', 'End'].includes(key)
    const pause = key === ' ' && event.target === document.body && !textMode
    if (!pause && !(camera && !textMode) &&
        !['p', 'P', '1', '2', '3', '4', '5', '+', '=', '-', 'ArrowLeft', 'ArrowRight', 'Escape'].includes(key)) return
    event.preventDefault()
    if (event.repeat && !key.startsWith('Arrow')) return
    player.Key(key)
    draw()
  })

  canvas.addEventListener('pointerdown', event => {
    if (!event.isPrimary || event.button !== 0) { gesture = null; return }
    gesture = { id: event.pointerId, y: event.clientY, x: event.clientX, moved: false }
    canvas.setPointerCapture(event.pointerId)
  })
  canvas.addEventListener('pointermove', event => {
    if (gesture?.id !== event.pointerId) return
    const dy = gesture.y - event.clientY
    if (!gesture.moved && Math.abs(dy) < 7 && Math.abs(gesture.x - event.clientX) < 7) return
    gesture.moved = true
    gesture.y = event.clientY
    player.Scroll(dy)
    draw()
  })
  canvas.addEventListener('pointerup', event => {
    if (gesture?.id !== event.pointerId) return
    if (!gesture.moved) {
      const rect = canvas.getBoundingClientRect()
      player.Tap(event.clientX - rect.x, event.clientY - rect.y)
      draw()
    }
    gesture = null
  })
  canvas.addEventListener('pointercancel', () => { gesture = null })
  canvas.addEventListener('wheel', event => {
    if (!event.ctrlKey && !event.metaKey) {
      player.Scroll(event.deltaY * (event.deltaMode === 1 ? 18 : 1))
      draw()
    }
  }, { passive: true })

  addEventListener('resize', resize)
  document.addEventListener('visibilitychange', () => {
    lastFrame = 0
    if (document.hidden) save()
  })
  addEventListener('pagehide', save)
  requestAnimationFrame(frame)
}

document.querySelector('#retry').onclick = () => location.reload()
try {
  const { dotnet } = await import('./_framework/dotnet.js')
  const runtime = await dotnet.create()
  runtime.setModuleImports('floor', { paint, controls, announce })
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)
  run(exports.Floor.Web.Player)
  if ('serviceWorker' in navigator && location.protocol !== 'file:') {
    // Registration is optional. No failed install should stop the simulation.
    navigator.serviceWorker.register('./sw.js', { updateViaCache: 'none' })
      .then(registration => navigator.serviceWorker.ready.then(active => {
        if (active.scope === registration.scope) {
          document.querySelector('#offline').textContent = 'Spelet är sparat på enheten och kan öppnas utan internet.'
        }
      })).catch(() => {})
  }
} catch (error) {
  console.error(error)
  document.querySelector('#loading').textContent = 'Kunde inte öppna spelet. Kontrollera anslutningen och försök igen.'
  document.querySelector('#retry').hidden = false
  document.querySelector('#cover').hidden = false
  stage.hidden = true
}
