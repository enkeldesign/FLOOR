const byId = id => document.getElementById(id)
const write = (node, text) => { if (node.textContent !== text) node.textContent = text }
const node = (tag, style = '', text = '') => {
  const el = document.createElement(tag)
  el.className = style
  el.textContent = text
  return el
}
const svg = tag => document.createElementNS('http://www.w3.org/2000/svg', tag)
const amount = new Intl.NumberFormat('en-GB')
const kr = value => amount.format(value) + ' kr'
const balance = value => (value > 0 ? '+' : '') + kr(value)
const plural = (n, item) => n + ' ' + item + (n === 1 ? '' : 's')

export function moodBadge() {
  const badge = node('span', 'mood')
  const face = svg('svg')
  face.setAttribute('aria-hidden', 'true')
  face.setAttribute('viewBox', '0 0 20 20')
  face.setAttribute('fill', 'none')
  face.setAttribute('stroke', 'currentColor')
  face.setAttribute('stroke-width', '1.8')
  face.setAttribute('stroke-linecap', 'round')
  const path = svg('path')
  path.setAttribute('d', 'M10 1.5a8.5 8.5 0 1 1 0 17a8.5 8.5 0 1 1 0 -17M7 7.5v.7M13 7.5v.7')
  face.append(path, svg('path'))
  badge.append(face, node('span'))
  badge.lastChild.setAttribute('aria-hidden', 'true')
  badge.setAttribute('role', 'img')
  return badge
}

export function mood(badge, value) {
  const tone = value < 60 ? 'low' : value < 75 ? 'steady' : 'happy'
  if (badge.dataset.tone !== tone) {
    badge.dataset.tone = tone
    badge.firstChild.lastChild.setAttribute('d', tone === 'low' ? 'M7 14Q10 10 13 14' :
      tone === 'steady' ? 'M7 12.5h6' : 'M6.5 11.5Q10 16 13.5 11.5')
  }
  write(badge.lastChild, value + '%')
  const label = 'Happiness ' + value + '%'
  if (badge.getAttribute('aria-label') !== label) badge.setAttribute('aria-label', label)
}

function emblem(a) {
  const icon = svg('svg'), path = svg('path')
  icon.setAttribute('viewBox', '-2 -2 24 24')
  icon.setAttribute('class', 'sign')
  icon.setAttribute('aria-hidden', 'true')
  icon.style.background = a.colour
  let strokes = ''
  for (let i = 0; i < a.lines.length; i += 4) {
    const [x, y, endX, endY] = a.lines.slice(i, i + 4)
    strokes += 'M' + x + ' ' + y + 'L' + endX + ' ' + endY
  }
  path.setAttribute('d', strokes)
  path.setAttribute('stroke', '#fff9e9')
  path.setAttribute('stroke-width', '1.85')
  path.setAttribute('stroke-linecap', 'round')
  icon.append(path)
  return icon
}

function readings(list, entries) {
  entries.forEach(([title, value], i) => {
    if (!list.children[i * 2]) list.append(node('dt'), node('dd'))
    write(list.children[i * 2], title)
    write(list.children[i * 2 + 1], String(value))
  })
  while (list.children.length > entries.length * 2) list.lastChild.remove()
}

function headline(a) {
  const n = a.visits
  if (a.kind === 'Library') return plural(n, 'visit') + ' · ' + kr(a.sales) + ' today'
  if (a.kind === 'Winter garden') return plural(n, 'visit') + ' today'
  if (a.kind === 'Hotel') return a.ready ? n + '/' + a.beds + ' check-ins · ' + kr(a.sales) : 'Awaiting housekeeping'
  if (!a.staff) return 'Hiring · No staff'
  if (a.kind === 'Office') return a.staff + '/' + a.addresses.length * 8 + ' desks · ' + a.happiness + '% happy'
  return plural(n, a.kind === 'Café' ? 'order' : 'sale') + ' · ' + kr(a.sales) + ' today'
}

export function places({ portrait, normal, address, openPerson, openRoom, openPlace, meeting }) {
  const list = byId('businesses'), field = byId('find-place'), links = byId('workplaces')
  const rows = new Map()
  let selected = 0, lastLinks = ''

  function reset() {
    field.value = ''
    rows.clear()
    list.replaceChildren()
    links.replaceChildren()
    selected = 0
    lastLinks = ''
  }

  function expand(sign) {
    for (const [id, {button, card}] of rows) {
      const open = id === sign
      if (card.hidden === open) {
        card.hidden = !open
        button.setAttribute('aria-expanded', String(open))
      }
    }
    selected = sign
  }

  function filter() {
    const query = normal(field.value)
    const floor = query.match(/^(?:floor *)?(\d+)$/)
    let count = 0
    for (const row of rows.values()) {
      row.li.hidden = floor ? row.floor !== Number(floor[1]) : !row.terms.includes(query)
      if (!row.li.hidden) count++
    }
    if (rows.get(selected)?.li.hidden) expand(0)
    write(byId('place-count'), plural(count, 'place'))
    byId('no-places').hidden = !!count
    if (!count) write(byId('no-places'), rows.size ? 'Try another name or floor.' :
      'Build an office, shop, café or shared space to see who runs it.')
  }
  field.oninput = filter

  function create(a) {
    const li = node('li'), button = node('button', 'place-row')
    button.type = 'button'
    button.dataset.place = a.sign
    const label = node('span'), location = node('span'), performance = node('span', 'performance')
    const card = node('div', 'place-card'), lead = node('button', 'place-lead')
    card.hidden = true
    card.id = 'place-' + a.sign
    button.setAttribute('aria-expanded', 'false')
    button.setAttribute('aria-controls', card.id)
    button.onclick = () => {
      expand(selected === a.sign ? 0 : a.sign)
      button.scrollIntoView({ block: selected ? 'start' : 'nearest' })
    }
    const floor = Math.floor(a.addresses[0] / 2)
    location.textContent = a.kind + ' · ' + (a.addresses.length === 2 ?
      'Floor ' + floor + ' · Both wings' : address(a.addresses[0]))
    label.append(node('strong', '', a.name), location, performance)
    button.append(emblem(a), label)
    const quote = node('p', 'quote'), figures = node('dl'), doors = node('div', 'pair')
    lead.type = 'button'
    for (const id of a.addresses) {
      const door = node('button', '', address(id))
      door.type = 'button'
      door.onclick = () => openRoom(id)
      doors.append(door)
    }
    const proposal = node('button', 'proposal')
    proposal.type = 'button'
    proposal.onclick = meeting
    const outlook = node('p')
    outlook.hidden = a.kind !== 'Hotel'
    card.append(lead, quote, proposal, figures, outlook, doors)
    li.append(button, card)
    list.append(li)
    const row = { li, button, card, lead, quote, proposal, figures, outlook, performance, floor, location }
    rows.set(a.sign, row)
    return row
  }

  function render(t) {
    for (const a of t.places) {
      const row = rows.get(a.sign) || create(a)
      const person = t.people.find(p => p.id === a.lead)
      const title = person ? a.role + ' · ' + person.name : ''
      row.terms = normal([a.name, row.location.textContent, title].join(' '))
      write(row.performance, headline(a) + (a.proposal ? ' · Proposal' : ''))
      row.proposal.hidden = !a.proposal
      if (a.proposal) write(row.proposal, 'Review proposal · ' + a.proposal)
      if (row.speaker !== a.lead) {
        row.speaker = a.lead
        row.lead.hidden = row.quote.hidden = !person
        if (person) {
          const face = node('span', 'portrait')
          face.setAttribute('aria-hidden', 'true')
          portrait(face, person.id, person.name)
          row.lead.replaceChildren(face, node('span', '', title))
          row.lead.onclick = () => openPerson(person.id)
        }
      }
      write(row.quote, a.line ? '“' + a.line + '”' : '')
      const items = []
      if (a.staff) items.push(['At work now', a.present + ' of ' + a.staff])
      if (a.kind === 'Office') items.push(['Free desks', a.addresses.length * 8 - a.staff])
      if (a.kind === 'Café' || a.kind === 'Shop') items.push(['Counter', a.present ? 'Open' : 'Closed'])
      if (a.kind === 'Hotel') items.push(['Check-ins here', a.visits + ' of ' + a.beds])
      items.push(['Tower income today', kr(a.income)], ['Daily upkeep', kr(a.costs)],
        ['Net today', balance(a.income - a.costs)])
      if (t.day > 1) items.push(['Income yesterday', kr(a.yesterday)])
      if (a.kind === 'Hotel') {
        const m = t.hotelMarket
        items.push(['All hotels', m.stays + ' of ' + m.capacity + ' beds taken'],
          ['Tonight · ' + m.event, plural(m.guests, 'guest') + ' expected'],
          ['Tomorrow · ' + m.nextEvent, plural(m.tomorrow, 'guest') + ' expected'])
        if (m.readyBeds < m.capacity) items.push(['Waiting for linen', plural(m.capacity - m.readyBeds, 'bed')])
        const ferry = t.lastFerryGone ? 'The last ferry has left. Guests have until 22:00 to check in.' :
          'Guests arrive at 16:00, 18:00 and 20:00. They share the hotels with clean beds.'
        write(row.outlook, ferry + ' The forecast includes ' + plural(m.bonus, 'extra guest') +
          ' for the tower. An office, a café paired with a shop, and a library or winter garden each attract one.')
      }
      readings(row.figures, items)
    }
    filter()
  }

  function work(t, person) {
    const places = t.places.filter(a => a.addresses.includes(person.workId) || a.lead === person.id)
    const key = person.id + '-' + places.map(a => a.sign + (a.lead === person.id ? 'L' : '')).join('-')
    if (key === lastLinks) return
    lastLinks = key
    links.replaceChildren(...places.map(a => {
      const button = node('button')
      button.type = 'button'
      const label = a.lead === person.id ? a.role : 'Works at'
      button.append(emblem(a), node('span', '', label + ' · ' + a.name))
      button.onclick = () => openPlace(a.sign)
      return button
    }))
  }
  function focus(sign) {
    field.value = ''
    filter()
    expand(sign)
    const row = rows.get(sign)
    if (!row) return
    row.button.focus({ preventScroll: true })
    row.button.scrollIntoView({ block: 'start' })
  }
  return { render, reset, work, focus }
}

const mean = people => people.length ? Math.round(people.reduce((sum, p) => sum + p.happiness, 0) / people.length) : null

export function overview(t) {
  const all = t.people
  const residents = all.filter(p => p.homeId)
  const visitors = all.filter(p => p.visitId)
  const commuters = all.filter(p => !p.homeId && !p.visitId)
  const staff = all.filter(p => p.workId > 0)
  const average = mean(all)
  write(byId('overview-name'), t.name)
  write(byId('overview-day'), 'Day ' + t.day + ' · ' + t.time + ' · ' + plural(t.stars, 'star'))
  write(byId('average'), average === null ? '—' : average + '%')
  write(byId('sample'), average === null ? 'Happiness appears when the first neighbours arrive.' :
    all.length === 1 ? 'Based on one person.' : 'Across all ' + all.length + ' people on the list, including visitors.')
  const unhappy = all.filter(p => p.happiness < 60).length
  byId('check-in').hidden = !unhappy
  write(byId('check-in'), unhappy === 1 ? 'Visit one unhappy neighbour' : 'See ' + unhappy + ' unhappy neighbours')
  const moods = byId('moods')
  for (const [index, [title, group]] of [['Residents', residents], ['Commuters', commuters], ['Visitors', visitors]].entries()) {
    let line = moods.children[index]
    if (!line) {
      line = node('div')
      const track = node('span', 'track')
      track.setAttribute('aria-hidden', 'true')
      track.append(node('span'))
      line.append(node('span'), track, node('strong'))
      moods.append(line)
    }
    const value = mean(group)
    write(line.firstChild, title + ' (' + group.length + ')')
    line.children[1].firstChild.style.width = (value ?? 0) + '%'
    write(line.lastChild, value === null ? '—' : value + '%')
  }
  const total = kind => t.rooms.filter(room => room.kind === kind).length
  const jobs = total('Office') * 8 + total('Shop') + total('Cafe') + total('Hotel')
  const careful = all.filter(p => p.cuttingBack).length
  byId('find-budgets').hidden = !careful
  readings(byId('population'), [
    ['Above-ground floors', t.rooms.length / 2], ['Home occupancy', residents.length + ' of ' + 4 * total('Home')],
    ['Businesses & shared spaces', t.places.length], ['Jobs filled', staff.length + ' of ' + jobs],
    ['Looking for work', residents.filter(p => p.workId === -2).length],
    ['Cutting back', careful]
  ])
  readings(byId('travel'), [
    ['Lift queue now', t.waiting], ['Lift boardings', t.trips], ['Average wait', t.trips ? t.meanWait + ' min' : '—'],
    ['Longest wait', t.maxWait + ' min']
  ])
  const money = [['Cash', kr(t.cash)], ['Income', kr(t.income)], ['Expenses', kr(t.expenses)],
    ['Net today', balance(t.income - t.expenses)]]
  const m = t.hotelMarket
  if (m.capacity) money.push(['Hotel check-ins', m.stays + ' of ' + m.capacity],
    ['Tomorrow · ' + m.nextEvent, plural(m.tomorrow, 'guest') + ' expected'])
  if (t.day > 1) money.push(['Net yesterday', balance(t.net)])
  readings(byId('takings'), money)
}
