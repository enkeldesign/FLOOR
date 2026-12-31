# A day at Solkajen

**Design goal.** A player who spends two minutes watching should be able to point to a particular person, explain why they are waiting and choose something that will make tomorrow different. A player with sound off, motion reduced or the picture hidden should be able to answer the same questions.

## What we reused

The initial FLOOR repository held a one-paragraph README. The reference [ELEVEN](https://github.com/enkeldesign/eleven) describes an offline game. Its [engine decision](https://github.com/enkeldesign/eleven/blob/main/docs/adr/0001-engine-and-platform.md), [host](https://github.com/enkeldesign/eleven/blob/main/unity/README.md) and [package manifest](https://github.com/enkeldesign/eleven/blob/main/unity/Packages/manifest.json) give us a repeatable pattern.

| Area | FLOOR decision |
| --- | --- |
| Game | Keep one engine-free C# 9 library targeting .NET Standard 2.1, with integer time, portable arithmetic, deterministic tests and a local Unity package. |
| Unity | Reuse the thin code-created host pattern, Unity 6, Input System 1.20.0 and IMGUI. Add JSON serialization, UnityWebRequest, image conversion and an input fallback. No football packages. |
| Browser | Use a subpath-safe offline player and mobile browser smoke tests like ELEVEN. Share the game and drawing commands with Unity. Compile directly to .NET WebAssembly for an independent preview. |
| Delivery | Use GitHub Actions and a separate Pages project. Deploy only the already tested static build. Keep infrastructure delivery separate. |
| Network | The reviewed ELEVEN files and code searches did not establish a reusable signed API, Worker, Wrangler config, WebSocket client or DNS setup. FLOOR owns its credentials, routes, databases and bindings. No access to other games is needed. |

## The playable loop

The lobby opens at 06.30 with 12,000 kr before construction. A house has two bays per upper floor. Players can leave bays empty. Filling both on every floor unlocks expansion votes. No construction timer, adverts, random stock or check-in reward. Cash is paid immediately for work. Income and running costs settle at midnight. The first affordable tenant can be financed if rebuilding has left the player short of cash.

| Room | Build | Base rent per day | Upkeep | Reason to place it |
| --- | ---: | ---: | ---: | --- |
| Lobby | 1,600 | 0 | 110 | Starts the first lift and connects to the street |
| Home | 1,800 | 420 | 60 | Three initial residents, space for a fourth and up to four household budgets |
| Office | 2,200 | 670 | 130 | Seven initial commuters and one vacant desk |
| Shop | 1,500 | 110 | 70 | An attendant and customers, 26 kr per staffed sale |
| Café | 1,400 | 100 | 60 | 21 kr per staffed sale, seats and lunchtime traffic |
| Winter garden | 1,100 | 0 | 40 | Breaks, sound buffer and the final rating |
| Hotel | 2,600 | 0 | 180 | 225 kr per check-in. Hotels share nightly demand and need clean beds |
| Library | 1,300 | 0 | 55 | 15 kr grant per reader, quieter homes and a path to night school |

Construction timing, noise, location, staffing, customer savings and actual visits affect returns. See [building economics](../src/Floor.Simulation/Building.cs) and [daily routines](../src/Floor.Simulation/Neighbours.cs). One tick advances one game minute. A lift holds three or six people, plus two if the house chooses wider cars. At four floors and two shafts, lift B can run express from the lobby. Its first upper stop defaults to floor 4 and can move from floor 2 to the top. Keep a local service. Test the morning and evening separately. A poor express split can make a short journey take longer.

Stars record the best result at a daily close. Two leased rooms and a surplus earn two. Three tenant types with mean wait at most 12 minutes earn three. All four types, five floors, at least 1,200 kr net and at most eight minutes mean wait earn four. For five, reach eight floors with all types, a garden or library, at least 1,600 kr net and no more than six minutes mean wait. Hotels count towards the housing category.

### Lift journeys

A timetable applies to empty cars. Transfers first favours a passenger who has already boarded on this journey. A manual priority still wins, followed by calls at least 24 minutes old. Boarding at a stop respects queue order. Compare first-lift and connecting-lift waits separately. Each mean uses its own boarding count, so a transfer to stairs cannot dilute the average wait for a connecting lift. The daily ledger and star calculation still use waits per boarding.

[Journey clocks](../src/Floor.Simulation/Journeys.cs) run from departure to arrival at the final door on another floor. Walks to the shaft, queues at every stop, riding time and stairs all contribute. A closure, diversion or departure from the tower roster can abandon a trip. A second boarding extends the same trip. The floor with the longest mean journey uses the higher endpoint once per trip. Show its sample size.

Group trips by departure in the 05–11, 11–15, 15–21 and 21–05 periods. A trip remains pending until it ends, even across a shift, midnight or a reload. Each band retains its latest three periods. Compare the most recent two that ran in full with steady lift settings, have no open trips and saw at least three arrivals. A mixed or unfinished period leaves the last eligible comparison visible when available. Describe changes without assuming a single cause.

Keep the first completed trip per person in each period. Match the same active ID, origin door and destination door. Count faster, slower and unchanged trips. Open the largest setback, or the largest gain if nobody lost time, with a link to the current card. Keep the aggregate times of people who leave and drop their individual examples.

### Overnight visitors

The [quay forecast](../src/Floor.Simulation/Hotels.cs) cycles through seven nights with 2, 3, 4, 2, 5, 1 and 7 prospective guests. An office, a shop paired with a café, and a library or winter garden add one each, once per category. Tomorrow assumes the current mix. The forecast updates as the tower changes. Hotels and Laundry only affect capacity.

At 16:00, 18:00 and 20:00 the ferries bring demand up to one third, two thirds and then all of the current forecast, rounding up. Travellers without a place can try a later boat. Bookings go to the least booked ready hotels first, with ties rotating each night. A guest in transit holds a bed. The guest pays only on reaching the room before 22:00. The existing V10 schedule day and trip step retain bookings across reloads. Ferries honour journeys already under way in older saves, even when they exceed the new forecast.

## Development plans

The [six plans](../src/Floor.Simulation/Plans.cs) form three paths. Spend one idea on the first plan in a row and two on the second. Earn one per profitable day, up to nine in hand. Unlocking a design lets you place it from Build at its usual cost. Services apply across the tower.

| First plan | Second plan | Effect |
| --- | --- | --- |
| Quay hotel, 2 stars | Laundry, 3 stars | Guests travel in after 16.00, pay from their own savings and leave in the morning. Housekeeping reopens the rooms. Laundry raises capacity from three to four. |
| Library, 1 star | Night school, 2 stars | A library visit adds ten happiness. With night school, one or more visits yield one additional idea at midnight. |
| Sky lobby, 3 stars | Rush dispatch, 4 stars | Express passengers can change at the chosen boundary. During the afternoon rush idle lift B waits upstairs for the journey home. |

[Open house](../tools/open-house.mjs) plays the published WebAssembly from an empty plot during packaging. The result is a disposable visit with a real unresolved proposal. The player validates it through the ordinary transfer reader. The demo has no access to the browser’s save keys.

## Five ways the house remembers

1. **The queue.** Two people from different rooms can meet after a seven-minute wait. They retain each other's identity. At midnight the paper can carry their story. The benefit of a meeting never eliminates the transport cost.
2. **Personal timelines.** Each person has an ID, savings, happiness, origin, destination, job or home role, daily routine, current activity and up to three recent memories. A move, a friendship or an insulation decision can outlast the day. A person leaving currently ends their active record.
3. **House meeting.** The loudest eligible uninsulated home makes a specific request. Lining costs 650 kr. Recheck the room and funds at acceptance. Recalculate rent and record the actual residents' response.
4. **Flex and night controls.** Stagger office starts and finishes for 45 kr per full day. Shift changes apply on the next schedule. Spend 1,250 kr on controls to save up to 18 kr per business per full night. Compare actual daily energy and peak wait. Numbers are game abstractions.
5. **The Quay Times.** The midnight issue selects a real friendship, lift incident, sale count or journey total and prints the actual result and energy. The issue survives a restart. Optional future prose follows the [story contract](stories.md).

## My towers

On a personal link, name the first plot or pick up the last tower on this device. **My towers** pauses the clock for naming, manual saves, renaming or switching. Each slot contains an independent game and its own file backup. The old primary save stays in place. The active pointer is only a preference, so a failed read or stale tab cannot silently redirect a save. Quay and the unsaved visits are separate.

## City visits

The [city](../src/Floor.Simulation/City.cs) sends an architect, a fire inspector and a councillor in rotation. Once there are tenants, look in the lobby from noon on day one and every three days after that. Each invitation expires at the end of the following day. Review the terms and confirm either choice, or let the visit pass for free. Effects cover cash, happiness, rental rates and ideas. A witness keeps a memory. City proposals run alongside the neighbours’ votes.

## Homes, jobs and bills

[Community](../src/Floor.Simulation/Community.cs) keeps an arrival ID, household, front door and job separately. A job or a home can be across the river. Customers and overnight guests have a visit destination instead. Each new flat begins with a pair sharing costs and one independent tenant. Adults can pool bills or separate budgets in the same flat. Moving out of a shared household starts a separate budget. An empty flat earns no residential rent and welcomes new neighbours at 06:00.

A resident can take a vacant job, work from home or commute. Losing a home leaves local employment intact. Losing a job ends the shift and keeps the home. Passengers finish the leg already in progress. Anyone who loses their last connection leaves the active simulation. The directory keeps the last 48 departures with their original ID, day, address, savings, household, friend and latest memory. Reusing the bay never reuses their identity.

At 06:00 on the following day, people looking for work compare vacancies by journey and pay. Individual priorities weight distance, noise, company, affordability or career. Ties follow room order, with earlier arrivals choosing first. After two mornings without a vacancy they commute to an outside job. Noise and a friend’s presence influence where to spend a break. No assignments require daily player input.

[Livelihood](../src/Floor.Simulation/Livelihood.cs) accrues wages for time actually worked. Each minute earns hundredths of a krona, rounded down once at midnight. Offices pay 61, counters 34, housekeeping 90, working at home 54 and external employers 48. Employers fund wages independently of tower accounts. Shops and cafés remit actual staffed sales. Only visitors receive an outside spending allowance. Residents who lose a job or run short cut optional purchases first.

The midnight ledger uses current occupancy. Split each home’s earned rent among its residents in arrival order, with the final shares absorbing the integer remainder. Earlier office income from conversion stays separate. External housing costs 105 kr a day. Household members help cover one another’s rent and 78 kr of daily essentials from any surplus. Transfers sum to zero. Rent comes first and only collected housing rent enters the tower’s books. Unmet costs are reported as hardship with no eviction or accumulating debt. Savings change by pay plus net help, less rent, essentials and purchases. Purchases leave the wallet at the till and appear on the statement without being charged again.

## Neighbours and growth

The web player’s People panel has an inline list with 64 recurring portraits. Each first name has a set of illustrations. A neighbour’s original arrival ID selects one, so two neighbours with the same first name can look different. Search by name, occupation or floor. Expand any entry to find their activity, savings, friendships, memories and conversation. The portrait stays with the person in the conversation and when reopening a save. All names and portraits stay on the device.

**Talk** pauses the simulation and selects a topic from the selected person's current activity, housing conditions and social history. **Neighbours** suggests one eligible neighbour. Proximity, roles and the existing pairs in this tower influence the suggestion. An introduction rechecks the pair and day, creates two memories and can make tomorrow’s paper. Leaving retires active links. The [optional dialogue pilot](stories.md) can write the two lines a player hears.

### Connections

[Relationships](../src/Floor.Simulation/Relationships.cs) stores up to six active ties per neighbour and the two most recent departures. Each pair shares one record. The profile shows how they last met and lets a player follow an active link. The newspaper, mail and conversations feature one friend from the wider circle. The choice favours the newest friendship, then strength and stable arrival order. All active friends can influence a job search or choice of venue.

The simulation samples the lobby, office, café, library and long queues every ten minutes during the day. A seven-minute wait also offers a chance to meet. Each pair changes at most once a day. Routine encounters stop after two updates for a neighbour. Introductions are checked separately and never turn a disagreement into instant friendship. The household ledger records help only when the two people are home for a transfer.

A shared routine builds familiarity. Friends can fall out after a long wait and make up through a later encounter. Only two adults in different households who have each chosen the other can become partners after at least four days of friendship. Neither player actions nor dialogue can grant partnership. No visitor can start a partnership, and a departed person can only appear as a past connection.

When all bays on floors 1–8 are occupied, **Tower mail** offers wider lifts or stairs for trips of one or two floors. The choice unlocks floors 9–10. Fill those to choose between rooftop citrus trees and solar generation, unlocking floors 11–12. A preview of the terms precedes each commitment. Friends can then invite the house to a lantern evening or exchange postcards at 19.00. The evening appears in the next issue. These decisions, including their costs and outcomes, work offline.

## Technical ownership

| Component | Owner and invariant |
| --- | --- |
| World | [Floor.Simulation](../src/Floor.Simulation) owns position in thousandths of width and quarter floors, movement, money and decisions. No scene objects, network clock or model calls. |
| View | [Shared](../unity/Assets/Floor.Host/Shared) maps the same IDs to taps, native button targets and keyboard commands. Time, camera and focus are local presentation state. |
| Platforms | [Unity](../unity/Assets/Floor.Host/FloorPlayer.cs) draws through IMGUI. [Web](../web/Player.cs) sends one batched command buffer per frame, updates native controls and exposes an on-demand text overview. |
| Save | [Snapshot](../src/Floor.Simulation/Snapshot.cs) persists lift occupancy and passenger order, journeys, daily ledgers and history. V8 adds relationships to V7 households, homes, employment, budgets and departures. Earlier reciprocal friendships become single shared records with their original dates. The binary limit stays at 64 KiB with bounded DEFLATE for crowded towers. V10 adds a four-period timetable, a pending request, two calendar days of service totals and one setback per person. V11 adds recent journey periods and trips in progress. It reads V1–V10 and [translates the stored history](../src/Floor.Simulation/LegacyText.cs) without replaying those events. All saved games on the same origin use a new key, leaving the original snapshot readable by older cached clients. A checksum catches damage. A save is never proof of authority. |
| Transfer | [TowerTransfer](../unity/Assets/Floor.Network/TowerTransfer.cs) reopens a candidate, checks the summary against actual state and replays at most 120 minutes on a remote resume. File transfers have no authority over a remote revision. |
| Network | [TowerClient](../unity/Assets/Floor.Network/TowerClient.cs) supplies typed HTTPS fetch/save coroutines for Unity. [Worker](../worker/src/index.ts) controls access, versions, alarms and hibernating watch sockets. The public browser game uses local saves only. |

A private tower is currently a checkpoint and event stream. Sparse alarms accrue replay minutes. They never run a permanent server loop. The [SQLite schema](../worker/src/tower.sql) reserves spaces, people, households, relationships, employment, memories, archetypes and energy. The pilot writes the latest snapshot and selected events. Add changed entity projections in bounded batches before querying social state server-side. For public or competitive features, validate a command stream against authoritative state before trusting outcomes. A client-supplied summary alone cannot establish that an achievement is legitimate.

## Art direction and accessibility

Keep the river and quay visible until the camera follows the roof. The shafts are the spine of the composition. At dawn use cool shadows, apricot reflected light and a path of lamps. At noon let the sky brighten behind silhouettes. At dusk keep the windows warm while the water and sky cool. A café needs chairs, crockery and a lit counter. An office needs a recognisable rhythm of desks. A home needs books, plants and a lamp independent of its neighbours. People must stay on the floor, in the car or on a visible path.

In whole-tower view the camera recomputes scale from the roof, street, construction guide and visible play area. Detailed view retains manual panning and room following. The pilot draws the changing sky, trees, water, street, interiors, people and moving cars. Its target is 30 frames per second, with a four-megapixel browser canvas ceiling. Use a split view in landscape and a lower control shelf in portrait. Preserve safe areas and text reflow at 320 CSS pixels. Expose facts through native controls and text. Announce actions and changes of day. Avoid speaking every tick. Keep visible focus, cancel-first destructive actions, forced-colour text mode and reduced decorative movement.

Next, derive weather, tree colour and window decorations from the day and season. Show coats in wet weather, warm pools of light after sunset and an occupied counter with visible stock. Add opt-in non-musical ambience, soft lift stops, chatter local to the visible floor and a quiet night bed. Provide independent sound and motion controls. Every cue must have a visual and text equivalent. Pool visible sprites, cull occluded rooms, share materials and profile on a phone and tablet before increasing building height.

## Path to version 1

| Milestone | Playable change | Acceptance check |
| --- | --- | --- |
| Solkajen pilot | Eight upper floors, transport, neighbours, finances, upgrades, newspaper, file transfer and offline play | Reach five stars, convert an office, resume with passengers aboard and undo an import |
| Open house | Twelve floors, proposals, a hotel, library, sky lobby, three development paths and adaptive zoom | Answer a vote, resume an older personal save and replay the visit offline |
| Private cloud | Device enrolment and revocation, conflict chooser, HTTPS save, watch notices, bounded replay and a disconnect indicator | Two devices save the same revision. One wins, the other keeps its local tower. Reopening twice grants no extra time. |
| Neighbourhood | Homes, jobs, budgets, friendships, partners and disputes are playable. Longer timelines, births and ageing come later. | Follow a family through job loss, moving within the building and a new generation without losing its history. |
| Taller buildings | Route transfers by walking time plus predicted waits. Tie sales to staffing and inventory. | A missed transfer is visible. Closing any route preserves a way home. Test rush hour on a low-end phone. |
| Renovation campaign | Optional debt start, contractor schedules, tenant votes, investor terms, union requests, inspection visits and loan consequences | A retrofit changes comfort, debt service and future inspections with a visible payback period. Every demand has a refusal path. |
| Version 1 | Seasonal weather, original ambience, optional generated stories, archives and accessible native builds | Compare with AI off, no network and exhausted quotas. Verify VoiceOver, TalkBack, hardware keyboard, zoom, forced colours and real-device battery use. |

For the campaign, use fictional year-specific building rules. Model energy intensity, indoor comfort, controls, a renovation passport, operational and embodied carbon, and the trade-off between conversion and replacement. Treat EPBD, BACS thresholds, Swedish energy classes and climate declarations as research topics. Verify dates and scope against primary law and Boverket before labelling any real standard in the game.
