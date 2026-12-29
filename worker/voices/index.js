// Fixed scenes. Run node tools/bundle-voices.mjs for the single-file editor.
// @ts-check
import { moments } from '../../web/wwwroot/moments.js'

const model = '@cf/google/gemma-4-26b-a4b-it'
const gateway = 'floor-stories-dev'
const client = 'https://enkeldesign.github.io'
// Only deploy on Workers Free with standard Workers AI billing. The provider
// enforces actual remaining account neurons, including usage by other apps.
const burst = 12, windowSeconds = 60
const scenes = {
  noise: 'At home you can hear the neighbours through the wall. It bothers you.',
  quiet: 'Your flat is quiet now. The neighbours voted to soundproof it.',
  commute: 'You live here and travel across the river to work.',
  home: 'You live here and work from home.',
  office: 'You work in an office where everyone starts at the same time.',
  shifts: 'Your office is trying staggered shifts to ease the lift queue. Describe how the new starting times affect your working day. The trial is temporary.',
  flex: 'Your office allows flexible hours. Explain how choosing when to start affects your day.',
  queue: 'You have been waiting a long time for the lift.',
  postcard: 'A friend in the tower has just sent you a postcard.',
  lanterns: 'Lanterns glow in the windows of the tower tonight.',
  stairs: 'You are taking the stairs for a short trip between floors.',
  garden: 'You are resting among the citrus trees in the winter garden.',
  visit: 'You are visiting the tower.',
  cafe: 'You work at the café in the tower.',
  shop: 'You work at the shop in the tower.',
  stay: 'You are a guest of the hotel by the river.',
  linen: 'You work in housekeeping in the hotel.',
  read: 'You are reading a book in the library.'
}
const proposals = {
  pads: ['Should we borrow felt pads for noisy chairs?', 'quieter nights straight away', 'having to pay again for a permanent fix'],
  rush: ['Should we try staggered office shifts to ease the lift queue?', 'shorter waits for the lift', 'less time together to coordinate work'],
  bake: ['Should the busy café bake another batch for the evening?', 'selling warm buns to late arrivals', 'the risk of wasting unsold buns'],
  shelf: ['Should we fund a book swap in the lobby?', 'meeting neighbours through books', 'finding time to look after the shelf']
}
const decisions = ['', 'A similar request was backed last time.', 'A similar request was turned down last time.']
const viewpoints = ['caretaker', 'neighbour', 'treasurer']
/** @param {keyof typeof proposals} topic @param {number} memory @param {number} style */
function directorPrompt(topic, memory, style) {
  const part = {type:'string', maxLength:160}
  const [question, benefit, risk] = proposals[topic]
  return {
    messages: [
      {role:'system',content:'Two neighbours disagree in a tower meeting. Write their answers in warm, conversational British English. One short first-person sentence per speaker. Use concrete everyday details. No questions, names, figures, commands or invented outcomes. Return JSON only.'},
      {role:'user',content:[question, decisions[memory],
        'In support, start with "Yes," and argue FOR the proposal because of '+benefit+'.',
        'In objection, start with "No," and argue AGAINST the proposal because of '+risk+'.',
        'Set topic to '+topic+'. Which side persuades the '+viewpoints[style]+'? Set lean to back for Yes or pass for No.'].join(' ')}
    ],
    stream:false, max_tokens:192, chat_template_kwargs:{enable_thinking:false},
    response_format:{type:'json_schema',json_schema:{name:'debate',strict:true,schema:{
      type:'object',additionalProperties:false,required:['topic','support','objection','lean'],
      properties:{topic:{type:'string',enum:[topic]},support:part,objection:part,lean:{type:'string',enum:['back','pass']}}
    }}}
  }
}
// The model writes two fixed sides. Only the Worker decides their display order.
/** @param {unknown} value */
function orderDebate(value) {
  if (!value || typeof value !== 'object' || Object.keys(value).length !== 4 ||
      !('topic' in value && 'support' in value && 'objection' in value && 'lean' in value)) return null
  const {topic,support,objection,lean} = value
  return lean === 'back' ? {topic,lean,line:support,wish:objection} : {topic,lean,line:objection,wish:support}
}

/** @param {unknown} yes @param {unknown} no */
function opposite(yes,no) {
  if (typeof yes !== 'string' || typeof no !== 'string' || !/^yes\b/i.test(yes) || !/^no\b/i.test(no)) return false
  /** @param {string} s */
  const reason = s => s.toLowerCase().replace(/^(yes|no)\b/, '').replace(/[^a-z]/g,'')
  const a = reason(yes), b = reason(no)
  return a.length >= 5 && b.length >= 5 && a !== b
}
const memories = ['', 'You made a friend here today. Let that colour your reply.', 'You have a friend here already.']
const styles = ['Shy and sparing with words.', 'Warm and quick to notice people.', 'Dry, self-deprecating humour.']

/** @param {unknown} value @param {string} topic @param {boolean} debate */
function valid(value, topic, debate) {
  if (!value || typeof value !== 'object' || Object.keys(value).length !== (debate ? 4 : 3) ||
      (debate && (!('lean' in value) || (value.lean !== 'back' && value.lean !== 'pass'))) ||
      !('topic' in value && 'line' in value && 'wish' in value) || value.topic !== topic) return false
  if (debate && 'lean' in value && !(value.lean === 'back'
    ? opposite(value.line,value.wish) : opposite(value.wish,value.line))) return false
  return value.line !== value.wish && [value.line, value.wish].every(line =>
    typeof line === 'string' && line.trim().length >= 5 && line.length <= 160 && !line.includes('?') &&
    !/\b(?:ai|gemma|what(?:['’]?s| is) on (?:your|my) mind|what would make (?:your|my) day better)\b/i.test(line) &&
    /\b(?:i|the|my|a|an|we|you|to|is|it|this|that|some|would|could|me|just|our|for|and|with|on|of|if|here|at|like|there|from|when|please)\b/i.test(line) &&
    !/[<>{}åäö\d\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]|https?:|www\.|\b(?:kr|kronor|sek)\b/iu.test(line))
}

// Keep accepting the old shape for installations that have not reloaded yet.
/** @param {keyof typeof scenes} topic @param {number} memory @param {number} style */
function prompt(topic, memory, style) {
  return dialogue(topic,
    'Speak as a neighbour in Solkajen, in conversational British English. Short first-person statements. No questions, names, figures, commands or invented building changes. Return JSON only.',
    [scenes[topic],memories[memory],styles[style],
      'In line, tell the caretaker something specific about your routine here. In wish, share a plan with a personal reason. Avoid weather and scenery.'].join(' '))
}

const voices = [
  'Dry humour, few words.', 'Enthusiastic, always making plans.', 'A little shy, willing to confide.',
  'Practical, fond of small rituals.', 'Sociable, easily amused.', 'A straight face and an unexpected last word.'
]
const angles = ['Give the speaker a wry aside.', 'Let their affection show.', 'Make the last detail a surprise.']
const periods = ['morning', 'afternoon', 'evening', 'night']

// One concrete detail on either side of the player's question. A valid JSON
// pair can still wander off topic or give the answer to the wrong question.
const details = {
  counter: ['window', 'promised'], parcel: ['foxes', 'paper'], window: ['birthday', 'umbrella'],
  bird: ['note', 'dad'], present: ['jug', 'kite'], buttons: ['pocket', 'bear'],
  ribbon: ['sensible', 'bow'], puzzle: ['chair', 'cat'], order: ['milk', 'song'],
  ends: ['sticky', 'sink'], seat: ['guessing', 'cup'], recipe: ['ginger', 'handwriting'],
  sugar: ['patient', 'cup'], paper: ['handwriting', 'clue'], crumbs: ['bag', 'brother'],
  overlap: ['tea', 'crosses'], early: ['alarms', 'early'], trial: ['crossword', 'clues'],
  relay: ['chair', 'pencil'], lunch: ['allergies', 'pie'], desk: ['lift', 'cables'],
  rush: ['shoes', 'tie'], first: ['button', 'hotel'], supper: ['ready', 'soup'],
  knock: ['hands', 'elbow'], landing: ['slow', 'reading'], tea: ['photographs', 'album'],
  errand: ['shuffle', 'lobby'], pages: ['cover', 'fox'], sketch: ['knee', 'bench'],
  transfer: ['lift', 'doors'], chairs: ['cello', 'encore'], sleep: ['pillow', 'headboard'],
  clock: ['fast', 'page'], music: ['case', 'waltz'], queue: ['guess', 'point'],
  stairs: ['hello', 'lift'], film: ['cushion', 'detective'], mending: ['laptop', 'wheels'],
  commute: ['corner', 'star'], lantern: ['window', 'gap'], glow: ['shadow', 'reflections'],
  post: ['handwriting', 'chat'], card: ['thumb', 'book'], guest: ['folded', 'books'],
  linen: ['plumpest', 'dent'], book: ['envelope', 'candle'], garden: ['citrus', 'couple']
}

/** @param {keyof typeof moments} topic @param {string} text */
function anonymous(topic, text) {
  return text.replace(/ on floor \{(?:floor|cafe|shop|garden|junction|destinationFloor|library)\}/g,'')
    .replace(/\{friend\}/g,'my friend').replace(/\{peer\}/g,topic === 'landing' ? 'my neighbour' : 'a colleague')
    .replace(/\{clerk\}/g,'the person behind the counter').replace(/\{regular\}/g,'a regular')
    .replace(/\{wait\}/g,'several').replace(/\{destination\}/g,'the next landing')
}

/** @param {keyof typeof moments} topic @param {number} period @param {number} style @param {number} angle */
function momentPrompt(topic, period, style, angle) {
  const [opening,question,line,answer] = moments[topic].map(text => anonymous(topic, text))
  const [setup, payoff] = details[topic]
  return dialogue(topic,
    'Write natural spoken British English for one neighbour in Solkajen. Adapt both draft lines in their own voice. Keep the facts, the joke and the reason intact. Keep each under twenty words. No names, digits, commands, questions or scenery. Return JSON only.',
    ['It is '+periods[period]+'.',voices[style],angles[angle],
      'Already spoken: “'+opening+'”',
      'Continue in line using the word "'+setup+'". Draft: “'+line+'”',
      'The caretaker then asks: “'+question+'”',
      'Reply directly in wish using the word "'+payoff+'". Draft: “'+answer+'”'].join(' '))
}

/** @param {keyof typeof moments} topic @param {{line:string,wish:string}} data */
function onTopic(topic, data) {
  const opening = anonymous(topic, moments[topic][0])
  return [data.line, data.wish].every((line,index) =>
    line.trim() !== opening && line.toLowerCase().split(/[^a-z]+/).includes(details[topic][index]) &&
    !/\b(?:dust mote|river mist|golden speck|I wish|as a language model|draft|caretaker then asks)\b/i.test(line))
}

/** @param {string} topic @param {string} system @param {string} user */
function dialogue(topic, system, user) {
  const part = {type:'string', maxLength:160}
  return {
    messages: [
      {role:'system',content:system},
      {role:'user',content:user+' Set topic to '+topic+'.'}
    ],
    stream:false, max_tokens:192, chat_template_kwargs:{enable_thinking:false},
    response_format:{type:'json_schema',json_schema:{name:'neighbour',strict:true,schema:{
      type:'object',additionalProperties:false,required:['topic','line','wish'],
      properties:{topic:{type:'string',enum:[topic]},line:part,wish:part}
    }}}
  }
}

/** @typedef {{ DB: D1Database, AI: {run: (model:string, input:object, options:object)=>Promise<any>} }} Env */
/** @param {Request} request @param {Env} env */
async function handle(request, env) {
  const url = new URL(request.url)
  const headers = {'Cache-Control':'no-store','Access-Control-Allow-Origin':client,'Vary':'Origin'}
  /** @param {number} status @param {object} [data] */
  const reply = (status, data={source:'local'}) => Response.json(data,{status,headers})
  if (url.pathname === '/health' && request.method === 'GET')
    return reply(200,{pilot:6,debate:2,language:'en-GB',dailyLimit:'provider',ready:!!env.DB && !!env.AI})
  const debate = url.pathname === '/v2/director'
  const story = url.pathname === '/v3/voice'
  if ((!debate && !story && url.pathname !== '/v2/voice') || url.search) return reply(404)
  if (request.headers.get('Origin') !== client) return reply(403)
  if (request.method !== 'POST' || request.headers.get('Content-Type')?.split(';')[0] !== 'text/plain') return reply(415)
  if (!env.DB || !env.AI) return reply(503)
  const length = Number(request.headers.get('content-length'))
  if (!Number.isInteger(length) || length < 5 || length > 24) return reply(400)
  const scene = await request.text()
  const match = (story ? /^([a-z]{3,10}):([0-3]):([0-5]):([0-2])$/ : /^([a-z]+):([0-2]):([0-2])$/).exec(scene)
  if (!match || !Object.hasOwn(story ? moments : debate ? proposals : scenes,match[1])) return reply(400)
  const topic = match[1]
  const memory = Number(match[2]), style = Number(match[3])
  const hook = /** @type {keyof typeof moments} */ (topic)
  const inputs = story
    ? momentPrompt(hook, memory, style, Number(match[4]))
    : debate ? directorPrompt(/** @type {keyof typeof proposals} */ (topic), memory, style)
      : prompt(/** @type {keyof typeof scenes} */ (topic), memory, style)
  const key = (story ? 'en:4:' : debate ? 'gm:2:' : 'en:2:') + scene
  /** @param {{line:string,wish:string}} data */
  const acceptable = data => valid(data,topic,debate) && (!story || onTopic(hook,data))
  const db = env.DB
  const now = Math.floor(Date.now()/1000), day = Math.floor(now/86400)
  const previous = await db.prepare('SELECT answer,started FROM floor_voice_v1 WHERE day=? AND scene=?')
    .bind(day,key).first()
  if (previous?.answer) {
    const saved = JSON.parse(String(previous.answer))
    return acceptable(saved) ? reply(200,{source:'saved',scene,...saved}) : reply(502)
  }
  if (previous && Number(previous.started) > now-windowSeconds) return reply(429)
  // One atomic claim per scene. A failed or interrupted claim can be retried
  // after a minute. A late response cannot overwrite a newer claim. Keep the
  // legacy non-null units column at zero. It never measures Cloudflare usage.
  const ticket = await db.prepare(`INSERT INTO floor_voice_v1(day,scene,started,units)
    SELECT ?,?,?,0 WHERE
      (SELECT COUNT(*) FROM floor_voice_v1 WHERE day>=? AND started>?) < ?
    ON CONFLICT(day,scene) DO UPDATE SET started=excluded.started,units=0
    WHERE answer IS NULL AND started<=?`)
    .bind(day,key,now,day-1,now-windowSeconds,burst,now-windowSeconds).run()
  if (ticket.meta.changes !== 1) return reply(429)
  const result = await env.AI.run(model,inputs,{
    gateway:{id:gateway,cacheTtl:300,collectLog:false},signal:AbortSignal.timeout(12000)
  })
  // Observed on Workers Free via the binding. Only this exact response alias
  // is allowed. Always request the canonical model above.
  if (result.model !== undefined && result.model !== model &&
      result.model !== '@cf/google/gemma-4-26b-a4b-it-external') return reply(502)
  const choice = result.choices?.[0]
  if (choice?.finish_reason && choice.finish_reason !== 'stop') return reply(502)
  const content = choice?.message?.content ?? result.response
  const parsed = typeof content === 'string' ? JSON.parse(content) : content
  const data = debate ? orderDebate(parsed) : parsed
  if (!acceptable(data)) return reply(502)
  await db.batch([
    db.prepare('UPDATE floor_voice_v1 SET answer=? WHERE day=? AND scene=? AND started=? AND answer IS NULL')
      .bind(JSON.stringify(data),day,key,now),
    db.prepare('DELETE FROM floor_voice_v1 WHERE day<?').bind(day-1)
  ])
  return reply(200,{source:'gateway',scene,...data})
}

export default {
  /** @param {Request} request @param {Env} env */
  async fetch(request,env) {
    try { return await handle(request,env) }
    catch {
      return Response.json({source:'local'},{status:503,headers:{'Cache-Control':'no-store','Access-Control-Allow-Origin':client}})
    }
  }
}
