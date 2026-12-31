import { journeyPanel } from './journeys.js'

const byId = id => document.getElementById(id)
const write = (node, text) => { if (node.textContent !== text) node.textContent = text }
const stop = f => f ? 'Floor ' + f : 'Lobby'
const short = f => f === 0 ? 'G' : f
const periods = ['05–11 · Morning', '11–15 · Lunch', '15–21 · Evening', '21–05 · Night']
const services = ['Longest wait', 'Lobby first', 'Down first', 'Nearest call', 'Transfers first']
const score = (n, wait, good) => n ? Math.round(good * 100 / n) + '% on time · ' +
  (wait / n).toFixed(1) + ' min avg · ' + n + (n === 1 ? ' boarding' : ' boardings') : 'No boardings'

export function traffic(player, draw, openPerson) {
  const panel = byId('traffic'), tabs = [...byId('lift-nav').children]
  const calls = new Map(), split = byId('junction')
  const trips = journeyPanel(periods, services, openPerson)
  const reportTab = byId('lift-nav').querySelector('[aria-controls="journeys"]')
  let active = false
  function journeys(band) {
    trips.selector.selectedIndex = band
    select(reportTab)
    draw()
  }
  trips.selector.onchange = () => draw()
  function select(button) {
    for (const tab of tabs) {
      tab.setAttribute('aria-pressed', String(tab === button))
      byId(tab.getAttribute('aria-controls')).hidden = tab !== button
    }
    panel.scrollTop = 0
  }
  for (const tab of tabs) tab.onclick = () => { select(tab); draw() }
  const invoke = id => { player.Invoke(id); draw() }
  split.onchange = () => invoke('zone-' + split.value)

  const bands = periods.map((name, i) => {
    const row = document.createElement('div')
    const label = document.createElement('label')
    const choice = document.createElement('select')
    const today = document.createElement('div'), last = document.createElement('div')
    label.htmlFor = choice.id = 'period-' + i
    for (const [mode, title] of services.entries()) choice.add(new Option(title, mode))
    choice.onchange = () => invoke('service-' + i + '-' + choice.value)
    const compare = document.createElement('button')
    compare.type = 'button'
    compare.textContent = 'Compare journeys'
    compare.setAttribute('aria-label', 'Compare journeys · ' + name)
    compare.onclick = () => { journeys(i); trips.selector.focus() }
    row.append(label, choice, today, last, compare)
    byId('periods').append(row)
    return (s, now) => {
      row.classList.toggle('now', now)
      write(label, name + (now ? ' · Now' : ''))
      if (choice.selectedIndex !== s.service) choice.selectedIndex = s.service
      write(today, 'Today · ' + score(s.trips, s.minutes, s.quick))
      write(last, 'Yesterday · ' + score(s.lastTrips, s.lastMinutes, s.lastQuick))
    }
  })

  function makeCall(key) {
    const row = document.createElement('li'), story = document.createElement('div')
    const title = document.createElement('strong'), detail = document.createElement('div')
    const go = document.createElement('button')
    go.type = 'button'
    story.append(title, detail)
    row.append(story, go)
    byId('calls').append(row)
    // Keep an active request attached to the original caller, even at 12×.
    go.onclick = () => invoke('priority-' + go.value)
    const entry = { row, go, title, detail }
    calls.set(key, entry)
    return entry
  }

  function queues(t, traffic) {
    const groups = new Map()
    let max = 0
    for (const p of traffic.calls) {
      max = Math.max(max, p.wait)
      const key = p.from + (p.from < p.to ? 'up' : 'down')
      if (!groups.has(key)) groups.set(key, [])
      groups.get(key).push(p)
    }
    let restore = false
    for (const [key, { row }] of calls) if (!groups.has(key)) {
      if (row.contains(document.activeElement)) restore = true
      row.remove()
      calls.delete(key)
    }
    for (const [key, people] of groups) {
      const oldest = people.reduce((a, b) => b.wait > a.wait ? b : a)
      const chosen = people.find(p => p.id === traffic.priority)
      const { row, go, title, detail } = calls.get(key) || makeCall(key)
      const heading = stop(oldest.from) + (oldest.from < oldest.to ? ' ↑ Up' : ' ↓ Down')
      row.classList.toggle('late', oldest.wait > traffic.goodWait)
      write(title, heading + ' · ' + people.length + ' waiting')
      write(detail, oldest.name + ' · ' + oldest.wait + ' min')
      write(go, chosen ? 'Cancel' : 'Send next')
      go.setAttribute('aria-label', (chosen ? 'Cancel priority for ' : 'Send next lift to ') + heading)
      go.setAttribute('aria-pressed', String(Boolean(chosen)))
      go.value = chosen ? 0 : oldest.id
    }
    if (restore) (byId('calls').querySelector('button') || tabs[0]).focus({ preventScroll: true })
    write(byId('arrival'), traffic.result)
    write(byId('waiting'), t.waiting ? t.waiting + ' waiting' : 'All clear')
    write(byId('longest'), max ? 'Longest ' + max + ' min' : '')
    const priority = traffic.calls.find(p => p.id === traffic.priority)
    write(byId('dispatch-hint'), priority ? 'Next suitable car to ' + stop(priority.from) + ' for ' + priority.name +
      '. Choosing another queue replaces this call.' : t.waiting ?
        'Send the next free car to one queue. Riders already aboard finish their trip.' :
        'No queues right now. Set up a timetable before the next rush.')
  }

  function render(t) {
    const d = t.traffic
    if (!d) return
    if (!active) {
      select(tabs[0])
      trips.selector.selectedIndex = d.active
    }
    if (!byId('journeys').hidden) trips.render(t)
    active = true
    const cars = byId('cars')
    while (cars.childElementCount > d.cars.length) cars.lastElementChild.remove()
    d.cars.forEach((car, i) => {
      if (!cars.children[i]) cars.append(document.createElement('div'))
      const here = car.floor > car.to ? Math.ceil(car.floor) : Math.floor(car.floor)
      const dest = car.floor === car.to ? car.open ? ' · Open' : '' : ' → ' + short(car.to)
      write(cars.children[i], (i ? 'B' : 'A') + ' · ' + short(here) + dest + ' · ' + car.load + '/' + t.capacity)
    })
    const s = d.shifts[d.active]
    write(byId('running'), periods[d.active] + ' · ' + services[s.service] + (t.express ? ' · Express from ' + t.junction : ''))
    write(byId('target'), 'On time means boarding within ' + d.goodWait + ' minutes.')
    write(byId('ride-score'), 'Today in this period · ' + score(s.trips, s.minutes, s.quick) + '. Aim for ' + d.goodWait + ' min or less.')
    queues(t, d)
    d.shifts.forEach((shift, i) => bands[i](shift, i === d.active))
    write(byId('fleet'), (t.lifts === 1 ? 'One car' : 'Two cars') + ' · ' + t.capacity + ' seats each' + (d.upgraded ? ' · Fast' : ''))
    const boundary = t.junction
    const express = 'B runs from the lobby to floor ' + boundary + ' and above. A serves ' +
      (boundary === 2 ? 'floor 1' : 'floors 1–' + (boundary - 1)) + '. ' +
      (t.skyLobby ? 'Change at floor ' + boundary + ' · ' + t.transfers + ' changes today.' : 'Change in the lobby.')
    write(byId('routes'), t.express ? express : 'All stops. ' +
      (t.lifts < 2 || d.top < 4 ? 'Express needs two lifts and four floors.' : 'Express splits the stops between A and B.'))
    byId('split-point').hidden = !t.express
    if (t.express) {
      if (split.options.length !== d.top - 1)
        split.replaceChildren(...Array.from({ length: d.top - 1 }, (_, i) => new Option(stop(i + 2), i + 2)))
      if (Number(split.value) !== boundary) split.value = boundary
    }
    const zone = panel.querySelector('[data-action="express"]')
    if (zone) {
      write(zone, t.express ? 'Return to all stops' : 'Start express service')
      zone.disabled = t.lifts < 2 || d.top < 4
    }
    write(byId('lift-result'), /^(You need|The lifts are|A second lift|Keep |You can’t)/.test(t.status) ? t.status : '')
  }

  return { render, journeys, reset() { if (active) { active = false; calls.clear(); byId('calls').replaceChildren() } } }
}
