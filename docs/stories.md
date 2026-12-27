# Stories with evidence

## Authority and fallback

The simulation creates the facts. A generated line can give a resident a voice. Only the game engine can move that resident, spend money, change a lease, set a relationship or grant a star. In this build, all game decisions in **Huset** are deterministic. No generated suggestion executes a command.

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

The configured default for all three flows is [Gemma 4 26B A4B](https://developers.cloudflare.com/workers-ai/models/gemma-4-26b-a4b-it/), `@cf/google/gemma-4-26b-a4b-it`. The alternate [GLM 4.7 Flash](https://developers.cloudflare.com/workers-ai/models/glm-4.7-flash/), `@cf/zai-org/glm-4.7-flash`, is a deliberate backend setting. No automatic switching, partner model or retry. Use the same primary for future newspaper and memory work pending evaluation. Gemma is a working hypothesis for expressive Swedish character writing. No in-account quality comparison has run.

The catalogue contained both models at the December 2026 review. Recheck [Free model eligibility](https://developers.cloudflare.com/changelog/post/2026-07-28-models-require-workers-paid/) and [pricing](https://developers.cloudflare.com/workers-ai/platform/pricing/) before activation. Each request uses [Gateway routing](https://developers.cloudflare.com/ai-gateway/usage/providers/workersai/) via `/ai/v1/chat/completions` and `cf-aig-gateway-id`, no streaming, 256 output tokens, reject-if-busy, a six-second timeout and a maximum 4,096-byte request. Request a 300-second cache lifetime and disable collection of prompt bodies. Verify dashboard overrides and log retention before sending any live material.

For Gemma we request `chat_template_kwargs.enable_thinking = false`. Cloudflare shows this option in [Workers examples](https://developers.cloudflare.com/workers-ai/get-started/workers-wrangler/). Its effect together with strict schemas on this exact REST route still needs a live check. An unsupported parameter falls back locally. Review compatibility before changing the request.

## Offline evaluation and later comparison

Run `node tools/evaluation.ts > dist/comparison.jsonl` after creating `dist/`. The [fixture](../tools/evaluation.ts) prints 30 matched pairs in alternating order. Ten cases per flow cover threshold waits, different populations, repeat incidents, meetings and quiet evenings. These are synthetic inputs. Labels are for reviewers only. `npm test` checks that each pair uses identical context, fallback eligibility and schema, and that invented command fields fail validation. No traffic is generated.

After separate approval for a verified Free Gateway, freeze the commit and model IDs. Send one pair at a time through the **same** reservation and validation path using distinct synthetic revisions per model. Never send the JSONL directly to an API. Skip duplicate or cached responses in latency measurements. Do not retry failed attempts. Stop when either member of a pair lacks budget and resume that pair on a later UTC day. With unreconciled 64-neuron holds a pair needs 128 neurons, and all 60 calls need 3,840. The development cap is 500 per day and lower priorities stop earlier. Spread the exercise over days.

Record the following per attempt in a private results table.

| Fields | Interpretation |
| --- | --- |
| Case, version, model, order, date, cache hit | Reproducible pairing and cache effects |
| Status, elapsed ms, timeout, parse, schema, game rule, stale | Report error rate, median and p95 latency separately for successes and timeouts |
| Input/output tokens, estimated neurons, measured dashboard delta if isolated | Keep estimates and actual measurements separate. If shared activity prevents attribution, leave measured use unknown. |
| Two blinded readers, scores 1–5 | Swedish voice, variety across the set, believable motivation, continuity, factual fidelity and interesting consequences where applicable |
| Unsupported facts or attempted commands | Flag all, even if the response passes the narrow schema |

A score of one contradicts the situation or reads like a generic status message. Three is clear and correct. Five gives a distinctive local detail grounded in the history. Compare paired results and rejection rates before changing the default. Do not claim a winner from a dry run.
