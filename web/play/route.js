// One lantern per neighbour. The order here is also the queue order.
export const names = ['Alva', 'Jamal', 'Lo', 'Inez', 'Sven', 'Asha', 'Liv', 'Kim', 'Malte', 'Noor']
const routes = [
  [[0, 1], [0, 4], [1, 3], [4, 2], [3, 5], [2, 0]],
  [[2, 1], [0, 3], [5, 0], [1, 4], [3, 1], [0, 2], [2, 5], [4, 3]],
  [[4, 2], [2, 5], [1, 0], [5, 1], [0, 2], [1, 4], [0, 5], [3, 4], [4, 3], [2, 1]]
]
export const nights = routes.length
export const floors = [5, 4, 3, 2, 1, 0]

function board(waiting, riders, floor) {
  const joining = waiting.filter(p => p.from === floor).slice(0, 2 - riders.length)
  return { waiting: waiting.filter(p => !joining.includes(p)), riders: riders.concat(joining) }
}

export function start(night) {
  const queue = routes[night].map(([from, to], id) => ({ id, from, to, name: names[id] }))
  return { ...board(queue, [], 0), floor: 0, distance: 0, lit: [], total: queue.length }
}

export function action(state, floor) {
  if (state.riders.some(p => p.to === floor)) return 'drop'
  if (state.waiting.some(p => p.from === floor) && state.riders.length < 2) return 'pick'
  return ''
}

export function visit(state, floor) {
  if (!action(state, floor)) return state
  const leaving = state.riders.filter(p => p.to === floor)
  const { waiting, riders } = board(state.waiting, state.riders.filter(p => p.to !== floor), floor)
  return {
    waiting, riders, floor, total: state.total, lit: state.lit.concat(leaving),
    distance: state.distance + Math.abs(state.floor - floor)
  }
}

// Each legal stop either boards or delivers at least one neighbour. No cycles.
// Use the exact shortest distance for medals, with no speed or timing penalty.
export function shortest(first) {
  const memo = new Map()
  function solve(state) {
    if (state.lit.length === state.total) return 0
    const key = [state.floor, ...state.riders.map(p => p.id), '-', ...state.waiting.map(p => p.id)].join(',')
    if (!memo.has(key)) {
      let cost = Infinity
      for (const floor of floors) {
        const next = visit(state, floor)
        if (next !== state) cost = Math.min(cost, Math.abs(state.floor - floor) + solve(next))
      }
      memo.set(key, cost)
    }
    return memo.get(key)
  }
  return solve(first)
}
