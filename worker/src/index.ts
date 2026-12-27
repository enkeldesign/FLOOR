import { DurableObject } from "cloudflare:workers";
import { checkpoint, job, display, localStory, type Checkpoint, type Job, type Snapshot } from "../../contracts/game.ts";
import type { Env } from "./env.ts";
import { dayOf, limits, restMs, triggerKind, nextCounts, aiReady, archiveReady, budget, type Resource } from "./policy.ts";
import { authenticate, failure, body } from "./http.ts";
import { infer } from "./stories.ts";
import ddl from "./tower.sql";

export class DailyBudget extends DurableObject<Env> {
  constructor(ctx:DurableObjectState, env:Env) {
    super(ctx,env);
    ctx.storage.sql.exec(`CREATE TABLE IF NOT EXISTS meter (
      id INTEGER PRIMARY KEY, day INTEGER NOT NULL, requests INTEGER NOT NULL,
      jobs INTEGER NOT NULL);
      CREATE TABLE IF NOT EXISTS visitors (tower TEXT PRIMARY KEY, day INTEGER NOT NULL, hits INTEGER NOT NULL);`);
  }

  reserve(resource: Resource, tower: string): boolean {
    const day = dayOf(Date.now());
    // Entire read/compare/write is synchronous. All towers in one stage
    // use this same actor. A restart or hibernation cannot reset the counters.
    return this.ctx.storage.transactionSync(() => {
      const sql = this.ctx.storage.sql;
      const row = sql.exec<{requests:number; jobs:number}>(
        "SELECT requests,jobs FROM meter WHERE id=1 AND day=?",day).toArray()[0];
      const next = nextCounts(this.env.STAGE,row ?? {requests:0,jobs:0},resource);
      if (!next) return false;
      if (resource === "request") {
        const hits = sql.exec<{hits:number}>("SELECT hits FROM visitors WHERE tower=? AND day=?",tower,day).toArray()[0]?.hits ?? 0;
        if (hits >= limits[this.env.STAGE].tower) return false;
        sql.exec(`INSERT INTO visitors VALUES(?,?,?) ON CONFLICT(tower) DO UPDATE SET
          day=excluded.day, hits=excluded.hits`,tower,day,hits+1);
      }
      sql.exec(`INSERT INTO meter VALUES (1,?,?,?) ON CONFLICT(id) DO UPDATE SET
        day=excluded.day,requests=excluded.requests,jobs=excluded.jobs`,
        day,next.requests,next.jobs);
      return true;
    });
  }
}

type Row = {revision:number;payload:string;saved_at:number;catchup_minutes:number;
  last_story_at:number;last_archive_at:number;story:string;story_source:"local"|"gateway"};

export class Tower extends DurableObject<Env> {
  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    ctx.storage.sql.exec(ddl);
  }
  private latest() {
    return this.ctx.storage.sql.exec<Row>("SELECT * FROM latest WHERE id=1").toArray()[0];
  }
  read(): Snapshot | null {
    const row = this.latest();
    if (!row) return null;
    return {
      ...JSON.parse(row.payload), revision:row.revision, catchupMinutes:row.catchup_minutes,
      story:row.story, storySource:row.story_source
    };
  }
  async save(tower:string, input:Checkpoint) {
    const now = Date.now();
    const before = this.latest();
    const { expectedRevision, ...data } = input;
    if (expectedRevision !== (before?.revision ?? 0)) return null;
    const revision = expectedRevision + 1;
    const kind = triggerKind(data.trigger,data.waitMinutes,data.people);
    const tell = kind && now - (before?.last_story_at ?? 0) >= restMs;
    const archive = archiveReady(this.env) &&
      dayOf(now) > dayOf(before?.last_archive_at ?? 0);
    const story = tell ? display(localStory(data.trigger,data.waitMinutes,data.people)) : before?.story ?? "";
    const source = tell ? "local" : before?.story_source ?? "local";
    const saved:Snapshot = { ...data, revision, story, storySource:source, catchupMinutes:0 };
    // Compare and write without a network await. The local story is durable
    // before a best-effort job is even considered.
    this.ctx.storage.transactionSync(() => {
      const sql = this.ctx.storage.sql;
      sql.exec("INSERT OR REPLACE INTO latest VALUES(1,?,?,?,0,?,?,?,?)",
        revision,JSON.stringify(data),now,tell ? now : before?.last_story_at ?? 0,
        archive ? now : before?.last_archive_at ?? 0,story,source);
      if (tell) {
        sql.exec("INSERT INTO events VALUES(?,?,?,?)",revision, data.day, kind, story);
        sql.exec("DELETE FROM events WHERE revision <= ?", revision-128);
      }
    });
    await this.ctx.storage.setAlarm(now+restMs);
    this.notify(revision,"save");
    const enqueue = async (type:Job["kind"]) => {
      if (!await budget(this.env).reserve("job",tower)) return;
      await this.env.JOBS.send({tower,revision,kind:type,day:data.day,waitMinutes:data.waitMinutes,people:data.people});
    };
    if (tell && aiReady(this.env)) this.ctx.waitUntil(enqueue(kind).catch(() => undefined));
    if (archive) this.ctx.waitUntil(enqueue("archive").catch(() => undefined));
    return saved;
  }
  async alarm() {
    const row = this.latest();
    if (!row) return;
    // At most four short wake-ups. Only the client runs simulation steps.
    const wakes = Math.min(4, Math.floor((Date.now()-row.saved_at)/restMs));
    if (wakes*30 > row.catchup_minutes) {
      this.ctx.storage.sql.exec("UPDATE latest SET catchup_minutes=? WHERE id=1",wakes*30);
      this.notify(row.revision,"rest");
    }
    if (wakes < 4) await this.ctx.storage.setAlarm(row.saved_at + (wakes+1)*restMs);
  }
  contextFor(j:Job) {
    const row = this.latest();
    if (!row || row.revision !== j.revision || row.story_source !== "local") return null;
    const state = JSON.parse(row.payload);
    if (state.day !== j.day || state.people !== j.people || state.waitMinutes !== j.waitMinutes ||
        triggerKind(state.trigger,state.waitMinutes,state.people) !== j.kind) return null;
    const sql = this.ctx.storage.sql;
    if (!sql.exec("SELECT 1 FROM events WHERE revision=? AND kind=?",j.revision,j.kind).toArray().length) return null;
    // Rank at most the last 128 revisions. Only event types and dates cross
    // the gateway. A model's prose is never recycled into future prompts.
    return sql.exec<{day:number;kind:string}>(`SELECT day,kind FROM events
      WHERE revision<? AND day<=? ORDER BY (kind=?) DESC, (kind='director') DESC,
      revision DESC LIMIT 2`,j.revision,j.day,j.kind).toArray();
  }
  acceptStory(revision:number, text:string) {
    const sql = this.ctx.storage.sql;
    this.ctx.storage.transactionSync(()=>{
      if (!sql.exec("UPDATE latest SET story=?,story_source='gateway' WHERE id=1 AND revision=? AND story_source='local'",text,revision).rowsWritten) return;
      sql.exec("UPDATE events SET detail=? WHERE revision=?",text,revision);
      this.notify(revision,"story");
    });
  }
  fetch() {
    if (this.ctx.getWebSockets().length >= 2) return failure(429,"socket_limit");
    const [client,server] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(server);
    server.serializeAttachment({ expires:Date.now()+900_000 });
    return new Response(null,{status:101,webSocket:client,headers:{"Sec-WebSocket-Protocol":"floor.v1"}});
  }
  webSocketMessage(socket: WebSocket) { socket.close(1008,"Read only"); }
  webSocketClose(socket: WebSocket) { socket.close(1000,"Done"); }
  webSocketError(socket: WebSocket) { socket.close(1011,"Disconnected"); }
  private notify(revision:number,reason:"save"|"rest"|"story") {
    for (const ws of this.ctx.getWebSockets()) {
      try {
        if (ws.deserializeAttachment()?.expires > Date.now()) ws.send(JSON.stringify({revision,reason}));
        else ws.close(1000,"Renew");
      } catch { /* Lost connections cannot fail the save. */ }
    }
  }
}

async function route(req:Request,env:Env) {
  const url = new URL(req.url);
  if (url.pathname === "/health" && req.method === "GET")
    return Response.json({ok:true,protocol:1,stage:env.STAGE});
  const socket = url.pathname === "/v1/watch" && req.method === "GET" && req.headers.get("Upgrade")?.toLowerCase() === "websocket";
  if (!socket && !(url.pathname === "/v1/save" && ["PUT","GET"].includes(req.method))) return failure(404,"not_found");
  if (url.search || (req.headers.has("Origin") && req.headers.get("Origin") !== url.origin)) return failure(403,"origin");
  const id = await authenticate(req,env,socket);
  if (!id) return failure(401,"unauthorized");
  if (!await budget(env).reserve("request",id)) return failure(429,"daily_limit");
  const tower = env.TOWERS.getByName(id);
  if (socket) return tower.fetch("https://tower.internal/watch",{headers:{Upgrade:"websocket"}});
  const headers = {"Cache-Control":"no-store"};
  if (req.method === "GET") {
    const data = await tower.read();
    return data ? Response.json(data,{headers}) : new Response(null,{status:204,headers});
  }
  if (req.headers.get("Content-Type")?.split(";")[0] !== "application/json") return failure(415,"json_only");
  const data = checkpoint.safeParse(await body(req));
  if (!data.success) return failure(400,"invalid_checkpoint");
  const saved = await tower.save(id,data.data);
  return saved ? Response.json(saved,{headers}) : failure(409,"newer_save");
}

async function processJob(j: Job, env:Env) {
  const tower = env.TOWERS.getByName(j.tower);
  if (j.kind === "archive") {
    if (!archiveReady(env)) return;
    const state = await tower.read();
    if (state && state.revision === j.revision)
      await env.ARCHIVE!.put(j.tower + "/" + (dayOf(Date.now()) % 7) + ".json", JSON.stringify(state));
  } else if (aiReady(env)) {
    const context = await tower.contextFor(j);
    if (!context) return;
    const text = await infer(env,j,fetch,context);
    if (text) await tower.acceptStory(j.revision,text);
  }
}

export default {
  async fetch(req,env) {
    try { return await route(req,env); }
    catch { return failure(503,"play_offline"); }
  },
  async queue(batch,env) {
    for (const message of batch.messages) {
      const parsed = job.safeParse(message.body);
      if (parsed.success) {
        try { await processJob(parsed.data,env); }
        catch { console.warn("Optional story or archive unavailable",parsed.data.kind); }
      }
      message.ack();
    }
  }
} satisfies ExportedHandler<Env,unknown>;
