import { overview } from './places.js'
import { traffic } from './traffic.js'
import { directory } from './directory.js'
import { towers, slots, primary, current, upgraded } from './towers.js'
import { transfer } from './transfer.js'
import { paint, sizeCanvas } from './painting.js'
import { announce, changeMode, controls, describe, focusActions } from './controls.js'
import { voices } from './voices.js'

const stage = document.querySelector('#stage')
const canvas = document.querySelector('#city')
const shortcuts = document.querySelector('#shortcuts')
// Keep earlier versions intact for cached clients during the upgrade.
const quay = new URL('.', location.href).pathname.endsWith('/quay/')
let storageKey = quay ? 'floor-stories.quay.v6' : primary
const settings = quay ? 'floor-stories.quay.' : 'floor-stories.'
const fitKey = settings + 'fit'
function readSlot(key, suffix = '') {
  const value = load(key + suffix)
  if (value !== null) return value
  if (quay) return load('floor-stories.quay.v5' + suffix) ?? load('floor-stories.quay.v4' + suffix) ?? load('floor-stories.quay.v3' + suffix) ?? load('floor-stories.quay.v2' + suffix) ?? load('floor-stories.quay.v1' + suffix)
  for (const version of key === primary ? [10, 9, 8, 7, 6, 5, 4, 3, 2, 1] : [10, 9, 8, 7, 6]) {
    const old = load(key.replace(primary, 'floor-stories.tower.v' + version) + suffix)
    if (old !== null) return old
  }
  return null
}
const readTower = (suffix = '') => readSlot(storageKey, suffix)
const viewKey = settings + 'mode'
const keysKey = settings + 'shortcuts'
const pilot = new URL('.', location.href).pathname.endsWith('/gemma/')
const options = new URLSearchParams(location.search)
// Older links used ?torn=1. Keep them pointing to the same personal save.
const demo = pilot && (options.get('tower') ?? options.get('torn')) !== '1'
const openHouse = demo && options.get('visit') === '1'
const rushVisit = openHouse && options.get('rush') === '1'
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
  const personal = !demo && !quay
  if (personal) {
    const keys = slots(), last = load(current) ?? upgraded(load('floor-stories.current.v10') ?? load('floor-stories.current.v9') ?? load('floor-stories.current.v8') ?? load('floor-stories.current.v7') ?? load('floor-stories.current'))
    const valid = key => player.InspectTower(readSlot(key) || '')
    storageKey = keys.includes(last) && valid(last) ? last : keys.find(valid) || primary
  }
  let snapshot = readTower()
  let welcome = personal && !player.InspectTower(snapshot || '')
  // Pins are a view preference for this browser and tower slot. Visits use
  // the existing in-memory store and never touch a player's own directory.
  const people = directory(player, draw, ids => store(storageKey + '.pins', ids))
  const dispatch = traffic(player, draw, id => {
    player.Invoke('tab-2')
    people.openPerson(id)
  })
  const tower = document.querySelector('#tower-pages')
  const overviewButton = document.querySelector('#tower-nav [aria-controls="overview"]')
  const lifts = document.querySelector('#traffic')
  for (const button of document.querySelectorAll('#tower-nav button')) button.onclick = () => {
    player.Invoke(button === overviewButton ? 'tower-summary' : 'tower-desk')
    draw()
  }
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
    if (welcome) return false
    // A backgrounded tab must not overwrite progress made in another one.
    if (readTower() !== snapshot) {
      if (conflict) return false
      conflict = true
      warn('Your tower changed in another tab. Reload to use that save.')
      return false
    }
    const value = player.Save()
    if (!store(storageKey, value)) return false
    snapshot = value
    return true
  }

  function draw(dt = 0) {
    if (player.Render(dt, width, height, !textMode)) save()
    if (!tip.hidden && stage.querySelector('[data-action="pause"]')?.textContent === 'Pause') dismissTip()
    if (!dt && player.Fits() !== fit) {
      fit = player.Fits()
      store(fitKey, fit ? 'on' : 'off')
    }
    const listing = stage.classList.contains('directory')
    if (!listing) people.reset()
    if (lifts.hidden) dispatch.reset()
    if ((textMode || listing || !lifts.hidden || !tower.hidden) &&
        (dt === 0 || performance.now() - lastSummary > (lifts.hidden ? 950 : 250))) {
      const state = JSON.parse(player.Describe())
      if (textMode) describe(state)
      if (listing) people.render(state)
      if (!lifts.hidden) dispatch.render(state)
      if (!tower.hidden) {
        if (!document.querySelector('#overview').hidden) overview(state)
        else {
          const label = document.querySelector('#desk-heading')
          const line = document.querySelector('#selection')
          if (label.textContent !== state.desk) label.textContent = state.desk
          if (line.textContent !== state.cardText) line.textContent = state.cardText
        }
      }
      lastSummary = performance.now()
    }
  }

  function resize() {
    width = Math.max(1, canvas.clientWidth || innerWidth)
    height = Math.max(1, canvas.clientHeight || innerHeight)
    if (!textMode) sizeCanvas(width, height)
    draw()
  }

  // Banners may wrap after a rotation or a font change. Keep the picture
  // and its native controls in the same coordinate system when that happens.
  function watchBanner(banner, property) {
    function measure() {
      const size = banner.offsetHeight + 'px'
      if (stage.style.getPropertyValue(property) === size) return
      stage.style.setProperty(property, size)
      if (!stage.hidden && !textMode) resize()
    }
    measure()
    const observer = new ResizeObserver(measure)
    observer.observe(banner)
    return observer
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
  const dialogue = document.querySelector('#dialogue')
  let openVoice
  function start(value) {
    people.reset()
    people.loadPins(readTower('.pins') || '')
    player.Start(value, quiet)
    if (personal) player.EnableLibrary()
    if (pilot) openVoice = voices(player, dialogue, demo)
    player.SetFit(fit)
    if (pilot) player.EnableVoices(demo)
  }
  start(snapshot || example || '')
  if (quay && !snapshot) {
    // Let players inspect the queue and their options before time starts.
    player.Invoke('pause')
    player.Invoke('tab-1')
    tip.hidden = false
    tipObserver = watchBanner(tip, '--rush')
    tip.querySelector('button').onclick = () => {
      dismissTip()
      stage.querySelector('[data-action="pause"]')?.focus()
    }
  }
  document.querySelector('#chat-help').hidden = !pilot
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
    if (openHouse) {
      banner.firstChild.textContent = 'Open house · Not saved '
      player.Invoke('pause')
      player.Invoke(rushVisit ? 'tab-1' : 'tab-4')
    } else {
      for (const id of ['lobby', 'build-2', 'build-5', 'tab-2', 'talk']) player.Invoke(id)
    }
    watchBanner(banner, '--demo')
  }
  // Keep the original key untouched when upgrading older saves.
  if (snapshot && !player.InspectTower(snapshot)) {
    store(storageKey + '.recovery', snapshot)
    warn('This save couldn’t be opened. Your original tower has been kept.')
  } else if (personal && snapshot && !load(storageKey)) save()

  function loadGame(key, candidate, written = candidate) {
    storageKey = key
    snapshot = written
    conflict = welcome = false
    start(candidate)
    resetTransfer?.()
    lastFrame = 0
    draw()
    return true
  }
  // A file can replace local progress only after confirmation and a per-tower backup.
  const resetTransfer = !demo ? transfer(player, () => readTower('.previous'), candidate => {
    if (conflict || readTower() !== snapshot) return false
    const before = player.Save()
    if (!store(storageKey + '.previous', before) || !store(storageKey, candidate)) return false
    // Imported neighbours may reuse the same numeric IDs as another tower.
    store(storageKey + '.pins', '')
    return loadGame(storageKey, candidate)
  }) : null

  const manage = personal && towers(player, {
    key: () => storageKey, read: readSlot, save,
    refresh() { lastFrame = 0; draw() },
    resume(key) {
      if (!save()) return false
      const candidate = readSlot(key)
      if (!candidate || !player.InspectTower(candidate) || !store(current, key)) return false
      return loadGame(key, candidate)
    },
    create(candidate, first) {
      if (!first && !save()) return false
      const key = first && readSlot(primary) === null ? primary : primary + '.' + crypto.randomUUID()
      if (readSlot(key) !== null) return false
      if (!store(key, candidate)) {
        // With storage disabled the first game is still playable until close.
        if (!first) return false
        return loadGame(key, candidate, null)
      }
      if (!store(current, key)) {
        if (!first) {
          try { localStorage.removeItem(key) } catch { /* the new plot remains in the list */ }
          return false
        }
      }
      return loadGame(key, candidate)
    }
  })
  shortcuts.checked = load(keysKey) !== 'off'
  shortcuts.addEventListener('change', () => store(keysKey, shortcuts.checked ? 'on' : 'off'))
  document.querySelector('#cover').hidden = true
  stage.hidden = false
  changeMode(textMode)
  resize()
  if (rushVisit) dispatch.journeys(2)
  if (demo && !openHouse) openVoice()
  if (welcome) manage('welcome')

  stage.addEventListener('click', event => {
    const button = event.target.closest('button')
    if (!button || button.closest('#transfer')) return
    const { action, room } = button.dataset
    if (!action && !room) return
    if (manage && (action === 'towers' || action === 'new-tower')) {
      manage(action === 'new-tower' ? 'new' : '')
      return
    }
    if (action === 'tab-2' && people.browsing()) { people.show('neighbours'); return }
    if (action?.startsWith('place-')) { people.openPlace(Number(action.slice(6))); return }
    if (action === 'room-people') { people.forRoom(JSON.parse(player.Describe()).room); return }
    if (action === 'voice' && pilot) { openVoice(true); return }
    if (action === 'access') {
      textMode = !textMode
      changeMode(textMode)
      store(viewKey, textMode ? 'text' : 'picture')
      resize()
      return
    }
    if (action === 'confirm') {
      people.loadPins('')
      store(storageKey + '.pins', '')
    }
    player.Invoke(action || room)
    draw()
    if (action === 'tab-stats') overviewButton.focus({ preventScroll: true })
    if (room) focusActions()
  })

  addEventListener('keydown', event => {
    if (document.querySelector('dialog[open]')) return
    if (event.ctrlKey || event.metaKey || event.altKey || event.shiftKey && event.key !== '+') return
    if (event.target.matches('input, summary, select') || event.defaultPrevented) return
    const key = event.key
    if (!shortcuts.checked && key !== 'Escape') return
    if (people.browsing()) {
      if (key === '3' || key === 'Escape') {
        event.preventDefault()
        people.show('neighbours', true)
        return
      }
      if (key === 'ArrowLeft' || key === 'ArrowRight') return
    }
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
      people.follow()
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
    const file = await fetch(quay ? './morning.json' : rushVisit ? './rush.json' : './open-house.json')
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
