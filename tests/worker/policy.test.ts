import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { display, flows, localStory, job, checkpoint, type Job } from "../../contracts/game.ts";
import { triggerKind, dayOf, limits, neuronReserve, nextCounts } from "../../worker/src/policy.ts";
import { infer, requestBody } from "../../worker/src/stories.ts";

const cal = (value:string)=> dayOf(Date.parse(value));
const base = {requests:0,jobs:0,neurons:0};
const sample:Job = job.parse({tower:"068deb02-0923-48cb-ab46-770bb22cff10",revision:1,kind:"director",day:7,waitMinutes:14,people:6});
test("UTC rollover and hard limits span all stages",()=>{
  assert.equal(cal("2026-12-28T00:00:00Z")-cal("2026-12-27T23:59:59Z"),1);
  assert.ok(Object.values(limits).reduce((s,c)=>s+c.neurons,0)<10000);
  assert.ok(Object.values(limits).reduce((s,c)=>s+c.jobs*3,0)<10000);
  for(const key of ["dev","staging","production"] as const){
    const ceiling=limits[key];
    assert.equal(nextCounts(key,{...base,requests:ceiling.requests},"request"),null);
    assert.equal(nextCounts(key,{...base,jobs:ceiling.jobs},"job"),null);
    assert.equal(nextCounts(key,{...base,neurons:ceiling.neurons-neuronReserve+1},"inference"),null);
    assert.equal(nextCounts(key,{...base,neurons:ceiling.neurons/2},"reflection"),null);
    assert.ok(nextCounts(key,{...base,neurons:ceiling.neurons/2},"inference"));
  }
});
test("events depend on actual pressure; all three fallbacks are typed",()=>{
  assert.equal(triggerKind("quiet",30,10),null);
  assert.equal(triggerKind("rush",7,20),null);
  assert.equal(triggerKind("neighbour",3,1),null);
  for(const kind of ["rush","neighbour","closing"] as const){
    const flow=triggerKind(kind,10,5)!;
    assert.notEqual(flow,"archive");
    const result=localStory(kind,10,5);
    assert.ok(flows[flow].safeParse(result).success);
    assert.equal(flows[flow].safeParse({...result,cash:123}).success,false);
    assert.ok(display(result).length>4);
    const payload=JSON.parse(requestBody({...sample,kind:flow}));
    assert.equal(payload.stream,false);
    assert.equal(payload.response_format.type,"json_schema");
    assert.equal(payload.response_format.json_schema.strict,true);
    assert.equal(payload.response_format.json_schema.schema.additionalProperties,false);
    assert.equal(JSON.stringify(payload).includes(sample.tower),false);
  }
  assert.equal(flows.dialogue.safeParse({tone:"calm",topic:"queue",line:"<b>Hello</b>"}).success,false);
});
test("no Gateway call on budget, stage, credentials or feature failure",async()=>{
  let called=0;
  const env:any={STAGE:"dev",AI_ENABLED:"1",ACCOUNT_ID:"a".repeat(32),INFERENCE_TOKEN:"mock",GATEWAY:"floor-stories-dev",
    BUDGET:{getByName:()=>({reserve:async()=>false})}};
  const send=async()=>{++called;return new Response("");};
  for (const patch of [{},{AI_ENABLED:"0"},{ACCOUNT_ID:""},{GATEWAY:"default"},{INFERENCE_TOKEN:null}])
    assert.equal(await infer({...env,...patch},sample,send),null);
  assert.equal(called,0);
  env.BUDGET.getByName=()=>({reserve:async()=>true});
  for (const result of ["{","{}",'{"headline":"extra","money":1}',JSON.stringify(localStory("rush",10,8))]) {
    const text=await infer(env,sample,async(url,init)=>{
      assert.match(String(url),/\/ai\/v1\/chat\/completions$/);
      assert.equal(new Headers(init!.headers).get("cf-aig-gateway-id"),"floor-stories-dev");
      return Response.json({choices:[{message:{content:result}}]});
    });
    assert.equal(text,result.includes("Morgon")?display(localStory("rush",10,8)):null);
  }
  assert.equal(await infer(env,sample,async()=>new Response(null,{status:429})),null);
});
test("environments are distinct, no paid resources bound or production route",()=>{
  const cfg=JSON.parse(readFileSync("wrangler.jsonc","utf8"));
  assert.equal(new Set(Object.values<any>(cfg.env).map(e=>e.name)).size,3);
  assert.deepEqual(cfg.migrations[0].new_sqlite_classes,["Tower","DailyBudget"]);
  for(const [name,env] of Object.entries<any>(cfg.env)){
    assert.equal(env.name,"floor-stories-"+name);
    assert.equal(env.vars.AI_ENABLED,"0");
    assert.equal(env.vars.ARCHIVE_ENABLED,"0");
    assert.equal(env.queues.producers[0].queue,env.name+"-jobs");
    assert.equal(env.queues.consumers[0].queue,env.name+"-jobs");
    assert.equal(env.d1_databases[0].database_name,env.name);
    assert.equal(env.workers_dev,name==="dev");
    assert.ok(!env.r2_buckets && !env.ai && !env.routes);
  }
});
