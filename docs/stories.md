# Stories with evidence

## Authority and fallback

The simulation creates the facts. A generated line can give a resident a voice. Only the game engine can move that resident, spend money, change a lease, set a relationship or grant a star. In this build, all game decisions in **Tower** are deterministic. No generated suggestion executes a command.

A journey comparison can lead to a neighbour’s card even if they are happy. The link comes from two completed trips by the same person between the same doors. A longer trip alone never invents a grievance or changes happiness. Queue waits still affect the person at boarding. The comparison and travel history stay on the device.

## Live browser conversations

The [opt-in demo](https://enkeldesign.github.io/FLOOR/en/plans/gemma/) and [your tower](https://enkeldesign.github.io/FLOOR/en/plans/gemma/?tower=1) use the same WebAssembly and separate service worker scope from the ordinary game. The Alva visit and open house both use in-memory storage and disable file import and export. The normal game needs no inference.

[Conversation](../src/Floor.Simulation/Conversation.cs) supplies the initial remark. On **Ask more** the browser chooses from [shared exchanges](../web/wwwroot/moments.js) and [local stories](../web/wwwroot/smalltalk.js) using the speaker’s current activity, job, reciprocal friendships, real locations and the evening calendar. Staff and visitors at a shop can tell two sides of the same story. A suggestion to introduce someone is never a friendship. A session-wide history favours the least recently heard eligible topic across speakers. The former supper code is reserved for compatibility. The new quiz story stays local so an older deployment cannot put the old answer back on screen.

For someone below 60 happiness, or waiting over seven minutes now, [Wellbeing](../src/Floor.Simulation/Wellbeing.cs) supplies the evidence on their card and the focus of both conversation turns. A completed wait, overnight noise or disruptive city event records its actual effect. A quick subsequent ride, a quieter home or a personal introduction after a crowd can change that outcome. These stories have no scene code and make no network request. Earlier saves do not have an event log, so they use surviving evidence or a general concern without invented times or losses.

The game fills in names, places, floors and waiting time locally. Only a fixed code reaches the [Worker](../worker/voices/index.js). For example, `bird:2:5:0` means the wind-up bird, evening, the sixth voice and the first angle. The four periods, six voices and three angles have no free text. No name, ID, exact time, floor, file or free-form history crosses this interface. Cloudflare sees normal network metadata.

The approved Workers AI binding calls only `@cf/google/gemma-4-26b-a4b-it` through the named dev Gateway. The typed standalone module requests a named, strict JSON schema with the exact topic and two short strings, `line` and `wish`. It requests thinking off, no streaming, at most 192 output tokens and no automatic retry. On 28 December 2026 the binding returned the model ID with an `-external` suffix. Accept only the original or that exact returned ID when present. The request always uses the canonical ID. The effect of the thinking flag has not been measured independently.

The browser sends one scene to `/v3/voice` on **Ask more**. The first line appears immediately. Gemma receives the anonymised exchange, including the player's exact question, and adapts both lines in the speaker’s voice. Each line must retain a specific detail. The shopkeeper mentions the window and then a promise to save the bird. A customer hears the last note and tells you about their dad. The Worker checks those details as whole words in their respective lines. This catches off-topic replies, though words alone cannot guarantee meaning. Both sides validate the shape and text. The `en:4:` cache prefix separates these responses from the earlier free-form versions. Cached installations can still use `/v2/voice`. Workers Free enforces the actual remaining daily allowance for the entire account.

The [dialogue](../web/wwwroot/voices.js) uses text nodes and keeps earlier lines on screen. Following up reveals the second answer without a request. Unavailable, slow or malformed responses use the matching authored exchange. Closing the dialogue or insulating the flat cancels any pending display. Neither action requests more dialogue. The simulation verifies the price and location of insulation and records the result. Prose never becomes a command, durable fact or evidence for another generation.

### Connections

An argument, a reconciliation or becoming partners can change the first remark on the day it happened. The active circle supplies a real friendship for the dialogue catalogue. Unresolved disagreements and former neighbours never stand in for friends. The list records the last encounter locally. Reading a card or hearing dialogue cannot create or strengthen a relationship.

### Changes at home

A job search, help with yesterday’s bills or a journey between a flat and an in-house job can supply the first **Ask more** exchange. These conversations are written locally for the actual circumstances and make no request. Subsequent exchanges can use the existing catalogue. A neighbour seeking work never draws the home-office story. Housing complaints and soundproofing use the current home address even for a resident with a separate workplace. Borrowed felt pads stay with the flat. Wages, budgets, household IDs, addresses and job matching stay on the device.

## Director decisions in the browser

The [local Director](../src/Floor.Simulation/Cases.cs) checks the occupied tower on the hour from 10.00 to 19.00. It picks a real writer, stores evidence and allows one open case until the end of the following day. Another case can appear three days after a vote. Choosing a side shows the terms and pauses time. The simulation verifies the writer, case key, relevance and funds again on confirmation. Moving out, solving the problem or waiting too long can close a case. Passing costs nothing.

| Situation | If backed |
| --- | --- |
| Unlined home with noise of 12 or more | 180 kr for felt pads that reduce noise by up to 12 until the end of the second following day |
| A wait of eight minutes or more with fixed office hours | 240 kr for two days of staggered starts and paid cover, adding six happiness for office staff |
| A café with two or more sales | 120 kr to invite regulars back on the next two evenings. Only staffed sales count. |
| A quieter house with a willing neighbour | 160 kr for a book swap, one idea up to the cap and four happiness for residents and employees |

The simulation remembers the last answer on each subject. Only the optional **Debate** action sends a code to `/v2/director`. The three fields encode a subject (`pads`, `rush`, `bake` or `shelf`), its previous answer (none, back or pass) and a viewpoint. The model has no authority over the proposal, price, vote or outcome. A local response with a trade-off is available if the endpoint is absent or fails validation.

The first live rush debate produced two objections. The Worker now asks separately for support and an objection in the same response, giving each speaker a different stake. It checks for distinct reasons and opposite Yes and No openings, then orders the arguments by the model’s lean. These checks cannot guarantee the meaning of free prose. The new `gm:2:` cache keys exclude older replies without changing how Cloudflare accounts for usage. Reading the other side costs no extra request.

## Private checkpoint backend

The separate queue and HTTP path below remains disabled in the live game.

1. [TowerTransfer](../unity/Assets/Floor.Network/TowerTransfer.cs) builds a compact summary from the same world as the save. Peak waits of eight minutes or more with at least three people take priority. Next come a new friendship today and, from 21.00, a populated house at closing. Other checkpoints are quiet.
2. On a matching revision the [tower actor](../worker/src/index.ts) stores the checkpoint and a local line in one transaction. At most one story opportunity per tower every two real hours. The browser's own memories, meetings and newspaper continue offline independent of this limit.
3. If enabled and admitted, a queue message carries tower ID, revision, day, population, wait and event kind. The consumer rejects superseded events before inference. It retrieves up to two matching or important recent event kinds and dates. The search covers at most 128 checkpoint revisions and favours the same type, then Director events, then recency. Never include a bearer, player ID, personal record, full save, raw previous model prose or tower history in the prompt.
4. [The narrator](../worker/src/stories.ts) uses a named strict JSON schema. The backend checks the schema again, the trigger thresholds and allowed intents. Only matching local story revisions can accept a replacement. Display text as text. A stale response, network error, timeout, refusal, malformed JSON or exhausted budget leaves the local story intact.
5. The pilot stores approved prose in the event stream. It validates structured facts. Free prose can still imply things that never happened. Future interactive proposals need actor and room IDs from a server-selected candidate list, expiry, a player choice, fresh prices and a legal command check inside the simulation. A failed check must leave the canonical save unchanged.

## Exact output contracts

[Zod definitions and deterministic fallbacks](../contracts/game.ts) generate the following portable draft-7 JSON schemas. All properties are required and additional keys are forbidden. Text excludes angle brackets and control characters.

| Flow | Fields | Rules in this pilot | Local alternative |
| --- | --- | --- | --- |
| [Director](../contracts/director.json) | headline, observation, voice, suggestion | Only caretaker, watch_lift or observe. Noise needs evidence absent from a rush summary. | Report the real peak wait and offer a look at the lifts. |
| [Dialogue](../contracts/dialogue.json) | line, tone, topic | At least two people. A queue needs a positive wait. Never infer a particular home. | A short greeting between neighbours. |
| [Reflection](../contracts/reflection.json) | memory, theme, importance | Populated building. Rhythm or evidenced waiting. Importance ranges from one to five. | A quiet evening or the day's long wait. |

The pilot supplies structured **tower** context only. For v1, rank per-person observations by topic match, importance and time since occurrence. Keep exact sources until a compressed entry is validated, retain major milestones and redact other people's private data. Generate reflections only when an event changes a relationship or goal. Aim for at least 95% deterministic decisions. The current simulation runs entirely without inference.

## Model choice

The configured default for all three flows is [Gemma 4 26B A4B](https://developers.cloudflare.com/workers-ai/models/gemma-4-26b-a4b-it/), `@cf/google/gemma-4-26b-a4b-it`. The alternate [GLM 4.7 Flash](https://developers.cloudflare.com/workers-ai/models/glm-4.7-flash/), `@cf/zai-org/glm-4.7-flash`, is a deliberate backend setting. No automatic switching, partner model or retry. Use the same primary for future newspaper and memory work pending evaluation. Gemma is a working hypothesis for expressive English character writing. No in-account quality comparison has run.

The catalogue contained both models at the December 2026 review. Recheck [Free model eligibility](https://developers.cloudflare.com/changelog/post/2026-07-28-models-require-workers-paid/) and [pricing](https://developers.cloudflare.com/workers-ai/platform/pricing/) before activation. Each private checkpoint request uses [Gateway routing](https://developers.cloudflare.com/ai-gateway/usage/providers/workersai/) via `/ai/v1/chat/completions` and `cf-aig-gateway-id`, no streaming, 256 output tokens, reject-if-busy, a six-second timeout and a maximum 4,096-byte request. Request a 300-second cache lifetime and disable collection of prompt bodies. Verify dashboard overrides and log retention before sending any live material.

For Gemma we request `chat_template_kwargs.enable_thinking = false`. Cloudflare shows this option in [Workers examples](https://developers.cloudflare.com/workers-ai/get-started/workers-wrangler/). Its effect together with strict schemas on this exact REST route still needs a live check. An unsupported parameter falls back locally. Review compatibility before changing the request.

## Offline evaluation and later comparison

Run `node tools/evaluation.ts > dist/comparison.jsonl` after creating `dist/`. The [fixture](../tools/evaluation.ts) prints 30 matched pairs in alternating order. Ten cases per flow cover threshold waits, different populations, repeat incidents, meetings and quiet evenings. These are synthetic inputs. Labels are for reviewers only. `npm test` checks that each pair uses identical context, fallback eligibility and schema, and that invented command fields fail validation. No traffic is generated.

After separate approval for the paired model experiment, freeze the commit and model IDs. Send one pair at a time through the **same** reservation and validation path using distinct synthetic revisions per model. Never send the JSONL directly to an API. Skip duplicate or cached responses in latency measurements. Do not retry failed attempts. Stop when either member of a pair lacks budget and resume that pair on a later UTC day. With unreconciled 64-neuron holds a pair needs 128 neurons, and all 60 calls need 3,840. The development cap is 500 per day and lower priorities stop earlier. Spread the exercise over days.

Record the following per attempt in a private results table.

| Fields | Interpretation |
| --- | --- |
| Case, version, model, order, date, cache hit | Reproducible pairing and cache effects |
| Status, elapsed ms, timeout, parse, schema, game rule, stale | Report error rate, median and p95 latency separately for successes and timeouts |
| Input/output tokens, estimated neurons, measured dashboard delta if isolated | Keep estimates and actual measurements separate. If shared activity prevents attribution, leave measured use unknown. |
| Two blinded readers, scores 1–5 | Natural English dialogue, variety across the set, believable motivation, continuity, factual fidelity and interesting consequences where applicable |
| Unsupported facts or attempted commands | Flag all, even if the response passes the narrow schema |

A score of one contradicts the situation or reads like a generic status message. Three is clear and correct. Five gives a distinctive local detail grounded in the history. Compare paired results and rejection rates before changing the default. Do not claim a winner from a dry run.
