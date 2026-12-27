import { test, after, before } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { randomBytes,createHash,randomUUID } from "node:crypto";
import { Miniflare,convertV4MiniflareOptions } from "miniflare";
import { build } from "esbuild";
import { checkpoint, snapshot, notice } from "../../contracts/game.ts";

let mf:Miniflare;
const url="https://game.example";
const token=randomBytes(32).toString("hex");
const headers={Authorization:"Bearer "+token,"Content-Type":"application/json"};
const load=()=>mf.dispatchFetch(url+"/v1/save",{headers});
const save=(data:object)=>mf.dispatchFetch(url+"/v1/save",{method:"PUT",body:JSON.stringify(data),headers});
const first={expectedRevision:0,day:1,floors:2,people:9,waitMinutes:14,trigger:"rush",save:"AAECAw=="};
const dbId=randomUUID();
async function register(key:string) {
  const db=await mf.getD1Database("REGISTRY");
  await db.prepare("INSERT INTO tower_registry(tower_id,owner_id,token_hash) VALUES(?,?,?)")
    .bind(randomUUID(),randomUUID(),createHash("sha256").update(key).digest("hex")).run();
}
before(async()=>{
  const bundle=await build({entryPoints:["worker/src/index.ts"],bundle:true,format:"esm",target:"es2023",
    external:["cloudflare:workers"],loader:{".sql":"text"},write:false});
  mf=new Miniflare(convertV4MiniflareOptions({workers:[{name:"floor",
    modules:true,script:bundle.outputFiles[0].text,compatibilityDate:"2026-09-01",
    durableObjects:{TOWERS:{className:"Tower",useSQLite:true},BUDGET:{className:"DailyBudget",useSQLite:true}},
    d1Databases:{REGISTRY:dbId},bindings:{STAGE:"dev",AI_ENABLED:"0",ARCHIVE_ENABLED:"0",GATEWAY:"floor-stories-dev"}
  }]}));
  const db=await mf.getD1Database("REGISTRY");
  await db.prepare(readFileSync("worker/migrations/0001_registry.sql","utf8")).run();
  await register(token);
});
after(async()=>await mf?.dispose());

test("health, authentication and private scope",async()=>{
  assert.equal((await mf.dispatchFetch(url+"/health")).status,200);
  assert.equal((await mf.dispatchFetch(url+"/v1/save")).status,401);
  assert.equal((await mf.dispatchFetch(url+"/v1/save",{headers:{...headers,Origin:"https://bad.example"}})).status,403);
  assert.equal((await mf.dispatchFetch(url+"/v1/save?token=test",{headers})).status,403);
  assert.equal((await load()).status,204);
});
test("rejects extra fields and oversized requests",async()=>{
  assert.equal((await save({...first,amount:55})).status,400);
  assert.equal((await save({...first,expectedRevision:2147483646})).status,400);
  assert.equal((await save({...first,save:"x".repeat(91000)})).status,400);
  assert.equal((await load()).status,204);
});
test("SQLite revision is atomic under concurrent saves and emits a watch notice",async()=>{
  const res=await mf.dispatchFetch(url+"/v1/watch",{headers:{
    Upgrade:"websocket","Sec-WebSocket-Protocol":"floor.v1, auth."+token}});
  assert.equal(res.status,101);
  const ws=res.webSocket!;
  ws.accept();
  const event=new Promise(resolve=>ws.addEventListener("message",e=>resolve(notice.parse(JSON.parse(String(e.data))))));
  const attempts=await Promise.all([save(first),save(first)]);
  assert.deepEqual(attempts.map(r=>r.status).sort(),[200,409]);
  assert.deepEqual(await event,{revision:1,reason:"save"});
  ws.close(1000);
  const state=snapshot.parse(await (await load()).json());
  assert.equal(state.save,first.save);
  assert.equal(state.storySource,"local");
  assert.match(state.story,/14 min/);
  assert.equal((await save(checkpoint.parse({...first,expectedRevision:1,trigger:"quiet"}))).status,200);
  assert.equal((await save(first)).status,409);
});
test("independent towers, per-tower daily ceiling and revocation",async()=>{
  const key=randomBytes(32).toString("hex");
  await register(key);
  const read=()=>mf.dispatchFetch(url+"/v1/save",{headers:{Authorization:"Bearer "+key}});
  for(let i=0;i<40;i++) assert.equal((await read()).status,204);
  const limit=await read();
  assert.equal(limit.status,429);
  assert.ok(Number(limit.headers.get("Retry-After"))>0);
  assert.equal((await load()).status,200);
  const db=await mf.getD1Database("REGISTRY");
  await db.prepare("UPDATE tower_registry SET revoked=1").run();
  assert.equal((await load()).status,401);
});
