// Dev pilot. Only the finite scene code crosses the network. Generated words
// have no path to Invoke, the tower snapshot, or the simulation's memories.
const endpoint = 'https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/v2/'
const first = 'What’s on your mind?'
const next = 'What would make your day better?'

function valid(data, scene, debate) {
  return data && Object.keys(data).length === (debate ? 6 : 5) && data.scene === scene &&
    (!debate || ['back', 'pass'].includes(data.lean)) &&
    data.topic === scene.split(':')[0] && ['gateway', 'saved'].includes(data.source) &&
    data.line !== data.wish && [data.line, data.wish].every(line =>
      typeof line === 'string' && line.trim().length >= 5 && line.length <= 160 && !line.includes('?') &&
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
  let scene, controller, reply, followUp, saved, debate

  function speak(wish) {
    followUp = wish
    box('source').textContent = (saved ? 'Gemma · saved reply' : 'Gemma · new reply') +
      (debate ? (wish ? ' · counterpoint' : reply.lean === 'back' ? ' · in favour' : ' · against') :
        (wish ? ' · follow-up' : ''))
    box('answer').textContent = '“' + (wish ? reply.wish : reply.line) + '”'
    ask.textContent = wish ? 'Read the first reply again' : debate ? 'Hear the other side' : next
    lining.hidden = !lining.textContent
  }

  function local(status) {
    const reason = status === 429 ? 'Shared limit reached or this scene is still pending.' :
      status === 502 || status === 200 ? 'Gemma’s reply did not pass the story checks.' :
      !navigator.onLine ? 'You’re offline.' : 'Gemma is unavailable right now.'
    box('source').textContent = 'Local reply · ' + reason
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
      const result = await fetch(endpoint + (debate ? 'director' : 'voice'), {
        method: 'POST', body: scene, credentials: 'omit', cache: 'no-store',
        redirect: 'error', referrerPolicy: 'no-referrer', signal: request.signal
      })
      const data = result.ok ? await result.json() : null
      if (controller !== request || !dialog.open || scene !== player.VoiceScene()) return
      if (!valid(data, scene, debate)) return local(result.status)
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
    player.Reading(false)
    controller?.abort()
    controller = null
    document.querySelector('[data-action="voice"]')?.focus()
  }

  return function open() {
    scene = player.VoiceScene()
    if (!/^[a-z]{3,8}:[0-2]:[0-2]$/.test(scene)) return
    lining.hidden = true
    debate = player.IsProposal()
    player.Reading(debate)
    box('byline').textContent = debate ? 'Director · Gemma AI' : 'Solkajen · Gemma AI'
    box('privacy').textContent = debate
      ? 'Ask for two opinions. Cloudflare gets a proposal code, past vote category and viewpoint. Your save stays here. You choose the outcome.'
      : 'When you ask, Cloudflare gets a code for the situation, friendship and tone. Names and your save stay on this device.'
    box('leave').textContent = debate ? 'Back to the vote' : 'Back to the conversation'
    lining.textContent = demo && !debate ? player.LiningLabel() : ''
    box('speaker').textContent = player.VoiceName()
    box('situation').textContent = player.VoiceDetail()
    ask.removeAttribute('aria-disabled')
    ask.textContent = debate ? 'Ask the Director' : first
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
