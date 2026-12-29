import { transfer } from './transfer.js'
import { paint, sizeCanvas } from './painting.js'
import { announce, changeMode, controls, describe, focusActions } from './controls.js'
import { voices } from './voices.js'

const stage = document.querySelector('#stage')
const canvas = document.querySelector('#city')
const shortcuts = document.querySelector('#shortcuts')
// Keep earlier versions intact for cached clients during the upgrade.
const quay = new URL('.', location.href).pathname.endsWith('/quay/')
const storageKey = quay ? 'floor-stories.quay.v1' : 'floor-stories.tower.v5'
const settings = quay ? 'floor-stories.quay.' : 'floor-stories.'
const fitKey = settings + 'fit'
const readTower = (suffix = '') => quay ? load(storageKey + suffix) : load(storageKey + suffix) ??
  load('floor-stories.tower.v4' + suffix) ?? load('floor-stories.tower.v3' + suffix) ?? load('floor-stories.tower.v1' + suffix)
const viewKey = settings + 'mode'
const keysKey = settings + 'shortcuts'
const pilot = new URL('.', location.href).pathname.endsWith('/gemma/')
const options = new URLSearchParams(location.search)
// Older links used ?torn=1. Keep them pointing to the same personal save.
const demo = pilot && (options.get('tower') ?? options.get('torn')) !== '1'
const openHouse = demo && options.get('visit') === '1'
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
    warn('Storage is off. Your tower will last until you close the page.')
    return null
  }
}

function store(key, value) {
  if (demo) { temporary.set(key, value); return true }
  try {
    localStorage.setItem(key, value)
    return true
  } catch {
    warn('Could not save in this browser. Your tower will last until you close the page.')
    return false
  }
}

function run(player, example) {
  const savedMode = load(viewKey)
  let textMode = savedMode === 'text' || (!savedMode && matchMedia('(forced-colors: active)').matches)
  let snapshot = readTower()
  let fit = openHouse || (quay && !snapshot) || load(fitKey) === 'on'
  let width, height, lastFrame = 0, lastSummary = 0, gesture
  let conflict = false, tipObserver
  const tip = document.querySelector('#rush')
  function dismissTip() {
    tip.hidden = true
    tipObserver?.disconnect()
    requestAnimationFrame(resize)
  }

  function save() {
    // A backgrounded tab must not overwrite progress made in another one.
    if (readTower() !== snapshot) {
      if (conflict) return
      conflict = true
      warn('Your tower changed in another tab. Reload to use that save.')
      return
    }
    const value = player.Save()
    if (store(storageKey, value)) snapshot = value
  }

  function draw(dt = 0) {
    if (player.Render(dt, width, height, !textMode)) save()
    if (!tip.hidden && stage.querySelector('[data-action="pause"]')?.textContent === 'Pause') dismissTip()
    if (!dt && player.Fits() !== fit) {
      fit = player.Fits()
      store(fitKey, fit ? 'on' : 'off')
    }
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
    player.SetFit(fit)
    if (pilot) player.EnableVoices(demo)
  }
  start(snapshot || example || '')
  if (quay && !snapshot) {
    // Let players inspect the queue and their options before time starts.
    player.Invoke('pause')
    player.Invoke('tab-1')
    tip.hidden = false
    const measure = () => stage.style.setProperty('--rush', tip.offsetHeight + 'px')
    measure()
    tipObserver = new ResizeObserver(measure)
    tipObserver.observe(tip)
    tip.querySelector('button').onclick = () => {
      dismissTip()
      stage.querySelector('[data-action="pause"]')?.focus()
    }
  }
  const dialogue = document.querySelector('#dialogue')
  document.querySelector('#chat-help').hidden = !pilot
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
    if (openHouse) {
      banner.firstChild.textContent = 'Open house · Not saved '
      player.Invoke('pause')
      player.Invoke('tab-4')
    } else {
      for (const id of ['lobby', 'build-2', 'build-5', 'tab-2', 'talk']) player.Invoke(id)
    }
  }
  // Keep one last copy if the current version could not use the stored snapshot.
  if (snapshot && snapshot !== player.Save()) store(storageKey + '.recovery', snapshot)
  // A file can replace local progress only after confirmation and backup.
  const backupKey = storageKey + '.previous'
  if (!demo) transfer(player, () => readTower('.previous'), candidate => {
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
  if (demo && !openHouse) openVoice()

  stage.addEventListener('click', event => {
    const button = event.target.closest('button')
    if (!button || button.closest('#transfer')) return
    const { action, room } = button.dataset
    if (action === 'voice' && pilot) { openVoice(true); return }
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
    const camera = ['ArrowUp', 'ArrowDown', 'Home', 'End', 'z', 'Z'].includes(key)
    const pause = key === ' ' && event.target === document.body && !textMode
    if (!pause && !(camera && !textMode) &&
        !['p', 'P', '1', '2', '3', '4', '5', '6', '+', '=', '-', 'ArrowLeft', 'ArrowRight', 'Escape'].includes(key)) return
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

// WebKit can trap on the first call into a newly loaded game. Only retry
// during startup. The marker survives a reload in this history entry alone.
function markRetry(retrying) {
  try {
    history.replaceState({ ...history.state, floorBootRetry: retrying }, '')
    return history.state?.floorBootRetry === retrying
  } catch {
    return false
  }
}

document.querySelector('#retry').onclick = () => location.reload()
try {
  const { dotnet } = await import('./_framework/dotnet.js')
  const runtime = await dotnet.create()
  runtime.setModuleImports('floor', { paint, controls, announce })
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)
  const player = exports.Floor.Web.Player
  let example
  if (openHouse || (quay && !readTower())) {
    const file = await fetch(quay ? './morning.json' : './open-house.json')
    if (!file.ok) throw new Error('Missing starting tower')
    example = JSON.parse(player.InspectFile(await file.text())).save
    if (!example) throw new Error('Invalid starting tower')
  }
  run(player, example)
  if (history.state?.floorBootRetry) markRetry(false)
  if ('serviceWorker' in navigator && location.protocol !== 'file:') {
    // Registration is optional. No failed install should stop the simulation.
    navigator.serviceWorker.register('./sw.js', { updateViaCache: 'none' })
      .then(registration => navigator.serviceWorker.ready.then(active => {
        if (active.scope === registration.scope) {
          document.querySelector('#offline').textContent = 'The game is saved on this device. You can now open it offline.'
        }
      })).catch(() => {})
  }
} catch (error) {
  console.error(error)
  document.querySelector('#cover').hidden = false
  stage.hidden = true
  const loading = document.querySelector('#loading')
  const trapped = typeof WebAssembly !== 'undefined' && error instanceof WebAssembly.RuntimeError
  const exited = error?.name === 'ExitStatus' && error.status !== 0
  if ((trapped || exited) && !history.state?.floorBootRetry && markRetry(true)) {
    loading.textContent = 'Opening the neighbourhood again…'
    location.reload()
  } else {
    loading.textContent = 'Couldn’t open the game. Please try again.'
    document.querySelector('#retry').hidden = false
  }
}
