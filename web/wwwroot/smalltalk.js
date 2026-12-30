// These conversations use facts that stay on the device. Each is a small
// exchange with its own question, including when a stranger is just visiting.
const exchanges = {
  lift: [
    ['It’s the not knowing that gets me.', 'I stand there going over what I’ll say when I’m late.', 'What do you usually say?', 'The truth. It’s starting to sound like an excuse.'],
    ['I’ve started taking a book to the lift.', 'I finished a chapter standing up the other day.', 'Was it any good?', 'No idea. Every few lines I looked up to check the doors.'],
    ['I promised I’d ring when I got there.', 'I ended up making the call from the queue.', 'What did you tell them?', 'To start without me. I’m tired of being the last one through the door.'],
    ['I used to wave to people in the queue.', 'Now I’m counting how many are ahead of me.', 'What are you counting for?', 'Whether there’ll be room. I miss when I just saw faces.'],
    ['It’s eating into my breaks.', 'By the time I get there I’m thinking about the trip back.', 'What would you do with a proper break?', 'Sit down. Finish a crossword. Anything but watch those numbers.'],
    ['I’ve set my watch ten minutes fast.', 'The lift has already eaten up the difference.', 'Does it help at all?', 'Only if the car gets there before I start worrying.']
  ],
  queue: [
    ['I’ve been staring at the doors so hard', 'I can see the outline when I blink.', 'Are you in a hurry?', 'I wasn’t when I joined the queue.'],
    ['I was hoping to be there by now.', 'Every minute feels longer than the last.', 'What are you listening for?', 'The little bell. I keep thinking I’ve heard it.'],
    ['I’ve been standing here long enough', 'to read every label on my bag.', 'Anything interesting?', 'Apparently it’s hand wash only. I’d much rather be on my way.']
  ],
  ride: [
    ['I got there early this time.', 'I didn’t quite know what to do with myself.', 'Still worried?', 'Ask me after a few more trips like that one.'],
    ['I nearly missed it.', 'I wasn’t expecting the doors to open so soon.', 'Did you make it?', 'Yes. I’d love to be able to count on that tomorrow too.']
  ],
  noise: [
    ['I brought a pillow out to the sofa.', 'I could still hear every scrape.', 'Where’s it loudest?', 'Right by the wall. It seems to carry through the floor as well.'],
    ['I’m still awake when the neighbours turn in.', 'I know because I hear the very last footstep.', 'Can you get back to sleep?', 'Just as I’m drifting off, somebody gets up for a glass of water.'],
    ['I lost my place in the same paragraph six times.', 'There’s a thump that comes right through the wall.', 'Every night?', 'Often enough that I’m waiting for it on the quiet nights too.']
  ],
  rest: [
    ['I actually slept past my alarm.', 'I’d almost forgotten how that felt.', 'How was the night?', 'Quiet. I could do with a few more like it.'],
    ['I’ve put the bed back by the wall.', 'I can finally hear myself think.', 'Still tired?', 'A little. You don’t catch up on all that sleep in one go.']
  ],
  drill: [
    ['That fire drill threw my whole day out.', 'Nobody could hear the instructions.', 'What do you remember?', 'The stairwell was so full I couldn’t turn round.'],
    ['Everyone going out together was a bit much.', 'I lost sight of the person I’d come down with.', 'Did you find each other?', 'Outside, eventually. We were both looking in the wrong crowd.']
  ],
  fair: [
    ['I got caught in the middle of the fair.', 'Even the way to the doors was packed.', 'Did you stay long?', 'Much longer than I meant to. I miss the lobby when it’s just us.'],
    ['They had a stall right by the entrance.', 'I couldn’t get through with my bags.', 'What did you do?', 'Waited for a gap. I’d rather see a few familiar faces there next time.']
  ],
  company: [
    ['I don’t mind the lobby so much now.', 'There’s someone there I can wave to.', 'Even on busy days?', 'Especially then. One face I know makes the crowd feel smaller.'],
    ['I said hello first this morning.', 'It makes a difference knowing someone here.', 'How are you feeling?', 'Better. I’m still happiest when the lobby’s quiet.']
  ],
  start: [
    ['I keep checking the time.', 'Even before I get to the lift.', 'Why so early?', 'I’d like to have a few minutes to myself when I arrive.'],
    ['I’ve had a rough few days.', 'A smooth trip through those lift doors would be a start.', 'Where would you go?', 'Anywhere I could sit for a bit without worrying about getting back.']
  ]
}

function exchange(key, [opening, line, question, wish]) {
  return { key, opening, line, question, wish }
}

export function hearConcern(f, turn) {
  const kind = f.issue.kind
  const lines = exchanges[kind] || exchanges.start
  const i = (f.id + f.day + turn) % lines.length
  return exchange(kind + i, lines[i])
}

export function localStories(f) {
  const choices = []
  const add = (key, ...parts) => choices.push(exchange('local-' + key, parts))
  const { friend, peer, floor, place } = f
  if (friend) {
    add('paint', friend + ' wants to paint my portrait.', 'I’ve only got to sit still for ten minutes.', 'Why the worried face?', 'Last time I sat for ' + friend + ' I ended up holding a bowl of pears for an hour.')
    add('clue', friend + ' left me half a crossword.', 'All the down clues are for me.', 'Stuck on anything?', 'Four letters, goes up and down. We’re standing next to it and I still wrote “tide”.')
    add('duet', friend + ' and I are practising a duet.', 'So far we’ve managed the first bar.', 'What happens in the second?', 'We both go for the high part. Neither of us can reach it.')
    add('borrow', 'I lent ' + friend + ' a suitcase last month.', 'It came back with a sticker from Helsinki.', 'Going somewhere yourself?', 'I’m tempted. That case has seen more of the world than I have.')
  }
  if (peer) {
    add('photo', peer + ' has a picture of this building before we moved in.', 'You can see straight through floor ' + floor + '.', 'How can you tell it’s this place?', 'The clock across the river is in exactly the right spot.')
    add('whistle', 'I thought ' + peer + ' was whistling at me across the landing.', 'I waved. Rather grandly.', 'Were they?', 'It was the zip on my coat. I’ve been trying to make it do it again.')
  }
  if (place) {
    add('sign', 'Someone drew ' + place + ' on the back of an envelope.', 'Even got the lettering right.', 'Who drew it?', 'No signature. Just a little bicycle where the name should be.')
    add('wrong', 'Two people asked me the way to ' + place + ' today.', 'I said floor ' + floor + ' without even thinking.', 'Did they find it?', 'I walked them there. They turned out to be looking for each other.')
    if (f.role === 'Office') {
      add('club', 'We started a lunchtime club at ' + place + '.', 'Everyone brings one thing they know how to do.', 'What’s your speciality?', 'Getting a fitted sheet into a neat square. I’ve got a waiting list.')
      add('draw', 'The team at ' + place + ' drew our walk to work from memory.', 'Every single drawing has a dog in it.', 'The same dog?', 'We think so. Tomorrow we’re comparing notes on the collar.')
    }
    if (f.role === 'Cafe') add('piano', 'There’s a tune I only hear at ' + place + '.', 'I finally worked out where it comes from.', 'Where?', 'The grinder and the till. You need someone to order two coffees quite quickly.')
    if (f.role === 'Shop') add('display', 'Have you seen the window at ' + place + '?', 'There’s a tiny paper version of the tower in it.', 'How tiny?', 'You need a magnifying glass to see the shop window in the shop window.')
  }
  if (f.library) add('library', 'The library on floor ' + f.library + ' has a book full of little pencil marks.', 'Somebody underlined every mention of a lighthouse.', 'Any idea why?', 'I’m plotting them on a map. I think there’s a holiday in it.')
  if (f.garden) add('tomato', 'I’m keeping an eye on a tomato in the garden on floor ' + f.garden + '.', 'It’s nearly red.', 'Going to pick it?', 'I promised the first one to whoever remembers to water it. That rules me out.')
  if (f.cafe) add('chess', 'There’s a chess game going on at the café on floor ' + f.cafe + '.', 'People make a move as they pass.', 'Whose turn is it?', 'Black’s, according to the spoon. That’s how you tell.')
  if (f.shop) add('thread', 'I found a spool of green thread at the shop on floor ' + f.shop + '.', 'It’s exactly the colour of my old coat.', 'What needs mending?', 'A pocket. The amount of loose change in the lining will pay for the thread.')
  if (f.minute >= 300 && f.minute < 1140) {
    add('night', 'Tonight I’m going to find out who plays the trumpet across the river.', 'I’ve heard the same five notes every evening.', 'And if you find them?', 'I’ll ask them to play the rest. I’ve been humming the beginning for weeks.')
    add('parcel', 'I’ve got a parcel to open tonight.', 'My sister made me promise to wait until she calls.', 'What do you think it is?', 'It rattles. She says it didn’t when she posted it.')
  }
  add('post', 'There’s a postcard in the lobby addressed to “the tall house”.', 'Somehow it found us.', 'Who sent it?', 'Someone who used to live across the water. They wanted to know how tall we’d got.')
  add('dog', 'A little terrier followed me into the lobby.', 'It went straight for the lift button.', 'Could it reach?', 'Only just. I’ve seen grown-ups look less sure of where they’re going.')
  add('hat', 'I found a red hat on the landing on floor ' + floor + '.', 'I put it on the handle so someone would see it.', 'Is it still there?', 'No, but there’s a pair of matching gloves now.')
  return choices
}
