import { portrait } from './directory.js'
import { localStories, hearConcern } from './smalltalk.js'
import { moments } from './moments.js'

const endpoint = 'https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/'
const topics = {
  noise: ['chairs', 'sleep'], quiet: ['clock', 'music'],
  shifts: ['trial', 'relay', 'lunch'], flex: ['overlap', 'early', 'lunch'], office: ['desk', 'rush', 'lunch'],
  cafe: ['order', 'ends'], shop: ['counter', 'parcel', 'window'],
  home: ['mending', 'film'], commute: ['commute', 'film'],
  queue: ['queue'], stairs: ['stairs'], lanterns: ['glow'], postcard: ['card'],
  garden: ['garden'], read: ['book'], stay: ['guest'], linen: ['linen']
}
const customers = {
  Shop: ['bird', 'present', 'buttons', 'ribbon', 'puzzle'],
  Cafe: ['seat', 'recipe', 'sugar', 'paper', 'crumbs']
}

function rotate(options, by) {
  const offset = by % options.length
  return options.slice(offset).concat(options.slice(0, offset))
}

// Pick the hook and put real details into it on this device. The remote
// conversation can be shared across towers without sharing those details.
export function pickMoment(f, turn = 0) {
  if (f.issue) return hearConcern(f, turn)
  // A change of circumstances can be more interesting than the usual shift.
  // Keep the entire exchange local. No employment or budget data leaves the game.
  if (!turn && !['queue', 'stairs', 'lanterns', 'postcard', 'read', 'garden'].includes(f.topic)) {
    if (f.seeking) return {
      opening: 'I got as far as the lift this morning before I remembered.',
      line: 'No shift to go to. I’d packed my lunch and everything.',
      question: 'What did you do with it?',
      wish: 'I took it down to the lobby. If anybody’s hiring, that’s where I’ll hear about it.'
    }
    if (f.support > 0) return {
      opening: 'Someone at home covered my share of the bills yesterday.',
      line: 'We agreed it was my turn to cook.',
      question: 'What’s for dinner?',
      wish: 'Dumplings. We’ll fold them together and see who gets the odd one.'
    }
    if (f.homeFloor && f.workFloor && ['office', 'flex', 'shifts', 'shop', 'cafe', 'linen'].includes(f.topic)) {
      if (f.homeFloor === f.workFloor) return {
        opening: 'My front door and my job are on the same landing on floor ' + f.homeFloor + '.',
        line: 'I still put my coat on every morning.',
        question: 'For a walk across the landing?',
        wish: 'I go right down to the street and back. Otherwise I never quite feel I’ve left home.'
      }
      return {
        opening: 'I left my keys at work on floor ' + f.workFloor + '.',
        line: 'Only realised when I reached my front door on floor ' + f.homeFloor + '.',
        question: 'Did you have to go all the way back?',
        wish: 'I got in the lift and there they were on the floor. They’d been commuting without me.'
      }
    }
  }
  const period = f.minute < 300 || f.minute >= 1320 ? 3 : f.minute < 690 ? 0 : f.minute < 990 ? 1 : 2
  const facts = { ...f, destination: f.destinationFloor ? 'floor ' + f.destinationFloor : 'the lobby' }
  const seed = f.day + f.id - 2
  const now = []
  if (f.friend && f.metToday) now.push('first')
  if (f.tonight === 'Lanterns') now.push('lantern')
  if (f.tonight === 'Postcards') now.push('post')
  const work = f.topic === 'visit'
    ? rotate(customers[f.role], f.customer - f.regularIndex + customers[f.role].length)
    : rotate(topics[f.topic], seed)
  // Two views of the same small story, even when spoken to in reverse order.
  if (f.topic === 'shop' && f.day % 2 === 1) now.push('counter')
  const social = f.minute >= 300 && f.minute < 1140 ? ['knock', 'supper'] : ['knock']
  const places = ['tea', 'errand', 'pages', 'sketch', 'transfer', 'landing']
  if (f.role === 'Home') places.push('film')
  const around = rotate(places, seed + period)
  const urgent = ['queue', 'stairs', 'lanterns', 'postcard', 'read', 'garden'].includes(f.topic)
  // Regulars come back to different stories. Let people with the same job
  // sometimes talk about their friends or plans instead of the shift.
  if (urgent) now.unshift(work[0])
  else if (['home', 'commute', 'office', 'shifts', 'flex'].includes(f.topic)) {
    if (f.friend && seed % 7 === 5) now.push(...rotate(social, seed + period))
    if (seed % 4 === 3) now.push(...around)
  }
  const options = [...new Set([...now, ...work, ...around, ...social])].filter(key =>
    !(f.seeking && key === 'mending') &&
    (f.minute < 1260 || !['mending', 'crumbs', 'buttons', 'puzzle'].includes(key)) &&
    moments[key].every(part => [...part.matchAll(/\{(\w+)\}/g)].every(([, name]) => facts[name])))
  const key = options[turn % options.length]
  const [opening, question, line, wish] = moments[key].map(part =>
    part.replace(/\{(\w+)\}/g, (_, name) => facts[name]))
  // Older voice servers still associate this code with a different story.
  // Never send the replacement or replay old cached lines for this scene.
  if (key === 'supper') return { key, opening, question, line, wish }
  const tone = (f.id - 1) % 6
  const angle = (f.day - 1 + Math.floor((f.id - 1) / 6)) % 3
  return { scene: [key, period, tone, angle].join(':'), opening, question, line, wish }
}

// A short history shared by all speakers prevents neighbours from taking
// turns telling the same anecdote. Personal concerns stay on topic even if
// several people share the same problem. No additional generation requests.
export function storyteller() {
  const recent = new Map()
  let sequence = 0
  return f => {
    const choices = new Map()
    function add(story) {
      const key = story.key || story.scene?.split(':')[0] || story.question
      if (!choices.has(key)) choices.set(key, story)
    }
    const local = f.issue ? [] : rotate(localStories(f), f.day * 7 + f.id * 11 + Math.floor(f.minute / 180))
    const localFirst = !f.issue && !f.metToday && !f.tonight && !f.seeking && !f.support &&
      ['office','shifts','flex','commute','home','stay','linen','shop','cafe'].includes(f.topic) &&
      (f.day * 3 + f.id) % 5 < 2
    if (localFirst) add(local[0])
    // All eligible scene codes form a bounded cycle. The first turn can be
    // a one-off personal event, followed by one complete pass through it.
    for (let i = 0; i < (f.issue ? 6 : 20); i++) {
      add(pickMoment(f, i))
      if (i > 0 && local[i - 1]) add(local[i - 1])
    }
    const rank = key => recent.get(key) || 0
    const key = [...choices.keys()].sort((a, b) => rank(a) - rank(b))[0]
    recent.set(key, ++sequence)
    return choices.get(key)
  }
}

function valid(data, scene, debate) {
  return data && Object.keys(data).length === (debate ? 6 : 5) && data.scene === scene &&
    (!debate || ['back', 'pass'].includes(data.lean)) &&
    data.topic === scene.split(':')[0] && ['gateway', 'saved'].includes(data.source) &&
    data.line !== data.wish && [data.line, data.wish].every(line =>
      typeof line === 'string' && line.trim().length >= 5 && line.length <= 160 && !line.includes('?') &&
      !/\b(?:ai|gemma|what(?:['’]?s| is) on (?:your|my) mind|what would make (?:your|my) day better)\b/i.test(line) &&
      /\b(?:i|the|my|a|an|we|you|to|is|it|this|that|some|would|could|me|just|our|for|and|with|on|of|if|here|at|like|there|from|when|please)\b/i.test(line) &&
      !/[<>{}åäö\d\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]|https?:|www\.|\b(?:kr|kronor|sek)\b/iu.test(line))
}

export function voices(player, dialog, demo) {
  const box = id => dialog.querySelector('#' + id)
  const ask = box('ask'), leave = box('leave'), lining = box('line-home')
  const history = new Map(), nextStory = storyteller(), heard = []
  const day = () => Math.floor(Date.now() / 86400000)
  let controller, answer

  function finish(data, story) {
    if (!story && !data) {
      box('answer').textContent = player.VoiceLocal()
      return
    }
    if (story && data && (heard.includes(data.line) || heard.includes(data.wish))) data = null
    const pair = data || story
    if (story) {
      heard.push(pair.line, pair.wish)
      if (heard.length > 32) heard.splice(0, 2)
    }
    const here = line => line.replaceAll('Solkajen', () => player.TowerName())
    box('answer').textContent = (story ? ' ' : '“') + here(pair.line) + '”'
    answer = '“' + here(pair.wish) + '”'
    if (!story || ask.hidden) box('follow').textContent = answer
  }

  async function listen(identity, story) {
    if (story && !story.scene) return finish(null, story)
    const scene = story ? story.scene : identity
    const prior = history.get(scene)
    if (prior?.day === day()) return finish(prior.data, story)
    if (!navigator.onLine) return finish(null, story)
    const request = controller = new AbortController()
    const timer = setTimeout(() => request.abort(), 9000)
    let reply
    try {
      const result = await fetch(endpoint + (story ? 'v3/voice' : 'v2/director'), {
        method: 'POST', body: scene, credentials: 'omit', cache: 'no-store',
        redirect: 'error', referrerPolicy: 'no-referrer', signal: request.signal
      })
      const data = result.ok ? await result.json() : null
      if (valid(data, scene, !story)) reply = data
    } catch {
      // The same exchange has a complete, authored version for offline play.
    } finally {
      clearTimeout(timer)
    }
    if (controller !== request || !dialog.open || identity !== player.VoiceScene()) return
    controller = null
    if (reply) history.set(scene, { data: reply, day: day() })
    finish(reply, story)
  }

  leave.onclick = () => dialog.close()
  dialog.onclose = () => {
    player.Reading(false)
    controller?.abort()
    controller = null
    document.querySelector('[data-action="voice"]')?.focus()
  }

  return function open(direct = false) {
    const identity = player.VoiceScene()
    if (!identity) return
    controller?.abort()
    controller = null
    const debate = player.IsProposal()
    player.Reading(debate)
    const facts = debate ? null : JSON.parse(player.VoiceContext())
    const story = direct && !debate
    const face = dialog.querySelector('.portrait')
    face.hidden = debate
    dialog.querySelector('img').hidden = !debate
    const speaker = player.VoiceName()
    if (!debate) portrait(face, facts.id, speaker)
    box('byline').textContent = player.TowerName() + (debate ? ' · Tower meeting' : ' · Floor ' + facts.floor)
    box('speaker').textContent = speaker
    box('situation').textContent = story ? facts.issue?.evidence || '' : player.VoiceDetail()
    leave.textContent = debate ? 'Back to the vote' : 'Back to the conversation'
    lining.textContent = demo && !debate ? player.LiningLabel() : ''
    lining.hidden = !lining.textContent
    box('question').textContent = box('follow').textContent = box('opening').textContent = ''
    box('answer').textContent = direct ? '…' : player.VoiceLocal()
    ask.hidden = debate
    let moment
    if (story) {
      moment = nextStory(facts)
      box('opening').textContent = '“' + moment.opening.replaceAll('Solkajen', () => player.TowerName())
      answer = '…'
      ask.textContent = moment.question
      ask.onclick = () => {
        box('question').textContent = moment.question
        box('follow').textContent = answer
        ask.hidden = true
        leave.focus()
      }
    } else if (!debate) {
      // Alva's introductory visit and soundproofing never send a request.
      ask.textContent = 'Ask more'
      ask.onclick = () => open(true)
    }
    if (dialog.open) (debate ? leave : ask).focus()
    else dialog.showModal()
    dialog.scrollTop = 0
    if (direct) listen(identity, moment)
  }
}
