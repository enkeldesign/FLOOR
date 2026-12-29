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

export function directory(player, draw) {
  const pane = byId('directory'), list = byId('residents'), profile = byId('profile')
  const field = byId('find-person')
  let selected = 0, pending = false, previous = -1
  const rows = new Map()

  function reset() {
    if (!rows.size) { pending = false; return }
    selected = 0
    pending = false
    previous = -1
    field.value = ''
    profile.hidden = true
    pane.append(profile)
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
    details.textContent = p.role + ' · Floor ' + p.floor
    label.append(name, details)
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
    const row = { li, button, floor: p.floor, terms: normal(p.name + ' ' + details.textContent) }
    rows.set(p.id, row)
    return row
  }

  function filter() {
    const query = normal(field.value)
    const floor = query.match(/^(?:floor *)?(\d+)$/)
    let count = 0
    for (const row of rows.values()) {
      row.li.hidden = floor ? row.floor !== Number(floor[1]) : !row.terms.includes(query)
      if (!row.li.hidden) count++
    }
    write(byId('matches'), count + (count === 1 ? ' person' : ' people'))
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

  function render(t) {
    const follow = previous > 0 && t.person !== previous
    previous = t.person
    if (follow || pending || t.conversation || t.memory) selected = t.person
    if ((follow || pending) && rows.get(selected)?.li.hidden) field.value = ''
    if (!t.people.some(p => p.id === selected)) selected = 0
    for (const p of t.people) {
      const row = rows.get(p.id) || createRow(p)
      const open = selected === p.id
      if (row.button.getAttribute('aria-expanded') !== String(open)) {
        row.button.setAttribute('aria-expanded', String(open))
        if (open) row.button.setAttribute('aria-controls', 'profile')
        else row.button.removeAttribute('aria-controls')
      }
      if (!open) continue
      if (profile.parentNode !== row.li) row.li.append(profile)
      const friend = t.people.find(other => other.id === p.friendId)
      write(byId('activity'), p.activity + ' · ' + (p.wing ? 'Right' : 'Left') + ' wing')
      write(byId('wellbeing'), p.happiness + '% happy · ' + p.savings + ' kr saved')
      write(byId('friend'), friend ? 'Friends with ' + friend.name + ' since day ' + p.metDay + '.' : '')
      write(byId('selection'), t.conversation || t.memory || p.story)
      profile.classList.toggle('speaking', !!t.conversation)
    }
    profile.hidden = !selected
    filter()
    if (selected && (pending || follow)) {
      const { button, li } = rows.get(selected)
      if (follow) button.focus({ preventScroll: true })
      li.scrollIntoView({ block: 'nearest' })
      if (button.getBoundingClientRect().top < field.getBoundingClientRect().bottom) {
        li.scrollIntoView({ block: 'start' })
      }
    }
    pending = false
  }
  return { render, reset, follow: () => { pending = true } }
}
