// Dev pilot. Only the finite scene code crosses the network. Generated words
// have no path to Invoke, the tower snapshot, or the simulation's memories.
const endpoint = 'https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/v2/voice'
const first = 'What’s on your mind?'
const next = 'What would make your day better?'

function valid(data, scene) {
  return data && Object.keys(data).length === 5 && data.scene === scene &&
    data.topic === scene.split(':')[0] && ['gateway', 'saved'].includes(data.source) &&
    data.line !== data.wish && [data.line, data.wish].every(line =>
      typeof line === 'string' && line.trim().length >= 5 && line.length <= 160 &&
      !/\b(?:what(?:['’]?s| is) on (?:your|my) mind|what would make (?:your|my) day better)\b/i.test(line) &&
      /\b(?:i|the|my|a|an|we|you|to|is|it|this|that|some|would|could|me|just|our|for|and|with|on|of|if|here|at|like|there|from|when|please)\b/i.test(line) &&
      !/[<>åäö\d\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]|https?:|www\.|\b(?:kr|kronor|sek)\b/iu.test(line))
}

export function voices(player, dialog, demo) {
  const box = id => dialog.querySelector('#' + id)
  const ask = box('ask')
  const lining = box('line-home')
  const history = new Map()
  const day = () => Math.floor(Date.now() / 86400000)
  let scene, controller, reply, followUp, saved

  function speak(wish) {
    followUp = wish
    box('source').textContent = (saved ? 'Gemma · saved reply' : 'Gemma · new reply') +
      (wish ? ' · follow-up' : '')
    box('answer').textContent = '“' + (wish ? reply.wish : reply.line) + '”'
    ask.textContent = wish ? 'Read the first reply again' : next
    lining.hidden = !lining.textContent
  }

  function local(limit) {
    box('source').textContent = limit
      ? 'Local reply · Gemma is taking a break. Everyone shares a limit of one new scene per minute and a daily allowance.'
      : 'Local reply · Gemma is unavailable right now.'
    box('answer').textContent = player.VoiceLocal()
    ask.textContent = 'Try Gemma again'
    lining.hidden = !lining.textContent
  }

  ask.onclick = async () => {
    if (!dialog.open || controller || scene !== player.VoiceScene()) return
    if (reply) return speak(!followUp)
    box('privacy').hidden = true
    if (!navigator.onLine) return local(false)
    const request = controller = new AbortController()
    const timer = setTimeout(() => request.abort(), 16000)
    lining.hidden = true
    ask.setAttribute('aria-disabled', 'true')
    box('answer').textContent = ''
    box('source').textContent = 'Thinking it over…'
    try {
      const result = await fetch(endpoint, {
        method: 'POST', body: scene, credentials: 'omit', cache: 'no-store',
        redirect: 'error', referrerPolicy: 'no-referrer', signal: request.signal
      })
      const data = result.ok ? await result.json() : null
      if (controller !== request || !dialog.open || scene !== player.VoiceScene()) return
      if (!valid(data, scene)) return local(result.status === 429)
      reply = data
      saved = reply.source === 'saved'
      history.set(scene, { data, day: day() })
      speak(false)
    } catch {
      if (controller === request && dialog.open) local(false)
    } finally {
      clearTimeout(timer)
      if (controller === request) {
        controller = null
        ask.removeAttribute('aria-disabled')
      }
    }
  }

  box('leave').onclick = () => dialog.close()
  dialog.onclose = () => {
    controller?.abort()
    controller = null
    document.querySelector('[data-action="voice"]')?.focus()
  }

  return function open() {
    scene = player.VoiceScene()
    if (!/^[a-z]{3,8}:[0-2]:[0-2]$/.test(scene)) return
    lining.hidden = true
    lining.textContent = demo ? player.LiningLabel() : ''
    box('speaker').textContent = player.VoiceName()
    box('situation').textContent = player.VoiceDetail()
    ask.removeAttribute('aria-disabled')
    ask.textContent = first
    box('answer').textContent = box('source').textContent = ''
    const prior = history.get(scene)
    reply = prior?.day === day() ? prior.data : null
    saved = Boolean(reply)
    box('privacy').hidden = saved
    if (reply) speak(false)
    if (dialog.open) {
      if (!reply) {
        box('source').textContent = 'The neighbours voted yes. Ask again to hear what’s changed.'
        ask.textContent = 'What’s on your mind now?'
      }
      ask.focus()
    } else dialog.showModal()
    dialog.scrollTop = 0
  }
}
