import { places, mood, moodBadge } from './places.js'

const byId = id => document.getElementById(id)
const write = (node, text) => { if (node.textContent !== text) node.textContent = text }
const normal = text => text.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').trim()

// Cast the characters in Neighbours.cs. Tiles run left to right from zero
// in portraits.webp. The first 64 arrivals use every illustration once.
const cast = [
  {
    names: ['Alva', 'Inez', 'Asha', 'Liv', 'Noor', 'Linn', 'Saga', 'Hana', 'Selma', 'Rosa', 'Tuva'],
    tiles: [0, 3, 5, 6, 10, 12, 8, 14, 17, 19, 20,
            24, 28, 26, 44, 33, 35, 37, 39, 40, 42, 50,
            48, 52, 53, 55, 57, 59, 61, 63]
  },
  {
    names: ['Jamal', 'Sven', 'Malte', 'Ebbe', 'Yusuf', 'Oskar', 'Tage', 'Eli', 'Amin', 'Nils'],
    tiles: [1, 4, 11, 9, 13, 15, 16, 21, 18, 23,
            25, 29, 32, 34, 36, 38, 51, 43, 45, 47,
            49, 54, 56, 58, 60, 31]
  },
  {
    names: ['Lo', 'Kim', 'Sam'],
    tiles: [2, 7, 27, 41, 30, 62, 22, 46]
  }
]
const castSize = cast.reduce((size, group) => size + group.names.length, 0)

// Use the original arrival ID even after someone moves out or the list is
// filtered. A repeated first name gets a different face on the next pass.
export function portrait(node, id, name) {
  const first = name.split(' ')[0]
  const group = cast.find(entry => entry.names.includes(first))
  const pass = Math.floor((id - 1) / castSize)
  const index = group ? pass * group.names.length + group.names.indexOf(first) : id - 1
  const count = group?.tiles.length ?? 64
  const tile = group ? group.tiles[index % count] : index % count
  node.style.backgroundPosition = (tile % 8) * 100 / 7 + '% ' + Math.floor(tile / 8) * 100 / 7 + '%'
  node.classList.toggle('reverse', Math.floor(index / count) % 2 === 1)
}

export function directory(player, draw, savePins) {
  const pane = byId('directory'), list = byId('residents'), profile = byId('profile')
  const field = byId('find-person')
  const scope = byId('whole-tower'), past = byId('past')
  let selected = 0, pending = false, previous = -1, room = 0, history = ''
  const rows = new Map()
  const circle = byId('circle'), invite = byId('make-introduction'), relations = byId('relations')
  let owner = 0, mode = 'neighbours', active = false
  const neighbours = byId('neighbours')
  const tabs = [...byId('directory-nav').children]
  const businesses = places({ portrait, normal, address, openPerson, openRoom, openPlace, meeting })
  for (const button of tabs) button.onclick = () => show(button.getAttribute('aria-controls'))

  function section(next) {
    mode = next
    for (const button of tabs) {
      const id = button.getAttribute('aria-controls')
      button.setAttribute('aria-pressed', String(next === id))
      byId(id).hidden = next !== id
    }
    pane.scrollTop = 0
  }

  function show(next, focus = false) {
    // Switching lists ends any conversation and releases its pause.
    player.Invoke('tab-2')
    section(next)
    pending = false
    draw()
    if (focus) byId('directory-nav').querySelector('[aria-pressed=true]').focus()
  }

  function findNeighbours(query) {
    room = 0
    scope.hidden = true
    field.value = query
    show('neighbours')
    const first = list.querySelector('li:not([hidden]) .resident')
    if (first) first.focus()
    else field.focus()
  }
  byId('check-in').onclick = () => findNeighbours('unhappy')
  byId('find-budgets').onclick = () => findNeighbours('cutting back')

  const pinned = byId('pinned'), pin = byId('pin-person')
  const pins = new Set()
  function loadPins(ids) {
    pinned.replaceChildren()
    pinned.hidden = true
    pins.clear()
    for (const id of ids.split(',').map(Number)) if (Number.isSafeInteger(id) && id > 0) pins.add(id)
  }
  function saveFollowing() {
    savePins([...pins].join(','))
  }
  pin.onclick = () => {
    if (!subject) return
    if (pins.has(subject.id)) pins.delete(subject.id)
    else pins.add(subject.id)
    saveFollowing()
    draw()
    pin.focus()
  }
  function shortcuts(roster) {
    if (!pins.size && !pinned.childElementCount) return
    const buttons = new Map([...pinned.children].map(node => [Number(node.dataset.pin), node]))
    let departed = false
    for (const id of pins) {
      const person = roster.find(p => p.id === id)
      if (!person) {
        pins.delete(id)
        departed = true
        continue
      }
      if (buttons.delete(id)) continue
      const button = document.createElement('button'), face = document.createElement('span')
      button.type = 'button'
      button.dataset.pin = id
      face.className = 'portrait'
      face.setAttribute('aria-hidden', 'true')
      portrait(face, id, person.name)
      button.append(face, document.createTextNode(person.name))
      button.onclick = () => openPerson(id)
      pinned.append(button)
    }
    for (const button of buttons.values()) button.remove()
    pinned.hidden = !pins.size
    if (departed) saveFollowing()
  }

  function meeting() {
    player.Invoke('meeting')
    draw()
    byId('actions').querySelector('[data-action^="case-"]')?.focus()
  }

  function openRoom(id) {
    player.Invoke('room-' + id)
    draw()
    const actions = byId('actions')
    actions.querySelector('[data-action^="place-"]')?.focus()
  }

  function openPlace(sign) {
    show('places')
    businesses.focus(sign)
  }

  function openPerson(id) {
    section('neighbours')
    room = 0
    scope.hidden = true
    field.value = ''
    player.Invoke('person-' + id)
    pending = true
    draw()
    rows.get(id)?.button.focus({ preventScroll: true })
  }

  function reset() {
    if (!active) { pending = false; return }
    active = false
    section('neighbours')
    businesses.reset()
    room = 0
    history = ''
    past.hidden = scope.hidden = true
    past.open = false
    byId('former').replaceChildren()
    owner = 0
    selected = 0
    pending = false
    previous = -1
    field.value = ''
    profile.hidden = true
    neighbours.append(profile)
    list.replaceChildren()
    rows.clear()
    pane.scrollTop = 0
  }

  function createRow(p) {
    const li = document.createElement('li')
    const button = document.createElement('button')
    button.type = 'button'
    button.className = 'resident'
    button.dataset.person = p.id
    button.setAttribute('aria-expanded', 'false')
    const face = document.createElement('span')
    face.className = 'portrait'
    face.setAttribute('aria-hidden', 'true')
    portrait(face, p.id, p.name)
    const label = document.createElement('span')
    const name = document.createElement('strong')
    const details = document.createElement('span')
    name.textContent = p.name
    const title = document.createElement('span'), badge = moodBadge()
    title.className = 'identity'
    title.append(name, badge)
    label.append(title, details)
    button.append(face, label)
    button.onclick = () => {
      player.Invoke('person-' + p.id)
      selected = selected === p.id ? 0 : p.id
      previous = p.id
      pending = !!selected
      draw()
      button.focus({ preventScroll: true })
      if (!selected) button.scrollIntoView({ block: 'nearest' })
    }
    li.append(button)
    list.append(li)
    const row = { li, button, details, badge }
    rows.set(p.id, row)
    return row
  }

  function filter() {
    const query = normal(field.value)
    const floor = query.match(/^(?:floor *)?(\d+)$/)
    let count = 0
    for (const row of rows.values()) {
      row.li.hidden = (room > 0 && !row.rooms.includes(room)) ||
        (floor ? !row.rooms.some(id => Math.floor(id / 2) === Number(floor[1])) : !row.terms.includes(query))
      if (!row.li.hidden) count++
    }
    write(byId('matches'), count + (count === 1 ? ' person' : ' people'))
    byId('no-people').hidden = !!count
    if (!count) write(byId('no-people'), room ? 'Nobody is based here at the moment.' :
      rows.size ? 'Try another name, job, floor or concern.' : 'No one has moved in yet.')
  }

  field.oninput = () => {
    filter()
    if (selected && rows.get(selected)?.li.hidden) {
      // Filtering a conversation away should resume time just like End chat.
      player.Invoke('person-' + selected)
      selected = 0
      draw()
    }
    pane.scrollTop = 0
  }

  function address(id) { return 'Floor ' + Math.floor(id / 2) + (id % 2 ? ' right' : ' left') }
  const home = p => p.homeId ? address(p.homeId) : 'Across the river'
  const job = p => p.workId > 0 ? address(p.workId) :
    p.workId === 0 ? 'Across the river' : p.workId === -1 ? 'At home' : 'Looking for work'

  function forRoom(id) {
    section('neighbours')
    player.Invoke('tab-2')
    field.value = ''
    selected = 0
    previous = -1
    room = id
    scope.textContent = address(id) + ' · Show everyone'
    scope.hidden = false
    draw()
    scope.focus()
  }
  scope.onclick = () => {
    room = 0
    scope.hidden = true
    field.value = ''
    filter()
    field.focus()
  }

  function departures(former) {
    const key = former.map(p => p.id).join(',')
    if (history === key) return
    history = key
    past.hidden = !former.length
    byId('former').replaceChildren(...former.map(p => {
      const row = document.createElement('li'), face = document.createElement('span')
      const name = document.createElement('strong'), memory = document.createElement('p')
      face.className = 'portrait'
      face.setAttribute('aria-hidden', 'true')
      portrait(face, p.id, p.name)
      name.textContent = p.name + ' · Left on day ' + p.day
      memory.textContent = p.memory
      row.append(face, name, p.address, memory)
      return row
    }))
  }

  const panel = byId('life'), opener = byId('life-open'), choices = byId('life-choice')
  const apply = byId('life-apply'), effect = byId('life-effect')
  let subject = null, changed = false
  opener.onclick = () => {
    const p = subject
    if (!p || p.id !== selected) return
    const info = JSON.parse(player.Life(p.id) || 'null')
    if (!info) return
    player.Reading(true)
    changed = false
    portrait(panel.querySelector('.portrait'), p.id, p.name)
    write(byId('life-name'), p.name)
    write(byId('life-wish'), '“' + info.wish + '.”')
    write(byId('life-home'), 'Home · ' + home(p))
    write(byId('life-shift'), (p.workId > 0 ? p.role + ' · ' + job(p) :
      p.workId === 0 ? 'Work across the river' : p.role) + ' · ' + info.hours)
    write(byId('life-balance'), p.savings + ' kr saved. ' + info.balance)
    byId('books').hidden = !info.settled
    byId('books').open = false
    const lines = [['Wages', info.pay], ['Rent', -info.rent], ['Essentials', -info.costs],
      ['Café & shop', -info.spent], ['Help at home', info.support], ['Change in savings', info.change]]
    byId('entries').replaceChildren(...lines.flatMap(([label, amount]) => {
      const title = document.createElement('dt'), value = document.createElement('dd')
      title.textContent = label
      value.textContent = (amount > 0 ? '+' : '') + amount + ' kr'
      return [title, value]
    }))
    write(byId('shortfall'), info.due > info.rent ? (info.due - info.rent) + ' kr of rent went unpaid.' : '')
    choices.replaceChildren(new Option(info.choices.length ? 'Choose a change' : 'No free homes yet', ''),
      ...info.choices.map(o => new Option(o.label, o.kind + '-' + o.target)))
    choices.disabled = !info.choices.length
    apply.disabled = true
    write(apply, 'Confirm')
    write(effect, !info.choices.length ? 'A free place in a flat would shorten the commute.' :
      p.workId === -2 ? 'The search for work continues each morning.' : 'Leave things as they are or help plan a change.')
    choices.onchange = () => {
      const option = info.choices[choices.selectedIndex - 1]
      apply.disabled = !option
      write(effect, option?.effect || '')
      write(apply, !option ? 'Confirm' : option.kind === 'job' ? 'Take job' :
        option.kind === 'share' ? 'Change budget' : option.target ? 'Move in' : 'Move out')
    }
    byId('life-form').onsubmit = event => {
      event.preventDefault()
      const option = info.choices[choices.selectedIndex - 1]
      if (!option) return
      const error = player.ChangeLife(p.id, option.kind, option.target)
      if (error) { write(effect, error); return }
      changed = true
      panel.close()
    }
    panel.showModal()
    panel.scrollTop = 0
  }
  byId('life-back').onclick = () => panel.close()
  panel.onclose = () => {
    player.Reading(false)
    const gone = changed && !JSON.parse(player.Describe()).people.some(p => p.id === selected)
    if (changed) {
      room = 0
      scope.hidden = true
      field.value = ''
      pending = !gone
      if (gone) { previous = -1; selected = 0 }
    }
    draw()
    if (gone) field.focus()
    else if (!opener.hidden) opener.focus()
  }

  function connections(t, p) {
    const group = t.circle
    if (owner !== p.id) {
      owner = p.id
      circle.open = false
      relations.replaceChildren()
    }
    circle.hidden = !group || t.person !== p.id || !!(t.conversation || t.memory) ||
      !(group.links.length || group.suggestion)
    if (circle.hidden) return
    const count = group.links.length
    write(circle.querySelector('summary'), count ? 'Connections (' + count + ')' : 'Meet a neighbour')
    // Keep individual controls in place while the clock advances. Only a
    // deliberate navigation moves focus. The list is not a live region.
    const known = new Map([...relations.children].map(node => [Number(node.dataset.link), node]))
    for (const link of group.links) {
      let row = known.get(link.id)
      known.delete(link.id)
      if (!row) {
        row = document.createElement('li')
        row.dataset.link = link.id
        const title = document.createElement(link.active ? 'button' : 'strong')
        if (link.active) {
          title.type = 'button'
          const face = document.createElement('span')
          face.className = 'portrait'
          face.setAttribute('aria-hidden', 'true')
          portrait(face, link.id, link.name)
          title.append(face, document.createTextNode(link.name))
          title.onclick = () => openPerson(link.id)
        } else title.textContent = link.name
        row.append(title, document.createElement('span'))
        relations.append(row)
      }
      write(row.lastElementChild, link.label + ' · ' + link.detail)
    }
    for (const row of known.values()) row.remove()
    invite.hidden = !group.suggestion
    if (group.suggestion) {
      write(invite, 'Introduce ' + p.name.split(' ')[0] + ' to ' + group.name)
      invite.onclick = () => {
        player.ConnectNeighbours(p.id, group.suggestion, t.day)
        draw()
        circle.querySelector('summary').focus()
      }
    }
  }

  function render(t) {
    active = true
    if (mode === 'places') return businesses.render(t)
    const follow = previous > 0 && t.person !== previous
    previous = t.person
    if (follow || pending || t.conversation || t.memory) selected = t.person
    if ((follow || pending) && rows.get(selected)?.li.hidden) {
      field.value = ''
      room = 0
      scope.hidden = true
    }
    const ids = new Set(t.people.map(p => p.id))
    if (!ids.has(selected)) selected = 0
    for (const [id, row] of rows) {
      if (ids.has(id)) continue
      if (row.li.contains(profile)) neighbours.append(profile)
      row.li.remove()
      rows.delete(id)
    }
    departures(t.former)
    shortcuts(t.people)
    subject = null
    const employers = new Map(), leaders = new Map()
    for (const a of t.places) {
      for (const id of a.addresses) employers.set(id, a)
      if (!a.lead) continue
      if (!leaders.has(a.lead)) leaders.set(a.lead, [])
      leaders.get(a.lead).push(a)
    }
    for (const p of t.people) {
      const row = rows.get(p.id) || createRow(p)
      row.rooms = [p.homeId, p.workId, p.visitId].filter(id => id > 0)
      const employer = employers.get(p.workId)
      const roles = (leaders.get(p.id) || []).map(a => a.role + ' · ' + a.name)
      if (employer?.lead !== p.id) roles.push(employer ? p.role + ' · ' + employer.name : p.role)
      const details = roles.join(' · ') + ' · ' + (p.visitId ? address(p.visitId) : p.homeId ?
        'Home on ' + address(p.homeId) + (p.workId > 0 ? ' · Work on ' + job(p) : '') :
        'Work on ' + job(p) + ' · Commutes in')
      mood(row.badge, p.happiness)
      const summary = [p.issue?.title, p.cuttingBack ? 'Cutting back' : '', details].filter(Boolean).join(' · ')
      write(row.details, summary)
      row.terms = normal([p.name, summary, p.role, employer?.kind, p.happiness < 60 ? 'unhappy' : ''].join(' '))
      const open = selected === p.id
      if (row.button.getAttribute('aria-expanded') !== String(open)) {
        row.button.setAttribute('aria-expanded', String(open))
        if (open) row.button.setAttribute('aria-controls', 'profile')
        else row.button.removeAttribute('aria-controls')
      }
      if (!open) continue
      if (profile.parentNode !== row.li) row.li.append(profile)
      const friend = t.people.find(other => other.id === p.friendId)
      subject = p
      pin.hidden = !!(t.conversation || t.memory)
      write(pin, (pins.has(p.id) ? 'Unpin ' : 'Pin ') + p.name.split(' ')[0])
      businesses.work(t, p)
      const mates = p.homeId ? t.people.filter(a => a.id !== p.id && a.householdId === p.householdId) : []
      const household = mates.length ? 'Shares bills with ' + mates.map(a => a.name).join(', ') + '.' :
        p.homeId ? 'Keeps a separate budget.' : 'Lives across the river.'
      const concern = byId('concern')
      concern.hidden = !p.issue
      write(concern.firstElementChild, p.issue?.title || '')
      write(concern.lastElementChild, p.issue?.evidence || '')
      write(byId('activity'), p.activity)
      write(byId('household'), p.visitId ? '' : household)
      opener.hidden = !!(p.visitId || t.conversation || t.memory)
      write(byId('wellbeing'), p.happiness + '% happy · ' + p.savings + ' kr saved' +
        (p.cuttingBack ? ' · Cutting back. ' + p.budgetReason : ''))
      const bond = t.circle?.links.find(link => link.id === p.friendId)
      write(byId('friend'), !friend ? '' : bond?.label === 'Partner' ? 'Partners with ' + friend.name + '.' :
        'Friends with ' + friend.name + (p.metDay ? ' since day ' + p.metDay : '') + '.')
      connections(t, p)
      write(byId('selection'), t.conversation || t.memory || p.story)
      profile.classList.toggle('speaking', !!t.conversation)
    }
    profile.hidden = !selected
    filter()
    if (selected && (pending || follow)) {
      const { button, li } = rows.get(selected)
      if (follow) button.focus({ preventScroll: true })
      li.scrollIntoView({ block: 'nearest' })
      if (button.getBoundingClientRect().top < byId('directory-nav').getBoundingClientRect().bottom) {
        li.scrollIntoView({ block: 'start' })
      }
    }
    pending = false
  }
  return {
    render, reset, loadPins, forRoom, openPlace, openPerson, show,
    browsing: () => active && mode !== 'neighbours',
    follow() {
      if (active && mode !== 'neighbours') section('neighbours')
      pending = true
    }
  }
}
