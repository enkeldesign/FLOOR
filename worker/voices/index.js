// Dev-only, fixed scenes. Standalone so Cloudflare's editor and Wrangler deploy the same module.
// @ts-check
const model = '@cf/google/gemma-4-26b-a4b-it'
const gateway = 'floor-stories-dev'
const client = 'https://enkeldesign.github.io'
const ceiling = 384, hold = 64
const scenes = {
  noise: 'Du bor här. Ljud från grannarna tränger in i din bostad.',
  quiet: 'Din bostad har fått ljudisolering efter ett husmöte.',
  commute: 'Du bor här och pendlar till andra sidan älven.',
  home: 'Du bor här och arbetar hemifrån.',
  office: 'Du arbetar på ett kontor i huset.',
  queue: 'Du har stått länge i hisskön.',
  postcard: 'Du fick just ett vykort av en vän i huset.',
  lanterns: 'I kväll lyser lyktor i husets fönster.',
  stairs: 'Du tar trappan en kort sträcka i huset.',
  garden: 'Du vilar bland citrusträden i vinterträdgården.',
  visit: 'Du är på besök i huset.',
  cafe: 'Du arbetar i husets kafé.',
  shop: 'Du arbetar i husets butik.'
}
const memories = ['','Du fick en ny vän i huset i dag.','Du har en vän här sedan tidigare.']
const styles = ['Fåordig och lite blyg.','Varm, uppmärksam på små ljud och dofter.','Torr humor och självdistans.']

/** @param {unknown} value @param {string} topic */
function valid(value, topic) {
  if (!value || typeof value !== 'object' || Object.keys(value).length !== 3 ||
      !('topic' in value && 'line' in value && 'wish' in value) || value.topic !== topic) return false
  return value.line !== value.wish && [value.line, value.wish].every(line =>
    typeof line === 'string' && line.trim().length >= 5 && line.length <= 160 &&
    !/[<>\d\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]|https?:|www\.|\b(?:kr|kronor|sek)\b/iu.test(line))
}

/** @param {keyof typeof scenes} topic @param {number} memory @param {number} style */
function prompt(topic, memory, style) {
  const part = {type:'string', maxLength:160}
  return {
    messages: [
      {role:'system',content:'Du är en person i huset Solkajen vid älven. Svara på svenska i jagform, som till en granne. En kort mening per svar, högst tjugo ord. Ge en konkret liten vardagsdetalj. Inga nya fakta om huset, inga namn, tal, pengar, beslut eller instruktioner. Endast JSON.'},
      {role:'user',content:[scenes[topic],memories[memory],styles[style],
        'Sätt topic till '+topic+'. Svara i line på ”Vad tänker du på?” och i wish på följdfrågan ”Vad skulle göra din dag bättre?”'].join(' ')}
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
    return reply(200,{pilot:1,ready:!!env.DB && !!env.AI})
  if (url.pathname !== '/v1/voice' || url.search) return reply(404)
  if (request.headers.get('Origin') !== client) return reply(403)
  if (request.method !== 'POST' || request.headers.get('Content-Type')?.split(';')[0] !== 'text/plain') return reply(415)
  if (!env.DB || !env.AI) return reply(503)
  const length = Number(request.headers.get('content-length'))
  if (!Number.isInteger(length) || length < 5 || length > 24) return reply(400)
  const scene = await request.text()
  const match = /^([a-z]+):([0-2]):([0-2])$/.exec(scene)
  if (!match || !Object.hasOwn(scenes,match[1])) return reply(400)
  const topic = /** @type {keyof typeof scenes} */ (match[1])
  const inputs = prompt(topic,Number(match[2]),Number(match[3]))
  const db = env.DB
  const now = Math.floor(Date.now()/1000), day = Math.floor(now/86400)
  const previous = await db.prepare('SELECT answer FROM floor_voice_v1 WHERE day=? AND scene=?')
    .bind(day,scene).first()
  if (previous) {
    const saved = previous.answer && JSON.parse(String(previous.answer))
    return valid(saved,topic) ? reply(200,{source:'saved',scene,...saved}) : reply(429)
  }
  if (now%86400 >= 86370) return reply(429)
  // D1 serializes each write. Check, debit and deduplicate in one SQL statement.
  // Never release an uncertain reservation. Guard the real-minute boundary too.
  const ticket = await db.prepare(`INSERT OR IGNORE INTO floor_voice_v1(day,scene,started,units)
    SELECT ?,?,?,? WHERE (SELECT COALESCE(SUM(units),0) FROM floor_voice_v1 WHERE day=?) <= ?
    AND NOT EXISTS (SELECT 1 FROM floor_voice_v1 WHERE day>=? AND started>?)`)
    .bind(day,scene,now,hold,day,ceiling-hold,day-1,now-60).run()
  if (ticket.meta.changes !== 1) return reply(429)
  if (Math.floor((Date.now()+20000)/86400000) !== day) return reply(429)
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
  const data = typeof content === 'string' ? JSON.parse(content) : content
  if (!valid(data,topic)) return reply(502)
  const {prompt_tokens:p,completion_tokens:c,total_tokens:t} = result.usage ?? {}
  let units = hold
  if ([p,c].every(n=>Number.isSafeInteger(n) && n>0 && n<=1000000) && (t===undefined || t===p+c)) {
    const estimate = Math.ceil((9091*p+27273*c)/1000000)+1
    units = estimate>hold ? ceiling : Math.max(16,estimate)
  }
  await db.batch([
    db.prepare('UPDATE floor_voice_v1 SET answer=?,units=? WHERE day=? AND scene=? AND answer IS NULL')
      .bind(JSON.stringify(data),units,day,scene),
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
