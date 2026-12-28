import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Miniflare,convertV4MiniflareOptions } from "miniflare";
import pilot from "../../worker/voices/index.js";
import { gemma } from "../../worker/src/models.ts";

test("dev voice scenes use one bounded D1 hold, no private text and a strict response",async t=>{
  const mf=new Miniflare(convertV4MiniflareOptions({workers:[{
    name:"voices",modules:true,script:"export default {fetch(){return new Response()}}",
    compatibilityDate:"2026-09-01",d1Databases:{DB:"voices"}
  }]}));
  t.after(()=>mf.dispose());
  const db=await mf.getD1Database("DB");
  await db.prepare(readFileSync("worker/voices/ledger.sql","utf8")).run();
  let time = Date.UTC(2026,11,28,12);
  t.mock.method(Date,"now",()=>time);
  const local="https://enkeldesign.github.io";
  const valid={topic:"noise",line:"I hear every chair.",wish:"Just a little quiet."};
  let calls=0, output:any=valid, reported=gemma+"-external";
  const env = {DB:db,AI:{async run(model:string,inputs:any,options:any) {
    calls++;
    assert.equal(model,gemma);
    assert.deepEqual(options.gateway,{id:"floor-stories-dev",cacheTtl:300,collectLog:false});
    assert.equal(inputs.response_format.type,"json_schema");
    assert.equal(inputs.response_format.json_schema.strict,true);
    assert.equal(inputs.chat_template_kwargs.enable_thinking,false);
    assert.match(inputs.messages[0].content,/British English/);
    assert.doesNotMatch(inputs.messages[1].content,/on your mind|make your day better/i);
    assert.equal(inputs.stream,false);
    assert.ok(JSON.stringify(inputs).length<2500);
    return {model:reported,choices:[{finish_reason:"stop",message:{content:JSON.stringify(output)}}],usage:{prompt_tokens:316,completion_tokens:63}};
  }}};
  const query=(body="noise:0:1",origin=local,path="voice")=>pilot.fetch(new Request("https://voices.test/v2/"+path,{
    method:"POST",headers:{Origin:origin,"Content-Type":"text/plain","Content-Length":String(body.length)},body
  }),env);
  assert.equal((await query("noise:0:1","https://other.invalid")).status,403);
  for(const name of ["__proto__:0:1","voice:0:1","noise:2:5","noise:0:1 plus text","Alva Lind","a".repeat(90)])
    assert.equal((await query(name)).status,400);
  assert.equal(calls,0);
  // Both the original and the first English prompt still count towards the cap.
  const echo={topic:"noise",line:"What’s on your mind?",wish:"What would make your day better?"};
  for (const key of ["noise:0:1","en:noise:0:1"])
    await db.prepare("INSERT INTO floor_voice_v1 VALUES (?,?,?,?,?)")
      .bind(Math.floor(time/86400000),key,Math.floor(time/1000)-61,16,JSON.stringify(echo)).run();
  const results=await Promise.all(Array.from({length:6},()=>query()));
  assert.equal(calls,1);
  assert.ok(results.some(r=>r.status===200));
  const cached=await query();
  assert.equal(cached.headers.get("Access-Control-Allow-Origin"),local);
  assert.deepEqual(await cached.json(),{...valid,source:"saved",scene:"noise:0:1"});
  assert.equal((await query("noise:1:0")).status,429);
  assert.equal(await db.prepare("SELECT sum(units) AS used FROM floor_voice_v1").first("used"),48);
  for (const [i,rejected] of [{...valid,action:"buy"},{...valid,topic:"queue"},{...valid,line:"<script>"},
      {...valid,wish:"Give me 500 kronor."},{...valid,line:"Hello\nmy friend."}].entries()){
    output=rejected;
    time+=65000;
    const key=["0:0","0:2","1:0","1:1","1:2"][i];
    assert.equal((await query("noise:"+key)).status,502);
  }
  time+=65000;
  assert.equal((await query("noise:2:1")).status,429);
  time=Date.UTC(2026,11,28,23,59,50);
  assert.equal((await query("noise:2:1")).status,429);
  time=Date.UTC(2026,11,29);
  output=valid;
  assert.equal((await query()).status,200);
  assert.equal(calls,7);
  for (const other of [gemma+"-external-extra","@cf/zai-org/glm-4.7-flash",""]) {
    time+=65000;
    reported=other;
    assert.equal((await query("noise:1:"+(calls-7))).status,502);
  }
  time+=65000;
  reported=gemma;
  assert.equal((await query("noise:2:1")).status,200);
  time+=65000;
  output={...valid,line:"Jag hör varje stol."};
  assert.equal((await query("noise:2:2")).status,502);
  time=Date.UTC(2026,11,30,12);
  for (const [i,repeated] of [echo,{...valid,line:"What's on your mind now?"},{...valid,wish:echo.wish}].entries()){
    output=repeated;
    time+=65000;
    assert.equal((await query("noise:0:"+i)).status,502);
    assert.equal((await query("noise:0:"+i)).status,429);
  }
  const direct = (scene="pads:0:1")=>query(scene,local,"director");
  time=Date.UTC(2026,11,31,12);
  assert.equal((await direct("noise:0:1")).status,400);
  assert.equal((await query("pads:0:1")).status,400);
  assert.equal((await direct("shelf:0:1 + words")).status,400);
  const debate = {topic:"pads",lean:"back",line:"I want a little quiet.",wish:"The felt will wear away."};
  output=debate;
  const before=calls;
  assert.deepEqual(await (await direct()).json(),{...debate,source:"gateway",scene:"pads:0:1"});
  assert.equal((await query()).status,429);
  assert.deepEqual(await (await direct()).json(),{...debate,source:"saved",scene:"pads:0:1"});
  assert.equal(calls,before+1);
  for (const [i,rejected] of [{...debate,lean:"approve"},{...debate,action:"buy"},{...debate,topic:"rush"}].entries()){
    output=rejected;
    time+=65000;
    assert.equal((await direct("pads:1:"+i)).status,502);
  }
});
