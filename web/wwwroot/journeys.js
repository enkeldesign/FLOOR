import { portrait } from './directory.js'

const byId = id => document.getElementById(id)
const write = (node, text) => { if (node.textContent !== text) node.textContent = text }
const average = (sum, n) => (sum / n).toFixed(1)
const stop = f => f ? 'Floor ' + f : 'Lobby'
const trips = n => n + (n === 1 ? ' trip' : ' trips')

// Keep the same elements while the clock runs, including the keyboard target.
function element(tag, parent) {
  const part = document.createElement(tag)
  parent.append(part)
  return part
}

function score(services) {
  const column = element('div', byId('journey-pair'))
  const label = element('span', column), total = element('strong', column)
  const wait = element('span', column), count = element('span', column)
  return (run, other) => {
    const setting = run.service !== other.service ? services[run.service] :
      run.expressFrom !== other.expressFrom ? run.expressFrom ? 'Express from ' + run.expressFrom : 'All stops' :
        run.seats !== other.seats || run.cars !== other.cars ? run.cars + ' × ' + run.seats + ' seats' : ''
    write(label, 'Day ' + run.day + (setting ? '\n' + setting : ''))
    write(total, average(run.minutes, run.completed) + ' min')
    write(wait, average(run.wait, run.completed) + ' min waiting')
    write(count, trips(run.completed))
  }
}

function breakdown(parent, services) {
  const row = element('div', parent)
  const title = element('strong', row), timing = element('div', row)
  const first = element('div', row), change = element('div', row)
  const worst = element('div', row), legs = element('div', row)
  return (run, live = false) => {
    const route = run.expressFrom ? 'Express from ' + run.expressFrom + (run.skyLobby ? ' · Sky lobby' : '') : 'All stops'
    const setup = [services[run.service], route, run.cars + ' × ' + run.seats + ' seats']
    if (run.stairAccess) setup.push('Stairs')
    if (run.dispatch) setup.push('Rush dispatch')
    write(title, 'Day ' + run.day + ' · ' + (run.mixed ? 'Service changed mid-period' : setup.join(' · ')))
    timing.hidden = !live
    if (live) write(timing, trips(run.completed) + ' completed' + (run.completed ?
      ' · ' + average(run.minutes, run.completed) + ' min door to door · ' + average(run.wait, run.completed) + ' min waiting' : ''))
    write(first, run.firstBoardings ? 'First lift · ' + average(run.firstWait, run.firstBoardings) +
      ' min wait (' + run.firstBoardings + ')' : '')
    write(change, run.connections ? 'Changing lifts · ' + average(run.connectionWait, run.connections) +
      ' min wait (' + run.connections + ')' : '')
    write(worst, run.completed ? 'Slowest · Floor ' + run.slowestFloor + ' · ' +
      average(run.floorMinutes, run.floorTrips) + ' min (' + trips(run.floorTrips) + ')' : '')
    write(legs, (run.boardings + run.stairs) + ' legs · ' + run.boardings + ' lift boardings · ' +
      run.stairs + ' by stairs · ' + run.transfers + ' transfers · ' + run.abandoned + ' abandoned')
  }
}

export function journeyPanel(periods, services, openPerson) {
  const selector = byId('departures'), button = byId('traveller')
  const latest = byId('latest-journeys'), showLatest = breakdown(latest, services)
  const previous = score(services), recent = score(services)
  const dayA = breakdown(byId('journey-days'), services), dayB = breakdown(byId('journey-days'), services)
  for (const [i, title] of periods.entries()) selector.add(new Option(title, i))
  button.onclick = () => openPerson(Number(button.value))

  function render(t) {
    const { latest: run, inProgress, before, after, earlier, later, personId, matched, slower, faster, minimumTrips } =
      t.traffic.journeys[selector.selectedIndex]
    const notes = []
    if (!run) notes.push('No departures recorded for this period yet.')
    else {
      if (inProgress) notes.push('Day ' + run.day + ' in progress.')
      if (run.pending) notes.push(run.pending + ' still travelling.')
      if (run.partial) notes.push('Recording started partway through this period.')
      if (run.mixed) notes.push('Service changed during this period.')
      if (!inProgress && run.completed < minimumTrips) notes.push('Too few trips to compare.')
    }
    if (!before) notes.push('Compare after two full periods with steady service and at least ' + minimumTrips + ' completed trips each.')
    else if (after.day !== run.day) notes.push('Showing the last full comparison below.')
    const status = byId('journey-status')
    status.hidden = !notes.length
    write(status, notes.join(' '))
    latest.hidden = !run || Boolean(before && after.day === run.day)
    if (!latest.hidden) showLatest(run, true)
    const person = before && t.people.find(p => p.id === personId)
    if (document.activeElement === button && (!person || Number(button.value) !== personId)) selector.focus()
    byId('comparison').hidden = !before
    if (!before) return
    const diff = after.minutes / after.completed - before.minutes / before.completed
    const delta = Math.abs(diff).toFixed(Math.abs(diff) >= 1 ? 0 : 1)
    write(byId('journey-change'), 'Door to door · ' + (delta === '0.0' ? 'No change' : delta + ' min ' +
      (diff < 0 ? 'faster' : 'slower')))
    previous(before, after)
    recent(after, before)
    dayA(before)
    dayB(after)
    write(byId('route-count'), matched ? 'Same route · ' + slower + ' slower, ' + faster + ' faster, ' +
      (matched - slower - faster) + ' unchanged' : 'No neighbours made the same first trip both days.')
    button.hidden = !person
    if (!person) return
    if (Number(button.value) !== personId) {
      button.value = personId
      portrait(button.firstElementChild, personId, person.name)
    }
    const name = person.name + ' · ' + Math.abs(later.minutes - earlier.minutes) + ' min ' +
      (later.minutes > earlier.minutes ? 'longer' : 'quicker')
    write(byId('traveller-name'), name)
    write(byId('traveller-route'), stop(later.from) + ' to ' + stop(later.to) + ' · ' + earlier.minutes + ' → ' + later.minutes + ' min')
    write(byId('traveller-wait'), 'Waiting · ' + earlier.wait + ' → ' + later.wait + ' min')
    const action = 'Open ' + name + '. ' + stop(later.from) + ' to ' + stop(later.to) +
      ' took ' + earlier.minutes + ' minutes on day ' + before.day + ' and ' + later.minutes + ' on day ' +
      after.day + '. Waiting time went from ' + earlier.wait + ' to ' + later.wait + ' minutes.'
    if (button.getAttribute('aria-label') !== action) button.setAttribute('aria-label', action)
  }

  return { selector, render }
}
