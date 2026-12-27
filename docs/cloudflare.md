# Operating the private pilot on Workers Free

The public [Solkajen build](https://enkeldesign.github.io/FLOOR/) needs no Cloudflare configuration. This guide is for the separate private backend. Review the [architecture](design.md) and [model policy](stories.md) before enabling any service.

## Deployment record

At the 27 December 2026 check the account was on Workers Free. The dev database and jobs queue already existed. Both candidate models were visible. No FLOOR Worker, paid plan, custom domain, AI Gateway, model traffic or R2 bucket is required by the preview. The repository has an isolated configuration, local migration and tests. A successful dry run establishes that Wrangler can bundle the code. It establishes neither deployment nor cloud permissions.

| Stage | Worker, D1 and optional Gateway name | Queue | Optional private archive | Default exposure |
| --- | --- | --- | --- | --- |
| dev | floor-stories-dev | floor-stories-dev-jobs | floor-stories-dev-history | workers.dev on explicit deploy |
| staging | floor-stories-staging | floor-stories-staging-jobs | floor-stories-staging-history | No route |
| production | floor-stories-production | floor-stories-production-jobs | floor-stories-production-history | No route |

Per stage, `TOWERS` points to the SQLite `Tower` class, `BUDGET` to `DailyBudget`, `REGISTRY` to D1, and `JOBS` to the named producer/consumer queue. Each uses a separate namespace. Only the optional `ACCOUNT_BUDGET` binding is shared across stages. Its private script is `floor-stories-account-budget`. Inference uses Gateway REST only. `ARCHIVE` exists only in explicitly configured archive builds.

## 1. Check locally without an account

Use Node 24 and the lockfile. `npm run dry` packages the private account meter and each stage with deployment disabled. All tests are local.

~~~sh
npm ci
npm run check
npm test
npm run dry
npx wrangler d1 migrations apply REGISTRY --local --env dev
node tools/enrol.ts local
npx wrangler d1 execute REGISTRY --local --env dev --file .floor-private/local/register.sql
npm run dev
~~~

Open `http://127.0.0.1:8787/health`. Expect `ok`, protocol 1 and stage dev. Use the printed localhost port if Wrangler selects another. On repeat, skip enrolment and registration. The helper creates one ignored, private directory and refuses to overwrite an existing one. The database receives a SHA-256 digest of a random capability. Only the test client needs the raw 64-character lowercase hex string. Never send it in chat, in a URL, in a build, in a screenshot or in a commit.

To exercise the protocol, export a fresh browser tower using the text view and save it outside the repository. In a separate shell, pass its path to this local check. Use a fresh registration. A second initial write must give 409.

~~~sh
node --input-type=module - /path/to/Solkajen.json <<'JS'
import { readFileSync } from 'node:fs'
const url = 'http://127.0.0.1:8787/v1/save'
const key = readFileSync('.floor-private/local/tower.key', 'utf8')
const headers = { Authorization: 'Bearer ' + key, 'Content-Type': 'application/json' }
const body = readFileSync(process.argv[2], 'utf8')
for (const method of ['GET','PUT','GET','PUT']) {
  const response = await fetch(url, { method, headers, body: method === 'PUT' ? body : undefined })
  console.log(method, response.status)
}
JS
~~~

## 2. Prepare a remote stage with AI and archives disabled

Only do this for a separately approved remote environment. No steps here are needed to play. Keep all other projects and production DNS unchanged.

1. In Cloudflare, select the intended account. In **Workers & Pages → Plans** verify Workers Free. Check current usage, including unrelated apps. In **Storage & databases → D1** select the exact database from the table. In **Queues** check the queue. Reuse existing resources. If either is missing, use the matching creation command below only for the missing resource. Recheck account-wide capacity before creating staging or production.
2. Run `npx wrangler login` in your own terminal and `npx wrangler whoami` to confirm the account. Copy the D1 database UUID into the ignored `.env.local` under `FLOOR_D1_DEV`. For later stages use `FLOOR_D1_STAGING` and `FLOOR_D1_PRODUCTION`. Keep IDs distinct. The committed placeholder is deliberately unusable remotely.
3. Build the private config and inspect it locally. Confirm `AI_ENABLED` and `ARCHIVE_ENABLED` are both `0`. Ensure the local environment has no stale opt-in flags. Only one selected environment is prepared per invocation.

~~~sh
# Only if missing. Skip both on an already provisioned dev account.
npx wrangler d1 create floor-stories-dev
npx wrangler queues create floor-stories-dev-jobs

# Safe configuration and build with the intended ID in .env.local
node --env-file=.env.local tools/prepare.ts configure dev
npx wrangler deploy --config wrangler.local.jsonc --env dev --dry-run --outdir dist/dev
~~~

4. Before applying to an existing database, inspect `tower_registry` and the migration history. Back up any user data. The initial migration uses `CREATE TABLE IF NOT EXISTS`, which cannot repair a different existing definition. Confirm tower ID, owner ID, unique token hash, creation time and revocation flag. If the schema matches, apply the migration, then deploy the **dev** Worker. The SQLite DO migration creates the two stage-local classes. Review the URL printed by Wrangler and check `/health`.
5. For a private device test only, provision a separate dev capability. Retain the key in controlled device storage. Do not copy it into PlayerPrefs, client configuration or GitHub. To revoke, run the same `d1 execute` command with `revoke.sql` in place of `register.sql`. An already connected watcher may receive revision notices until its session expires.

~~~sh
# Remote mutations for the authorised private stage only
npx wrangler d1 migrations list REGISTRY --config wrangler.local.jsonc --env dev --remote
npx wrangler d1 migrations apply REGISTRY --config wrangler.local.jsonc --env dev --remote
npx wrangler deploy --config wrangler.local.jsonc --env dev
node tools/enrol.ts dev
npx wrangler d1 execute REGISTRY --config wrangler.local.jsonc --env dev --remote --file .floor-private/dev/register.sql
~~~

## 3. Client protocol

| Request | Behaviour |
| --- | --- |
| GET /health | Public stage and protocol, no database access |
| GET /v1/save | Bearer required. 204 for a new tower, otherwise a [Snapshot](../contracts/Snapshot.json) with revision, story and pending replay minutes. |
| PUT /v1/save | JSON [Checkpoint](../contracts/Checkpoint.json), expectedRevision 0 for creation. A matching write returns the next revision. 409 preserves the newer remote state. |
| GET /v1/watch | WebSocket upgrade with protocols `floor.v1` and `auth.<capability>`. The response selects only `floor.v1`. Read-only [Notice](../contracts/Notice.json) messages. Two sockets per tower. Renew within 15 minutes. |

Use TLS for remote traffic. The Worker rejects query strings and cross-origin browser saves. Host the web client and private API on a dedicated common origin before enabling browser sync. Redact both Authorization and WebSocket subprotocols from logs. A missing or revoked key gives 401. On a conflict, keep the local copy, fetch the remote version and let the player choose. On 429 honour Retry-After. On a timeout or 503, continue offline and read back before retrying a write. No automatic replay of ambiguous writes.

For a Unity pilot, reference `Floor.Network` from the integrating assembly. Construct `TowerClient` with a trusted HTTPS origin and a device-session capability. Start the `Fetch` or `Save` coroutine and handle status, snapshot and candidate in the completion callback. A returned candidate never silently replaces the active game. Use HTTP fetch on reconnect. A native watch adapter, secure device enrolment and conflict UI are still pending. The initial public player deliberately has no account prompt.

## 4. Optional services remain off

**AI Gateway.** The previous provisioning attempt stopped at a possible billing commitment. Neither prepaid credits nor a billable default is approved. Leave the feature off unless the account owner has verified the terms and explicitly approved any cost risk. Never use a direct inference request to bypass provisioning.

1. Check **AI → Workers AI → Usage** and the model catalogue. Verify Free eligibility, current pricing, supported request settings and remaining usage across projects. In **AI → AI Gateway → Create Gateway**, enter the matching stage name. Review **Workers AI Billing** before saving. Stop if the available choices require a payment method, prepaid balance or unapproved metered billing. Verify the [current creation steps](https://developers.cloudflare.com/ai-gateway/get-started/creating-gateway/).
2. In the approved gateway, configure rate limiting starting at one request per minute for dev, caching with 300 s TTL, analytics and no prompt/response payload capture. Verify these controls on the chosen route. Use an account-scoped inference token with the minimum Workers AI run permission required by the current dashboard. Keep it separate from deployment access.
3. Check `OTHER_PROJECT_NEURONS` in [the private meter](../wrangler.budget.jsonc), increasing it if other apps need more headroom. Deploy this script only once per account. Every stage must address the same script and the same actor name. Use `npx wrangler deploy --config wrangler.budget.jsonc`. It has no public hostname.
4. Only after the AI-off dev Worker exists, use `npx wrangler secret put INFERENCE_TOKEN --config wrangler.local.jsonc --env dev` and enter the value at the private prompt. Set `CLOUDFLARE_ACCOUNT_ID` and `FLOOR_GATEWAY=1` locally. Regenerate the dev config, dry-run, inspect the account binding, then deploy dev only. `FLOOR_MODEL` can explicitly select one of the two allowed models. Validate a single marked synthetic case first. Inspect usage, logging and fallback before [comparison](stories.md).
5. To disable, remove the opt-in flag, regenerate and deploy the AI-off config. Remove the inference secret if no longer used. A missing binding, invalid model, missing token or unknown accounting state blocks generation.

**R2.** Free usage allowances do not by themselves exclude billing. Leave it unbound while the account requires activation or there is no approved spending control. If explicitly authorised later, use **R2 Object Storage → Create bucket**, the stage-specific history name and Standard storage. Keep public access off. Use `FLOOR_ARCHIVE=1`, regenerate, inspect and deploy only the intended stage. The first eligible save per UTC day queues a private snapshot. The consumer requires the same revision and rotates seven per-tower keys. A superseded or failed job may skip a day. There is no guaranteed archive or public restore endpoint. Set an expiry policy for abandoned towers before admitting users.

**Domain and CI.** No manual DNS or GitHub secrets are needed for Pages. Settings → Pages → Source is GitHub Actions. Only the deploy job gets Pages write and OIDC permissions. To release on `goingup.enkel.design` later, first check for conflicting DNS and routes and package the browser assets and API at a single origin. Verify staging, saves and rollback. In **Workers & Pages → floor-stories-production → Settings → Domains & Routes → Add → Custom Domain**, enter that hostname and review the DNS changes before confirming. The current Worker alone serves only the API. Do not attach it as the game's home page. If remote deployment moves to Actions later, use restricted GitHub environments with protected releases, a scoped `CLOUDFLARE_API_TOKEN` secret and account/database ID variables. Keep inference tokens in Workers only.

## 5. Capacity and limits

Planning values checked on 27 December 2026. Recheck the linked limits and account dashboard before every activation. Application budgets bound admitted work. Invalid traffic, platform overhead, retries, indexes and other apps still count.

| Resource | Published Free allocation used for planning | Pilot discipline |
| --- | --- | --- |
| [Workers](https://developers.cloudflare.com/workers/platform/limits/) | 100,000 requests/day, 10 ms CPU per HTTP request | 90,112-byte request ceiling, no per-frame traffic. Profile p95 and p99 CPU with full saves on dev before rollout. |
| [SQLite Durable Objects](https://developers.cloudflare.com/durable-objects/platform/pricing/) | 100,000 requests, 13,000 GB-s, 5M rows read and 100,000 written per day, 5 GB total | Hibernating sockets, compact snapshot, indexed ledger and up to four alarms per uninterrupted idle period. |
| [D1 pricing](https://developers.cloudflare.com/d1/platform/pricing/) and [limits](https://developers.cloudflare.com/d1/platform/limits/) | 5M reads, 100,000 writes per day, 10 databases, 500 MB each, 5 GB total | One indexed credential lookup per authenticated request. Writes only for enrolment and revocation. Keep well below the project's 50-query target. |
| [Queues](https://developers.cloudflare.com/queues/platform/pricing/) and [retention](https://developers.cloudflare.com/queues/platform/limits/) | 10,000 operations/day, fixed 24-hour retention | Messages under 64 KB, four per batch, zero configured retries, idempotent reservations. |
| [Workers AI](https://developers.cloudflare.com/workers-ai/platform/pricing/) | 10,000 neurons/day across the account | At most 5,000 allocated to FLOOR by default. Share one ledger. |
| [R2 Standard](https://developers.cloudflare.com/r2/pricing/) | 10 GB-month, 1M Class A and 10M Class B operations per month | Off. At 100 active towers, seven 90 KB slots each would use about 63 MB and one daily write each about 3,100 writes in a 31-day month. |

| Stage | Admitted requests/day | Per tower/day | Jobs/day | Neuron ceiling before shared limit |
| --- | ---: | ---: | ---: | ---: |
| dev | 200 | 40 | 25 | 500 |
| staging | 400 | 48 | 50 | 1,000 |
| production | 2,100 | 64 | 325 | 6,000 |

**Example private cohort.** Start below 100 daily active production towers. At eight writes, eight reads and one watch each, 100 towers generate 1,700 authenticated HTTP requests and about 1,700 indexed lookups. Each save or read crosses a budget actor and a tower actor. Allow 400 total alarm wakes for a single idle period and account separately for repeated idle periods. One small story job per tower plus one optional archive each would use around 600 queue operations. The combined 400-job configuration would normally need 1,200 operations. Redelivery and platform accounting can increase that.

For a conservative worksheet, allocate 10 SQL row writes per admitted request plus 15 per background job and 2 per wake. This example gives 20,800 DO row writes per day or 208 per tower. At half the published daily write allowance the worksheet fits about 240 such towers. Production's request cap fits 123 at that activity level. A test counts every admitted request as a write, includes four alarm wakes per save on both sides of midnight and allows two days of queued jobs to land together. The projection is 82,200 row writes across all stages. These are planning estimates. Start small and stop increasing the cohort at half of any account allowance, including CPU, duration and SQL metrics. Compare actual daily rows written, actor time and read amplification with the estimates. Track failed authentication separately. Add edge abuse protection and measured admission control before public enrolment.

**AI accounting.** At midnight UTC the shared SQLite ledger starts a new day. Reserve 4,000 neurons for unrelated products and 1,000 for uncertainty. Reserve 64 atomically per unique stage, tower, revision and flow. Close reflection admission at 40% of both applicable limits, dialogue at 80%, and leave director requests eligible through 100%. Suspend new work for the final 30 seconds. Without reconciliation this gives 78 reservations across all stages, at most seven in dev or fifteen in staging. Local stories cover the remaining towers.

When the response includes valid token counts, [the meter](../worker/src/account.ts) estimates uncached usage at [the configured rates](../worker/src/models.ts), rounds up, adds one neuron and charges at least eight. Unknown usage keeps the full hold. Above-reservation cost blocks further requests that day. Only the Cloudflare dashboard measures account consumption. Other products do not report to this meter. Increase the outside reserve or disable AI if usage is unknown. No project-level counter can stop an unrelated Worker from using the account's quota.
