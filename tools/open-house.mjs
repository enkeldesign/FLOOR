// Build the public, disposable visit from an empty plot in the published game.
// No personal save, fixture edits, network or special simulation commands.
import assert from 'node:assert/strict'
import { mkdirSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { pathToFileURL } from 'node:url'

const root = resolve(process.argv[2])
const { dotnet } = await import(pathToFileURL(resolve(root, '_framework/dotnet.js')))
const runtime = await dotnet.create()
let buttons = []
runtime.setModuleImports('floor', {
  controls(json) { buttons = JSON.parse(json) },
  paint() {}, announce() {}
})
const player = (await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)).Floor.Web.Player
const frame = (time = 0) => player.Render(time, 393, 852, false)
function choose(...actions) {
  for (const action of actions) {
    frame()
    const button = buttons.find(({ id }) => action instanceof RegExp ? action.test(id) : action === id)
    assert.ok(button, 'Missing action ' + action)
    player.Invoke(button.id)
  }
}
function advance(ticks) {
  for (let i = 0; i < ticks; i++) frame(.25)
}

player.Start('', true)
choose('lobby', 'build-4', 'build-5', 'build-2', 'build-3', 'speed', 'speed')
// A profitable corner shop, café, home and office finance the upper floors.
// At 12× each frame advances twelve minutes.
advance(54 * 120)
for (let i = 0; i < 5; i++) choose('tab-5', 'plan-' + i, 'unlock-' + i)
choose('tab-1', 'lift', 'upgrade', 'tab-0', 'catalogue', 'build-8', 'build-7')
// The fifth floor has two wings of the same firm above two distinct flats.
choose('catalogue', 'build-2', 'build-2', 'build-3', 'build-3')
for (let i = 6; i <= 8; i++) choose(i === 6 ? 'build-6' : 'build-2', i === 6 ? 'build-4' : 'build-3')
choose('post', /^post-1-.*-b$/, /^sign-post-/, 'tab-0')
choose('build-2', 'build-3', 'build-2', 'build-3')
choose('post', /^post-2-.*-a$/, /^sign-post-/, 'tab-0')
choose('build-6', 'build-5', 'build-6', 'build-2', 'tab-1', 'express')
advance(58)
choose('tab-4')
const house = JSON.parse(player.Describe())
assert.equal(house.rooms.length, 24)
assert.ok(player.IsProposal())
const file = player.ExportFile()
assert.equal(JSON.parse(player.InspectFile(file)).save, player.Save())
writeFileSync(resolve(root, 'open-house.json'), file + '\n')
console.log('Open house', house.time, house.people.length, 'people.', house.alert)

// An optional visit two evenings into the full tower. Finish the first
// evening, then move the express stop overnight. No edited statistics.
choose('tab-1')
advance(22)
player.Invoke('zone-6')
advance(120)
const rush = JSON.parse(player.Describe())
const evening = rush.traffic.journeys[2]
console.log('Evening comparison', rush.time, evening)
assert.equal(evening.before.expressFrom, 4)
assert.equal(evening.after.expressFrom, 6)
assert.ok(evening.slower > 0 && evening.later.minutes > evening.earlier.minutes)
const visit = player.ExportFile()
assert.equal(JSON.parse(player.InspectFile(visit)).save, player.Save())
writeFileSync(resolve(root, 'rush.json'), visit + '\n')

// The morning after Lantern Night. Build the same ten rooms in play order.
// One rush-hour queue, enough cash for either lift investment, never both.
player.Start('', true)
choose('lobby', 'build-2', 'build-5', 'build-4', 'build-3', 'speed', 'speed')
advance(7 * 120)
choose('build-6', 'build-2', 'build-3', 'build-2', 'build-2', 'build-6')
advance(120 + 7)
const morning = JSON.parse(player.Describe())
assert.equal(morning.rooms.length, 10)
assert.equal(morning.time, '07:54')
assert.ok(morning.waiting >= 8 && morning.cash >= 4200 && morning.cash < 6600)
assert.equal(morning.lifts, 1)
assert.equal(morning.people[0].name, 'Alva Lind')
const firstShift = player.ExportFile()
assert.equal(JSON.parse(player.InspectFile(firstShift)).save, player.Save())
mkdirSync(resolve(root, 'quay'), {recursive: true})
writeFileSync(resolve(root, 'quay/morning.json'), firstShift + '\n')
console.log('After Lantern Night', morning.time, morning.people.length, 'people.', morning.waiting, 'waiting.')
