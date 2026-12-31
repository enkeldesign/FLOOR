export const primary = 'floor-stories.tower.v11'
export const current = 'floor-stories.current.v11'
export const upgraded = key => key?.replace(/^floor-stories\.tower\.v(?:[6789]|10)(?=\.|$)/, primary)
const byId = id => document.getElementById(id)

// Each tower is its own complete checkpoint. There is no separate index to
// reconcile after a partial write, an older client or a second tab.
export function slots() {
  try {
    return [...new Set([primary, ...Object.keys(localStorage)
      .filter(key => /^floor-stories\.tower\.v(?:[6789]|10|11)\.[a-f0-9-]{36}$/.test(key)).map(upgraded)])]
  } catch { return [primary] }
}

export function towers(player, storage) {
  const panel = byId('towers'), library = byId('library'), form = byId('create-tower')
  const field = byId('tower-name'), title = byId('towers-title'), back = byId('tower-back')
  const message = byId('save-message')
  const details = t => 'Day ' + t.day + ' · ' + (t.floors === 0 ? 'Empty plot' :
    t.floors + (t.floors === 1 ? ' floor' : ' floors') + ' · ' + t.people + (t.people === 1 ? ' person' : ' people'))
  const inspect = save => JSON.parse(player.InspectTower(save || '') || 'null')
  const fail = () => { message.textContent = 'Couldn’t save. Check the space on this device and whether this tower is open in another tab.' }
  let mode

  function edit(next) {
    mode = next
    const first = mode === 'welcome', rename = mode === 'rename'
    title.textContent = first ? 'Name your tower' : rename ? 'Rename tower' : 'New tower'
    message.textContent = ''
    form.hidden = false
    library.hidden = true
    field.value = rename || first ? player.TowerName() : ''
    field.placeholder = 'e.g. Strandgården'
    byId('name-hint').textContent = first ? 'Come back to this browser to keep building.' :
      rename ? 'You can change the name again at any time.' : 'Your current tower will stay in My towers on this device.'
    byId('build-tower').textContent = rename ? 'Save name' : first ? 'Start building' : 'Save and start'
    back.hidden = first
    back.textContent = 'Cancel'
    if (!panel.open) panel.showModal()
    field.focus()
    field.select()
  }

  function show() {
    mode = 'list'
    title.textContent = 'My towers'
    message.textContent = ''
    library.hidden = false
    form.hidden = true
    back.hidden = false
    back.textContent = 'Back to game'
    const t = inspect(player.Save())
    byId('current-name').textContent = t.name
    byId('current-details').textContent = details(t)
    const list = byId('saved-towers')
    list.replaceChildren()
    for (const key of slots()) {
      if (key === storage.key()) continue
      const info = inspect(storage.read(key))
      if (!info) continue
      const item = document.createElement('li')
      const button = document.createElement('button')
      const label = document.createElement('strong')
      const progress = document.createElement('span')
      label.textContent = info.name
      progress.textContent = details(info)
      button.append(label, progress)
      button.onclick = () => {
        if (storage.resume(key)) panel.close()
        else fail()
      }
      item.append(button)
      list.append(item)
    }
    if (!panel.open) panel.showModal()
    byId('save-now').focus()
  }

  byId('save-now').onclick = () => {
    if (storage.save()) message.textContent = 'Saved on this device.'
    else fail()
  }
  byId('rename').onclick = () => edit('rename')
  byId('another').onclick = () => edit('new')

  form.onsubmit = event => {
    event.preventDefault()
    const name = field.value.trim().normalize('NFC')
    const candidate = player.NewSave(name)
    if (!candidate) {
      message.textContent = 'Use up to 24 characters, with at least one letter or number.'
      field.focus()
      return
    }
    if (slots().some(key => !(mode === 'rename' && key === storage.key()) &&
      inspect(storage.read(key))?.name.toLowerCase() === name.toLowerCase())) {
      message.textContent = 'You already have a tower with this name. Try another.'
      field.focus()
      return
    }
    if (mode === 'rename') {
      const was = player.TowerName()
      player.Rename(name)
      if (!storage.save()) {
        player.Rename(was)
        fail()
        return
      }
    } else if (!storage.create(candidate, mode === 'welcome')) {
      fail()
      return
    }
    panel.close()
  }
  back.onclick = () => panel.close()
  panel.oncancel = event => { if (mode === 'welcome') event.preventDefault() }
  panel.onclose = () => {
    player.Reading(false)
    storage.refresh()
    const id = mode === 'new' || mode === 'welcome' ? 'lobby' : 'towers'
    document.querySelector('[data-action="' + id + '"]')?.focus()
  }
  return mode => {
    player.Reading(true)
    if (mode) edit(mode)
    else show()
  }
}
