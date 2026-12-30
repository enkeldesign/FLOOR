import { test } from 'node:test'
import assert from 'node:assert/strict'
import { moments } from '../web/wwwroot/moments.js'
import { pickMoment, storyteller } from '../web/wwwroot/voices.js'

const base = {
  id: 1, day: 1, minute: 390, floor: 7, role: 'Home', topic: 'commute',
  destinationFloor: 4, wait: 17, peer: 'Kim', clerk: 'Sven', friend: '', regular: 'Malte',
  customer: 0, regularIndex: 0, cafe: 2, library: 3, garden: 4, shop: 7, junction: 4
}
const chat = (overrides = {}, turn = 0) => pickMoment({ ...base, ...overrides }, turn)
const hook = reply => reply.key || reply.scene.split(':')[0]

test('a regular and an employee know each other, and each visitor has a different story', () => {
  const teller = chat({ role: 'Shop', topic: 'shop' })
  const visitor = chat({ role: 'Shop', topic: 'visit' })
  assert.match(teller.opening, /wind-up bird.*Malte.*shop on floor 7/)
  assert.match(visitor.opening, /wind-up bird.*shop on floor 7.*Sven/)
  assert.equal(visitor.question, 'Who’s the bird for?')
  assert.match(visitor.wish, /My dad/)
  assert.equal(visitor.scene, chat({ role: 'Shop', topic: 'visit', floor: 9, clerk: 'Asha' }).scene)
  for (const role of ['Shop', 'Cafe']) {
    const stories = [0,1,2,3,4].map(customer => chat({ role, topic: 'visit', customer, regularIndex: 3 }))
    assert.equal(new Set(stories.map(hook)).size, 5)
    for (const story of stories) assert.match(story.opening, role === 'Cafe' ? /café/ : /shop/)
  }
})

test('personal follow-ups use local friendships, current events, timing and actual amenities', () => {
  assert.equal(hook(chat({ metToday: true, friend: 'Lo' })), 'first')
  assert.notEqual(hook(chat({ friend: 'Lo', minute: 1070 })), 'supper')
  assert.equal(hook(chat({ tonight: 'Postcards', friend: 'Lo' })), 'post')
  assert.notEqual(hook(chat({ tonight: 'Postcards' })), 'post')
  assert.equal(hook(chat({ tonight: 'Lanterns' })), 'lantern')
  assert.equal(hook(chat({ topic: 'lanterns' })), 'glow')
  assert.match(chat({ topic: 'stairs', destinationFloor: 0 }).opening, /to the lobby/)
  assert.match(chat({ topic: 'queue', friend: 'Lo', metToday: true }).opening, /waiting 17 minutes/)
  assert.notEqual(hook(chat({ topic: 'flex', id: 8 })), hook(chat({ topic: 'flex', id: 13 })))
  assert.equal(hook(chat({ topic: 'noise' })), 'chairs')
  assert.equal(hook(chat({ topic: 'quiet' })), 'clock')
  const sparse = { cafe: 0, shop: 0, library: 0, garden: 0, junction: 0, peer: '', friend: '', minute: 1330 }
  for (let turn = 0; turn < 16; turn++)
    assert.doesNotMatch(chat(sparse, turn).opening, /café|shop|library|garden|sky lobby|tonight|undefined/)
})

test('all authored exchanges can play offline, with a specific question and no unfilled slots', () => {
  const seen = new Set()
  for (const topic of ['home','commute','noise','quiet','flex','shifts','office','queue','stairs','stay',
    'linen','lanterns','postcard','read','garden','visit','shop','cafe']) {
    for (const extra of [{role:'Shop'}, {role:'Cafe'}, {friend:'Lo',metToday:true,tonight:'Postcards'}, {tonight:'Lanterns'}]) {
      for (let i=0; i<20; i++) {
        if (topic === 'visit' && !extra.role) continue
        const result = chat({ topic, ...extra }, i)
        if (result.key) assert.equal(result.key, 'supper')
        else assert.match(result.scene, /^[a-z]{3,10}:[0-3]:[0-5]:[0-2]$/)
        assert.doesNotMatch(Object.values(result).join(' '), /[{}]|undefined|\bAI\b|Gemma|your day better/i)
        assert.match(result.question, /\?$/)
        assert.ok(result.line.length && result.wish.length && result.line !== result.wish)
        seen.add(hook(result))
      }
    }
  }
  assert.deepEqual([...seen].sort(), Object.keys(moments).sort())
})

test('jobs and household support get a local exchange grounded in both addresses', () => {
  const local = chat({ homeFloor: 8, workFloor: 2, topic: 'office' })
  assert.match(local.opening, /floor 2/)
  assert.match(local.line, /floor 8/)
  assert.equal(local.scene, undefined)
  assert.match(chat({ homeFloor: 3, workFloor: 3, topic: 'cafe' }).opening, /same landing/)
  assert.match(chat({ support: 5 }).opening, /bills/)
  assert.match(chat({ seeking: true, topic: 'home' }).line, /No shift/)
  for (let i = 1; i < 10; i++) assert.notEqual(hook(chat({ topic: 'home', seeking: true }, i)), 'mending')
  assert.equal(hook(chat({ seeking: true, topic: 'queue' })), 'queue')
})

test('evening friends and co-workers rotate stories across the tower, including local place names', () => {
  const tell = storyteller()
  const crowd = Array.from({length: 16}, (_, i) => tell({ ...base, id: i + 1, role: 'Office',
    topic: 'flex', minute: 1070, place: 'Sund Films', friend: 'Lo', peer: 'Ali' }))
  assert.equal(new Set(crowd.map(hook)).size, crowd.length)
  assert.ok(crowd.some(s => s.opening.includes('Sund Films')))
  assert.ok(crowd.some(s => s.scene))
  for (const story of crowd) {
    assert.doesNotMatch(Object.values(story).join(' '), /potato|soup|toast|undefined|[{}]/i)
    assert.match(story.question, /\?$/)
    if (story.scene) assert.match(story.scene, /^[a-z]{3,10}:[0-3]:[0-5]:[0-2]$/)
  }
  const sparse = storyteller()
  const lines = Array.from({length: 8}, () => sparse({ ...base, cafe: 0, library: 0, shop: 0, garden: 0, junction: 0, peer: '', minute: 1350 }))
  assert.equal(new Set(lines.map(hook)).size, 5)
  for (const s of lines) assert.doesNotMatch(s.opening, /café|shop|library|garden|tonight|undefined/)
})

test('personal setbacks always take precedence and never become remote scenes', () => {
  const tell = storyteller()
  for (const kind of ['lift','queue','ride','noise','rest','drill','fair','company','start']) {
    const lines = Array.from({ length: 2 }, () => tell({ ...base, issue: {kind}, topic:'trouble',
      friend:'Lo', metToday:true, seeking:true, support:100, tonight:'Postcards' }))
    assert.notEqual(lines[0].opening, lines[1].opening)
    for (const s of lines) {
      assert.equal(s.scene, undefined)
      assert.ok(s.key.startsWith(kind))
      assert.doesNotMatch(Object.values(s).join(' '), /undefined|[{}]|upgrade|soundproof|schedule|click|supper/i)
    }
  }
})
