import { action, floors, nights, shortest, start, visit } from './route.js'
import { makePainter, portrait, step } from './art.js'

const $ = id => document.getElementById(id)
const url = new URL(location.href)
const options = url.searchParams
let sv = options.get('lang') === 'sv'
let night = ['1','2','3'].indexOf(options.get('night'))
if (night < 0) night = 0
const say = (en,se) => sv ? se : en
const story = () => say('Lantern Night', 'Lyktkväll')
const level = f => say('floor ', 'våning ') + f
const people = list => list.map(p => p.name).join(say(' and ', ' och '))
const introductions = [
  ['Mum’s on the last ferry. Can we light all six floors so she sees us?', 'Mamma är på sista färjan. Kan vi tända på alla sex våningar så hon ser oss?'],
  ['The ferry crew saved us a seat yesterday. Let’s say thanks with eight lanterns!', 'Besättningen sparade en plats åt oss i går. Vi tackar med åtta lyktor!'],
  ['Mum’s steering tonight. Ten lanterns for her first trip as captain!', 'Mamma styr i kväll. Tio lyktor på hennes första tur som kapten!']
]
const endings = [
  ['She saw us! Look, she’s waving. Even Miso’s waving his tail.', 'Hon såg oss! Titta, hon vinkar. Till och med Miso vinkar med svansen.'],
  ['They lit up the ferry for us. I think that means “you’re welcome”.', 'De tände hela färjan för oss. Jag tror att det betyder ”varsågod”.'],
  ['That’s Mum at the wheel. Wait… she’s made a heart with the lights!', 'Där är mamma vid rodret. Vänta… hon har gjort ett hjärta av ljusen!']
]
const lines = [
  ['Miso’s been by the door since lunchtime.', 'Miso har väntat vid dörren sedan lunch.'],
  ['I saved the last cinnamon bun for Mum.', 'Jag sparade sista kanelbullen åt mamma.'],
  ['We’ve turned the office lights off. Can you see my lantern?', 'Vi släckte på kontoret. Ser du min lykta?'],
  ['The tomatoes have little golden shadows!', 'Tomaterna får små skuggor av guld!'],
  ['I’ve put mine in the window. It looks like a tiny sun.', 'Min står i fönstret. Den ser ut som en liten sol.'],
  ['I can see the whole harbour from here!', 'Jag ser hela hamnen härifrån!']
]
const extras = [
  ['Miso keeps chasing the little spot of light.', 'Miso jagar ljusfläcken hela tiden.'],
  ['They’ve drawn a ferry in the icing!', 'De har ritat en färja i glasyren!'],
  ['The shop windows make two lanterns look like four.', 'I skyltfönstret blir två lyktor fyra.'],
  ['Something’s glowing in the lemon tree.', 'Det lyser i citronträdet.'],
  ['We’re waving with both hands up here!', 'Här uppe vinkar vi med båda händerna!'],
  ['I can read the name on the bow. It’s M/S Miso!', 'Jag kan läsa namnet i fören. M/S Miso!']
]
let state = start(night), target = shortest(state), trip, landing = 0
const history = []
const seats = [...$('seats').children]
const finished = () => state.lit.length === state.total
const stars = () => state.distance === target ? 3 : state.distance <= target + 4 ? 2 : 1
const best = () => say('Shortest route ', 'Kortaste väg ') + target
const travelled = () => state.distance + (state.distance === 1 ? say(' floor travelled', ' våning åkt') : say(' floors travelled', ' våningar åkta'))
const count = () => state.lit.length + '/' + state.total
const progress = () => count() + say(' lanterns lit', ' lyktor tända')
const challenge = () => {
  const link = new URL('.', url)
  if (sv) link.searchParams.set('lang', 'sv')
  if (night) link.searchParams.set('night', night + 1)
  return link.href
}

const paint = makePainter($('sky'), document.createElement('canvas'))
const reduced = matchMedia('(prefers-reduced-motion: reduce)')
const quiet = $('motion')
quiet.checked = reduced.matches
let geometry, clock = 0, last = 0, frame
function draw() {
  if (geometry) paint(geometry, state, clock, trip, clock - landing, quiet.checked)
}
function resize() {
  const view = $('view').getBoundingClientRect()
  const main = document.querySelector('main').getBoundingClientRect()
  const scale = Math.min(view.width/238, view.height/296, 3.75)
  const w = Math.ceil(main.width/scale), h = Math.ceil(main.height/scale)
  const sx = main.width/w, sy = main.height/h
  const x = Math.round((view.x-main.x+view.width/2)/sx)
  const y = Math.round((view.y-main.y+view.height/2)/sy)+105
  geometry = {w,h,x,y}
  const style = $('stops').style
  style.left = (x-81)*sx+main.x-view.x + 'px'
  style.top = (y-6*step)*sy+main.y-view.y + 'px'
  style.width = 195*sx + 'px'
  style.height = 6*step*sy + 'px'
  draw()
}
const observer = new ResizeObserver(resize)
observer.observe($('view'))
observer.observe(document.querySelector('main'))

// A short, damped lift bell and the two reeds of the boat horn. Opt in only.
let sound
function ring(boat=false) {
  if (!sound || $('sound').getAttribute('aria-pressed') !== 'true') return
  const now = sound.currentTime
  for (const frequency of boat ? [153,191] : [846,2012]) {
    const source = sound.createOscillator(), gain = sound.createGain()
    source.frequency.value = frequency
    source.type = boat ? 'triangle' : 'sine'
    const duration = boat ? 1.4 : .56
    gain.gain.setValueAtTime(0,now)
    gain.gain.linearRampToValueAtTime(frequency > 1800 ? .018 : .073,now + (boat ? .14 : .008))
    gain.gain.exponentialRampToValueAtTime(.0001,now+duration)
    source.connect(gain).connect(sound.destination)
    source.start(now)
    source.stop(now+duration)
  }
}
$('sound').onclick = async () => {
  const on = $('sound').getAttribute('aria-pressed') !== 'true'
  try {
    sound ??= new AudioContext()
    if (on) await sound.resume()
    $('sound').setAttribute('aria-pressed',String(on))
    if (on) ring()
    else await sound.suspend()
  } catch { $('news').textContent = say('Sound unavailable.', 'Ljud saknas.') }
}

const stops = floors.map(f => {
  const button = document.createElement('button')
  button.type = 'button'
  button.dataset.floor = f
  const waiting = document.createElement('span'), number = document.createElement('span')
  waiting.className = 'wait'
  number.className = 'number'
  number.textContent = f
  button.append(waiting,number)
  button.onclick = () => go(f)
  $('stops').append(button)
  return button
})

function showStop(button,i) {
  const floor = floors[i], move = action(state,floor)
  const queue = state.waiting.filter(p => p.from === floor)
  const drop = state.riders.filter(p => p.to === floor)
  const label = [say('Floor ', 'Våning ') + floor]
  if (floor === state.floor) label.push(say('Lift here', 'Hissen är här'))
  if (drop.length) label.push(say('Drop off ', 'Släpp av ') + people(drop))
  if (queue.length) {
    const spaces = 2 - state.riders.length + drop.length
    queue.forEach((p,index) => {
      const verb = index < spaces ? say('Pick up ', 'Hämta ') : say('Still waiting, ', 'Får vänta, ')
      label.push(verb + p.name + say(' to ', ' till ') + level(p.to))
    })
  }
  if (!queue.length && !drop.length) label.push(say('No requests', 'Inga resenärer'))
  button.className = 'stop ' + move
  button.setAttribute('aria-label',label.join('. '))
  button.setAttribute('aria-disabled',String(!move))
  button.setAttribute('aria-current',String(floor === state.floor))
  button.firstChild.replaceChildren(...queue.map(p => {
    const badge = document.createElement('span')
    badge.textContent = (p.to > floor ? '↑' : '↓') + p.to
    return badge
  }))
}

function showSeat(button,person,pickup) {
  button.replaceChildren()
  button.className = pickup ? 'pick' : 'drop'
  button.onclick = null
  button.removeAttribute('aria-label')
  button.disabled = !person
  if (!person) {
    button.className = 'empty'
    button.textContent = say('Free space', 'Ledig plats')
    return
  }
  const floor = pickup ? person.from : person.to
  const face = document.createElement('canvas')
  face.width = face.height = 18
  face.setAttribute('aria-hidden','true')
  portrait(face,person.id)
  const name = document.createElement('span'), destination = document.createElement('span')
  name.textContent = person.name
  destination.className = 'destination'
  destination.textContent = (floor > state.floor ? '↑' : '↓') + floor
  button.append(face,name,destination)
  const label = pickup ? say('Pick up ', 'Hämta ') + person.name + say(' on ', ' på ') :
    say('Take ', 'Kör ') + person.name + say(' to ', ' till ')
  button.setAttribute('aria-label',label + level(floor))
  button.onclick = () => go(floor)
}

function narrative() {
  if (finished()) return ['Alva', say(...endings[night])]
  if (!history.length) return ['Alva', say(...introductions[night])]
  const previous = history.at(-1)
  const passengers = state.lit.slice(previous.lit.length)
  if (!passengers.length) {
    const first = state.riders.find(p => p.from === state.floor)
    return [first.name, say('Room for one more lantern? I’m going to floor ', 'Plats för en lykta till? Jag ska till våning ')+first.to+'.']
  }
  const double = state.lit.filter(p => p.to === state.floor).length > 1
  return [passengers[0].name, say(...(double ? extras : lines)[state.floor])]
}

function render(announce=true) {
  const done = finished()
  const wasFocused = seats.includes(document.activeElement)
  stops.forEach(showStop)
  // Hide only the buttons when the boat arrives, never the scenery.
  $('stops').hidden = done
  $('count').textContent = count()
  $('count').parentNode.setAttribute('aria-label',progress())
  $('distance').textContent = state.distance
  $('distance').parentNode.setAttribute('aria-label',travelled())
  const [name,quote] = narrative()
  const speaker = document.createElement('strong')
  speaker.textContent = name
  $('quote').replaceChildren(speaker, say('  “','  ”') + quote + '”')
  $('rides').hidden = $('undo').hidden = $('tower').hidden = done
  $('ending').hidden = $('again').hidden = $('next').hidden = !done
  $('undo').setAttribute('aria-disabled',String(!history.length))
  const status = [level(state.floor), progress(), name + '. ' + quote]
  if (done) {
    const award = $('award')
    const result = '★'.repeat(stars()) + '☆'.repeat(3-stars())
    award.textContent = result + ' · ' + travelled() + ' · ' + best()
    award.setAttribute('aria-label', stars()+say(' of 3 stars. ', ' av 3 stjärnor. ')+travelled()+'. '+best())
    if (announce) award.focus({preventScroll:true})
  } else {
    const pickup = !state.riders.length
    const list = pickup ? state.waiting.filter((p,i,all) => all.findIndex(r=>r.from===p.from)===i) : state.riders
    $('instruction').textContent = pickup ? say('Lift empty. Choose a pick-up floor.', 'Tom hiss. Välj var du vill hämta.') :
      say('In the lift · Tap a destination', 'I hissen · Tryck på ett våningsnummer')
    seats.forEach((button,i) => showSeat(button,list[i],pickup))
    if (wasFocused && seats[1].disabled) seats[0].focus({preventScroll:true})
    if (pickup) status.push($('instruction').textContent)
    else status.push(say('In the lift. ', 'I hissen. ') + state.riders.map(p=>p.name + ' ' + level(p.to)).join(', '))
  }
  if (announce) $('news').textContent = status.join('. ')
  draw()
}
function arrive() {
  const next = visit(state,trip.to)
  history.push(state)
  state = next
  trip = null
  landing = clock
  render()
  ring(finished())
}
function animate(now) {
  frame = 0
  if (document.hidden || quiet.checked) return
  const dt = now-last
  if (dt>=40 || trip) {
    last = now
    clock += Math.min(dt/1000,.1)
    if (trip) {
      const t = Math.min(1,(clock-trip.began)/trip.duration)
      trip.t = t*t*(3-2*t)
      if (t===1) arrive()
    }
    draw()
  }
  frame = requestAnimationFrame(animate)
}
function motion() {
  cancelAnimationFrame(frame)
  last = performance.now()
  if (quiet.checked && trip) arrive()
  draw()
  if (!document.hidden && !quiet.checked) frame = requestAnimationFrame(animate)
}
document.addEventListener('visibilitychange',motion)
quiet.onchange = motion
reduced.addEventListener('change',()=>{ quiet.checked = reduced.matches; motion() })
function go(floor) {
  if (trip || finished()) return
  if (!action(state,floor)) {
    const message = state.waiting.some(p=>p.from===floor) ? say('Lift full. Drop someone off first.', 'Full hiss. Släpp av någon först.') :
      say('No stop here. Try a highlighted floor.', 'Inget stopp här. Välj en markerad våning.')
    $('news').textContent = $('instruction').textContent = message
    return
  }
  trip = { to: floor, t: 0, began: clock, duration: .26+.105*Math.abs(state.floor-floor) }
  if (quiet.checked) arrive()
}
$('undo').onclick = () => {
  if (!history.length || trip) return
  state = history.pop()
  landing = -10
  render()
}
function restart(next) {
  night = next
  trip = null
  state = start(night)
  target = shortest(state)
  history.length = 0
  landing = -10
  translate()
  window.history.replaceState(null, '', challenge())
  seats[0].focus({preventScroll:true})
  $('news').textContent = $('quote').textContent
}
$('again').onclick = () => restart(night)
$('next').onclick = () => restart((night+1)%nights)
$('help').onclick = () => $('guide').showModal()
document.addEventListener('keydown',e => {
  if ($('guide').open || $('send').open || !$('keys').checked || e.defaultPrevented ||
      e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || e.repeat) return
  if (/^[0-5]$/.test(e.key)) { e.preventDefault(); go(Number(e.key)) }
})

function translate() {
  document.documentElement.lang = sv ? 'sv' : 'en-GB'
  document.title = story() + ' · Floor Stories'
  $('title').textContent = story() + (night ? ' ' + (night+1) : '')
  $('language').textContent = sv ? 'EN' : 'SV'
  $('language').lang = sv ? 'en-GB' : 'sv'
  $('language').setAttribute('aria-label',say('Spela på svenska','Play in English'))
  $('sound').setAttribute('aria-label',say('Sound effects','Ljudeffekter'))
  $('share').setAttribute('aria-label',say('Share this story','Dela berättelsen'))
  $('stops').setAttribute('aria-label',say('Lift buttons', 'Hissknappar'))
  $('undo').lastElementChild.textContent = say('Undo','Ångra')
  $('tower').textContent = say('Run this tower →','Sköt huset (EN) →')
  $('tomorrow').textContent = say('Take over the tower →','Ta över huset (engelska) →')
  $('again').textContent = say('Play again','Spela igen')
  $('next').textContent = night === nights-1 ? say('First night →','Första kvällen →') : say('Next night →','Nästa kväll →')
  $('how').textContent = say('How to play','Så spelar du')
  $('help').setAttribute('aria-label',$('how').textContent)
  $('rules').textContent = say(
    'Take each neighbour to their floor to light a lantern. Gold buttons show destinations. Mint buttons offer pick-ups. The little arrows show where waiting neighbours want to go. The lift takes two. Everyone gets on and off automatically.',
    'Kör grannarna till rätt våning för att tända lyktorna. Gula knappar visar resmål. Gröna knappar visar var du kan hämta fler. Små pilar visar vart de väntande vill åka. Två får plats. Alla kliver på och av själva.')
  $('medals').textContent = say(
    'Earn three stars by travelling just '+target+' floors. Up to '+(target+4)+' earns two. Finish at any pace for one. The ferry waits!',
    'Åk bara '+target+' våningar för tre stjärnor. Upp till '+(target+4)+' ger två. Tänd alla lyktor för en stjärna. Färjan väntar!')
  quiet.nextElementSibling.textContent = say('Reduce motion','Minska rörelser')
  $('keys').nextElementSibling.textContent = say('Keyboard shortcuts (0–5)', 'Kortkommandon (0–5)')
  $('saving').textContent = say(
    'Reload to start the night again. Run this tower opens the full building game in a separate save on this device.',
    'Ladda om för att börja om. Sköt huset öppnar hela byggspelet på engelska. Det sparas separat på den här enheten.')
  $('back').textContent = say('Back to the lift','Tillbaka till hissen')
  $('shareTitle').textContent = say('Share this night','Dela den här kvällen')
  $('shareLabel').textContent = say('Your friends start with their own lift.', 'Dina vänner får en egen hiss.')
  $('copy').textContent = say('Copy link','Kopiera länk')
  $('close').textContent = say('Close','Stäng')
  render(false)
}
$('language').onclick = () => {
  sv = !sv
  translate()
  window.history.replaceState(null, '', challenge())
}
$('share').onclick = async () => {
  const link = challenge()
  const invite = finished() ?
    say('I lit the tower in '+state.distance+' floors. Can you beat my route?', 'Jag tände huset på '+state.distance+' våningar. Kan du slå mig?') :
    say('Light the windows for the last ferry!', 'Tänd fönstren för sista färjan!')
  if (navigator.share) {
    try { await navigator.share({ title: document.title, text: invite, url: link }); return }
    catch (error) { if (error.name === 'AbortError') return }
  }
  $('link').value = link
  $('copied').textContent = ''
  $('send').showModal()
  $('link').select()
}
$('copy').onclick = async () => {
  try {
    await navigator.clipboard.writeText($('link').value)
    $('copied').textContent = say('Link copied.', 'Länken är kopierad.')
  } catch {
    $('link').select()
    $('copied').textContent = say('Select and copy the link above.', 'Markera och kopiera länken ovan.')
  }
}
translate()
resize()
motion()
if ('serviceWorker' in navigator) navigator.serviceWorker.register('./sw.js',{updateViaCache:'none'}).catch(()=>{})
