import test from 'node:test'
import assert from 'node:assert/strict'
import { action, floors, nights, shortest, start, visit } from '../web/play/route.js'

for (let night=0; night<nights; night++) {
  test('Every lift choice on night ' + (night+1) + ' can finish', () => {
    const initial = start(night)
    let best = Infinity, wins = 0
    function explore(state) {
      const passengers = [...state.waiting,...state.lit,...state.riders]
      assert.equal(new Set(passengers.map(p => p.id)).size, state.total)
      assert.equal(passengers.length, state.total)
      assert.ok(state.riders.length <= 2)
      assert.equal(visit(state,state.floor), state)
      if (state.total === state.lit.length) {
        assert.equal(new Set(state.lit.map(p=>p.to)).size, 6)
        best = Math.min(best, state.distance)
        wins++
        return
      }
      const choices = floors.filter(f => action(state,f))
      assert.ok(choices.length)
      for (const f of choices) {
        const next = visit(state,f)
        assert.ok(next.distance > state.distance)
        assert.ok(state.waiting.length > next.waiting.length || state.lit.length < next.lit.length)
        explore(next)
      }
    }
    explore(initial)
    assert.ok(wins > 1)
    assert.equal(best,[10,14,15][night])
    assert.equal(shortest(initial),best)
  })
}
