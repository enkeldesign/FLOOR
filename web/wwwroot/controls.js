const byId = id => document.getElementById(id)
const stage = byId('stage')
const buttons = new Map()
const currency = new Intl.NumberFormat('en-GB')
const kr = amount => currency.format(amount) + ' kr'
const isPanel = id => /^tab-[0-5]$/.test(id)

function write(node, value) {
  if (node.textContent !== value) node.textContent = value
}

function group(id) {
  if (isPanel(id)) return 'panels'
  if (id === 'access' || id === 'towers' || id === 'tab-stats') return 'mode'
  if (id === 'pause' || id === 'speed' || id === 'city') return 'clock'
  if (['up', 'down', 'fit', 'tab-cash', 'tab-lifts'].includes(id)) return 'navigation'
  return 'actions'
}

let targets = []
export function controls(json) {
  targets = JSON.parse(json)
  const ids = new Set(targets.map(t => t.id))
  const lostFocus = document.activeElement?.dataset.action
  const listing = ids.has('talk') || ids.has('talk-back') || ids.has('former')
  stage.classList.toggle('directory', listing)
  const tower = ids.has('tower-summary') || (ids.has('prev') && targets.some(t => t.id === 'tab-4' && t.selected))
  const lifts = ids.has('express')
  const container = listing ? 'directory' : tower ? 'tower-pages' : lifts ? 'traffic' : ''
  for (const id of ['directory', 'tower-pages', 'traffic']) {
    const pane = byId(id)
    pane.hidden = id !== container
    if (pane.hidden) continue
    const first = targets.find(t => t.id === 'tab-0')
    const last = targets.find(t => t.id === 'tab-5')
    pane.style.left = first.x + 'px'
    pane.style.top = first.y + first.h + 'px'
    pane.style.width = last.x + last.w - first.x + 'px'
  }
  if (tower) {
    for (const button of byId('tower-nav').children) {
      const page = byId(button.getAttribute('aria-controls'))
      const active = (page.id === 'overview') === ids.has('tower-summary')
      page.hidden = !active
      if (button.getAttribute('aria-pressed') !== String(active)) {
        button.setAttribute('aria-pressed', String(active))
        byId('tower-pages').scrollTop = 0
      }
    }
  }
  const actions = byId('actions'), selection = byId('selection')
  const parent = listing ? byId('profile') : tower ? byId('tower-desk') : lifts ? byId('equipment') : stage
  if (actions.parentNode !== parent) {
    if (parent === stage) byId('tower-pages').before(selection, actions)
    else parent.append(selection, actions)
    if (listing) parent.append(byId('circle'))
    if (container) byId(container).scrollTop = 0
  }
  selection.hidden = lifts
  for (const [id, button] of buttons) {
    if (!ids.has(id)) {
      button.remove()
      buttons.delete(id)
    }
  }

  for (const target of targets) {
    const { id, label, selected } = target
    if (id === 'former' || id === 'tower-summary') continue
    let button = buttons.get(id)
    if (!button) {
      button = document.createElement('button')
      button.type = 'button'
      button.dataset.action = id
      buttons.set(id, button)
      byId(group(id)).append(button)
    }
    if (id === 'tab-4' && !button.hasAttribute('aria-describedby')) button.setAttribute('aria-describedby', 'case-alert')
    const inText = stage.classList.contains('text')
    let name = label
    if (inText && id === 'access') name = 'Show picture view'
    if (inText && id.startsWith('build-')) name = label.split('. Floor ')[0]
    write(button, name)
    if (isPanel(id) && button.getAttribute('aria-pressed') !== String(selected)) {
      button.setAttribute('aria-pressed', String(selected))
    }
    for (const key of ['x', 'y', 'w', 'h']) {
      const px = target[key] + 'px'
      if (button.style.getPropertyValue('--' + key) !== px) button.style.setProperty('--' + key, px)
    }
  }

  // Never strand a keyboard user on the document body when a construction card disappears.
  if (lostFocus && !ids.has(lostFocus)) {
    const talkTarget = lostFocus === 'talk' ? buttons.get('talk-back') :
      lostFocus === 'connections' || lostFocus.startsWith('introduce-') ? buttons.get('talk-back') :
      lostFocus === 'talk-back' || lostFocus.startsWith('visit-') ? (buttons.get('talk') || buttons.get('connections')) : null
    const planTarget = lostFocus.startsWith('plan-') || lostFocus.startsWith('unlock-') ? buttons.get('plans-back') :
      lostFocus === 'plans-back' ? buttons.get('plan-0') : null
    const replacement = talkTarget || planTarget || buttons.get('post-back') || buttons.get('build-menu') || buttons.get('cancel') || buttons.get('back') || buttons.get('lobby') ||
      buttons.get('build-2') ||
      byId('actions').querySelector('button') || byId('panels').querySelector('[aria-pressed=true]')
    if (!replacement?.closest('[hidden]')) replacement?.focus()
    else byId('panels').querySelector('[aria-pressed=true]')?.focus()
  }
}

export function changeMode(useText) {
  stage.classList.toggle('text', useText)
  controls(JSON.stringify(targets))
  buttons.get('access')?.focus()
}

export function announce(message) {
  write(byId('feedback'), message)
}

// Retain each native button while the clock advances. Replacing a whole room
// list on every refresh loses focus on both keyboards and screen readers.
function renderList(id, entries, empty, render) {
  const list = byId(id)
  if (entries.length === 0) {
    const li = list.firstElementChild || document.createElement('li')
    if (li.textContent !== empty) {
      li.textContent = empty
      list.replaceChildren(li)
    }
    return
  }
  entries.forEach((entry, index) => {
    const li = list.children[index] || document.createElement('li')
    render(li, entry)
    if (!li.parentNode) list.append(li)
  })
  while (list.childElementCount > entries.length) list.lastElementChild.remove()
}

// Match the four sets of furniture in Interiors.cs. Keep the labels short
// when moving between buttons, with the description in the room details.
const furnishings = {
  Home: ['A green sofa by a bookcase.', 'A record player and a rust-red sofa.',
    'A fruit bowl on the dining table.', 'A cat asleep beside a mustard sofa.'],
  Office: ['Three desks in a row.', 'Plans pinned to a blue board.',
    'A shared table by the windows.', 'A board covered in colourful notes.'],
  Shop: ['Full shelves under a red awning.', 'Potted flowers under a green awning.',
    'Wrapped gifts under a berry-red awning.', 'Rows of bottles under a blue awning.'],
  Cafe: ['Two little tables by a wooden counter.', 'A red sofa and a green counter.',
    'A green booth and a terracotta counter.', 'Plum chairs under pendant lights.']
}
function roomDetails(room) {
  const furniture = furnishings[room.kind]?.[room.style]
  return furniture ? room.details + ' ' + furniture : room.details
}

function roomRow(li, room) {
  if (!li.firstElementChild) li.replaceChildren(document.createElement('button'), document.createElement('p'))
  const button = li.firstElementChild
  button.dataset.room = room.id
  write(button, room.name)
  write(li.lastElementChild, roomDetails(room))
}

function biography(person) {
  return person.name + '. ' + person.role + ' on floor ' + person.floor + '. ' +
    person.activity + '. Happiness ' + person.happiness + '%. Savings ' + kr(person.savings) + '. ' + person.story
}

export function describe(t) {
  write(byId('numbers'), 'Day ' + t.day + ' · ' + t.time + (t.paused ? ' · paused' : '') +
    ' · ' + kr(t.cash) + ' · ' + t.stars + ' out of 5 stars')
  write(byId('hint'), t.hint)
  write(byId('case-alert'), t.alert)
  const lifts = t.lifts ? t.lifts + (t.lifts > 1 ? ' lifts' : ' lift') +
    ' with ' + t.capacity + (t.lifts > 1 ? ' places each' : ' places') + (t.express ? ', express service' : '') + '. ' +
    t.waiting + ' waiting. Average wait ' + t.meanWait + ' min, longest ' + t.maxWait +
    ' min. ' + t.trips + ' lift boardings.' : 'The first lift comes with the lobby.'
  const journeys = lifts + (t.skyLobby ? ' Change at the sky lobby on floor ' + t.junction + '. ' + t.transfers + ' changes today.' : '') + (t.stairs ? ' ' + t.stairTrips + ' trips by stairs today.' : '')
  const money = 'Income today ' + kr(t.income) + '. Expenses ' + kr(t.expenses) + '. Net ' +
    kr(t.income - t.expenses) + '.' + (t.day > 1 ? ' Yesterday’s net ' + kr(t.net) + '.' : '')
  const room = t.rooms.find(r => r.id === 'room-' + t.room)
  const person = t.people.find(p => p.id === t.person)
  let selection = ''
  if (buttons.has('cancel')) selection = !byId('demo').hidden ? 'Start your visit again on an empty plot?' : 'Starting over replaces your saved tower with an empty plot.'
  else if (t.tab === 1) selection = journeys
  else if (t.tab === 2 && person && t.conversation) selection = person.name + '. ' + t.conversation
  else if (t.tab === 2) selection = person ? (t.memory ? person.name + '. ' + t.memory : biography(person)) : 'No one has moved in yet.'
  else if (t.tab === 3) selection = money + ' ' + t.budgetDetails
  else if (t.tab === 4) selection = t.cardText
  else if (t.tab === 5) selection = t.plans
  else if (room) selection = room.name + '. ' + roomDetails(room)
  else if (t.lifts) selection = t.slot < 2 ? t.mail :
    'Build on floor ' + Math.floor(t.slot / 2) + ', ' + (t.slot % 2 ? 'right' : 'left') + '.'
  if (buttons.has('build-7') || buttons.has('build-8')) {
    const m = t.hotelMarket
    const guests = n => n === 1 ? '1 guest' : n + ' guests'
    selection += (t.lastFerryGone ? ' Last ferry gone.' : ' Tonight · ' + m.event + ' · ' + guests(m.guests) + ' expected.') +
      ' Hotels share demand across ' + m.capacity + ' beds. Tomorrow · ' + m.nextEvent + ' · ' + guests(m.tomorrow) + ' expected.'
  }

  // Panel changes, people and hints already have separate text in this view.
  // Keep the action announcement available to assistive technology in both layouts.
  const feedback = byId('feedback')
  const last = feedback.textContent
  const heading = buttons.get('tab-' + t.tab)?.textContent
  const redundant = last === t.conversation || last === t.card || last === t.hint || (heading && last.startsWith(heading + '. ')) ||
    (person && last.startsWith(person.name + '. ')) || (!buttons.has('confirm-remove') && last.startsWith('Floor '))
  feedback.classList.toggle('quiet', Boolean(redundant))
  if (!stage.classList.contains('directory')) write(byId('selection'), selection)
  write(byId('lifts'), journeys)
  write(byId('money'), money + ' ' + t.budgetDetails)
  write(byId('paper'), t.paper || 'The first issue comes out at midnight.')
  renderList('rooms', t.rooms, 'No floors built yet.', roomRow)
  renderList('people', t.people, 'No one has moved in.', (node, p) => write(node, biography(p)))
  renderList('journal', t.journal, 'No events yet.', write)
}

export function focusActions() {
  byId('actions').querySelector('button')?.focus()
}
