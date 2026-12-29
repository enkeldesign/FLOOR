import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Miniflare,convertV4MiniflareOptions } from "miniflare";
import { moments } from "../../web/wwwroot/moments.js";
import pilot from "../../worker/voices/index.js";
import { gemma } from "../../worker/src/models.ts";

test("voice scenes share actual Workers Free capacity, deduplicate and validate responses",async t=>{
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
  let calls=0, output:any=valid, reported=gemma+"-external", lastPrompt="";
  const env = {DB:db,AI:{async run(model:string,inputs:any,options:any) {
    calls++;
    lastPrompt=inputs.messages[1].content;
    assert.equal(model,gemma);
    assert.deepEqual(options.gateway,{id:"floor-stories-dev",cacheTtl:300,collectLog:false});
    assert.equal(inputs.response_format.type,"json_schema");
    assert.equal(inputs.response_format.json_schema.strict,true);
    if(inputs.response_format.json_schema.name==="debate"){
      assert.deepEqual(inputs.response_format.json_schema.schema.required,["topic","support","objection","lean"]);
      assert.match(inputs.messages[1].content,/argue FOR.*argue AGAINST/);
    }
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
  // Old approximate units can exceed the old ceiling and must never reject a real request.
  const echo={topic:"noise",line:"What’s on your mind?",wish:"What would make your day better?"};
  for (const key of ["noise:0:1","en:noise:0:1"])
    await db.prepare("INSERT INTO floor_voice_v1 VALUES (?,?,?,?,?)")
      .bind(Math.floor(time/86400000),key,Math.floor(time/1000)-61,384,JSON.stringify(echo)).run();
  const results=await Promise.all(Array.from({length:6},()=>query()));
  assert.equal(calls,1);
  assert.ok(results.some(r=>r.status===200));
  const cached=await query();
  assert.equal(cached.headers.get("Access-Control-Allow-Origin"),local);
  assert.deepEqual(await cached.json(),{...valid,source:"saved",scene:"noise:0:1"});
  assert.equal((await query("noise:2:0")).status,200);
  assert.equal(calls,2);
  assert.equal(await db.prepare("SELECT sum(units) AS used FROM floor_voice_v1").first("used"),768);
  for (const [i,rejected] of [{...valid,action:"buy"},{...valid,topic:"queue"},{...valid,line:"<script>"},
      {...valid,wish:"Give me 500 kronor."},{...valid,line:"Hello\nmy friend."}].entries()){
    output=rejected;
    time+=65000;
    const key=["0:0","0:2","1:0","1:1","1:2"][i];
    assert.equal((await query("noise:"+key)).status,502);
  }
  time+=65000;
  output=valid;
  assert.equal((await query("noise:2:1")).status,200);
  time=Date.UTC(2026,11,28,23,59,50);
  assert.equal((await query("noise:2:2")).status,200);
  time=Date.UTC(2026,11,29);
  output=valid;
  assert.equal((await query()).status,200);
  assert.equal(calls,10);
  for (const other of [gemma+"-external-extra","@cf/zai-org/glm-4.7-flash",""]) {
    time+=65000;
    reported=other;
    assert.equal((await query("noise:1:"+(calls-10))).status,502);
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
  const support="Yes, I could finally sleep through breakfast.";
  const objection="No, the felt will wear away.";
  const debate={topic:"pads",lean:"back",support,objection};
  const shown={topic:"pads",lean:"back",line:support,wish:objection};
  const old={topic:"pads",lean:"pass",line:"The felt wears out.",wish:"I would miss the money."};
  await db.prepare("INSERT INTO floor_voice_v1 VALUES (?,?,?,?,?)")
    .bind(Math.floor(time/86400000),"gm:1:pads:0:1",Math.floor(time/1000)-61,16,JSON.stringify(old)).run();
  output=debate;
  const before=calls;
  assert.deepEqual(await (await direct()).json(),{...shown,source:"gateway",scene:"pads:0:1"});
  output=valid;
  assert.equal((await query()).status,200);
  assert.deepEqual(await (await direct()).json(),{...shown,source:"saved",scene:"pads:0:1"});
  assert.equal(calls,before+2);
  assert.equal(await db.prepare("SELECT sum(units) AS used FROM floor_voice_v1 WHERE day=?")
    .bind(Math.floor(time/86400000)).first("used"),16);
  time+=65000;
  output={...debate,lean:"pass"};
  assert.deepEqual(await (await direct("pads:0:2")).json(),
    {topic:"pads",lean:"pass",line:objection,wish:support,source:"gateway",scene:"pads:0:2"});
  for (const [i,rejected] of [{...debate,lean:"approve"},{...debate,action:"buy"},{...debate,topic:"rush"}].entries()){
    output=rejected;
    time+=65000;
    assert.equal((await direct("pads:1:"+i)).status,502);
  }
  time=Date.UTC(2027,0,1,12);
  for(const [i,rejected] of [old,{...debate,support:"No, I want to save the money."},
      {...debate,objection:"Yes, it would be lovely."},{...debate,objection:support.replace("Yes,","No,")}].entries()){
    output=rejected;
    time+=65000;
    const scene="pads:"+Math.floor(i/3)+":"+(i%3);
    assert.equal((await direct(scene)).status,502);
    assert.equal((await direct(scene)).status,429);
  }
  const chat=(scene:string)=>pilot.fetch(new Request("https://voices.test/v3/voice",{
    method:"POST",headers:{Origin:local,"Content-Type":"text/plain","Content-Length":String(scene.length)},body:scene
  }),env);
  const oldCount=calls;
  for(const scene of ["noise:0:1","visit:0:1:0","bird:4:1:0","bird:0:6:0","bird:0:1:3","bird:0:1:0:Sven",
    "bird:0:1:0\n","constructor:0:1:0","__proto__:0:1:0","Sven runs a shop"])
    assert.equal((await chat(scene)).status,400);
  assert.equal(calls,oldCount);
  for(const [topic,parts] of Object.entries(moments)){
    time+=65000;
    const scene=topic+":2:5:0";
    output={topic,line:parts[2].replace("{clerk}","the person behind the counter").replace("{friend}","my friend"),wish:parts[3]};
    assert.equal((await chat(scene)).status,200,topic);
    for (const phrase of [parts[1],output.line,output.wish]) assert.ok(lastPrompt.includes(phrase),topic);
    assert.match(lastPrompt,/evening/);
    assert.doesNotMatch(lastPrompt,/[{}]|undefined|Sven|Malte|floor [0-9]|small thing you notice/);
    if(topic==="bird") assert.match(lastPrompt,/wind-up bird.*person behind the counter/);
    assert.deepEqual(await (await chat(scene)).json(),{...output,source:"saved",scene});
  }
  assert.equal(calls,oldCount+Object.keys(moments).length);
  for(const line of ["The lift smells of river mist.","As an AI I can help with the lift.","The lift and {peer}.","Where is the lift?"]){
    time+=65000;
    output={topic:"desk",line,wish:"I untangle the cables."};
    assert.equal((await chat("desk:0:0:1")).status,502);
  }
  // Real drift from playtesting. Neither a plausible opening nor a valid
  // response shape is enough without the right answer to the question.
  for (const [topic,line,wish] of [
    ["counter",moments.counter[2],"I struggle with the quiet sometimes."],
    ["clock",moments.clock[2],"I am tired."],
    ["counter","I dropped it. It keeps the tea from getting lonely.",moments.counter[3]],
    ["bird","I have the note.","The grandaddy of them all."],
    ["bird",moments.bird[3],moments.bird[2]]
  ]) {
    time+=65000;
    output={topic,line,wish};
    assert.equal((await chat(topic+":0:0:1")).status,502);
  }
  const key="counter:2:0:0";
  await db.prepare("INSERT INTO floor_voice_v1 VALUES (?,?,?,?,?)")
    .bind(Math.floor(time/86400000),"en:3:"+key,Math.floor(time/1000)-61,0,
      JSON.stringify({topic:"counter",line:"I dropped it.",wish:"I struggle with the quiet sometimes."})).run();
  output={topic:"counter",line:"I put it in the window and three people made offers.",
    wish:"I promised to save it. I’m rather enjoying the singing, too."};
  assert.deepEqual(await (await chat(key)).json(),{...output,source:"gateway",scene:key});
});

test("family bursts, provider refusal, same-day retry and cached dialogue",async t=>{
  const mf=new Miniflare(convertV4MiniflareOptions({workers:[{
    name:"voices",modules:true,script:"export default {fetch(){return new Response()}}",
    compatibilityDate:"2026-09-01",d1Databases:{DB:"voices"}
  }]}));
  t.after(()=>mf.dispose());
  const db=await mf.getD1Database("DB");
  await db.prepare(readFileSync("worker/voices/ledger.sql","utf8")).run();
  let time=Date.UTC(2026,11,28,20), calls=0, exhausted=false;
  t.mock.method(Date,"now",()=>time);
  const env={DB:db,AI:{async run(_model:string,input:any){
    calls++;
    if(exhausted) throw new Error("Provider allowance exhausted");
    const topic=input.response_format.json_schema.schema.properties.topic.enum[0];
    if(topic==="shifts") assert.match(input.messages[1].content,/trying staggered shifts/);
    return {response:{topic,line:"I can hear a bird.",wish:"I would love a feeder."}};
  }}};
  const query=(body:string)=>pilot.fetch(new Request("https://voices.test/v2/voice",{
    method:"POST",headers:{Origin:"https://enkeldesign.github.io","Content-Type":"text/plain",
      "Content-Length":String(body.length)},body
  }),env);
  const keys=["noise","quiet","commute","home","office","queue","postcard","lanterns","stairs",
    "garden","visit","cafe","shop","read"].map(topic=>topic+":0:1");
  const results=await Promise.all(keys.map(query));
  assert.equal(calls,12);
  assert.equal(results.filter(r=>r.status===200).length,12);
  assert.equal(results.filter(r=>r.status===429).length,2);
  const ready=keys[results.findIndex(r=>r.status===200)];
  const unavailable=keys[results.findIndex(r=>r.status===429)];
  time+=61000;
  exhausted=true;
  const refusal=await query(unavailable);
  assert.equal(refusal.status,503);
  assert.deepEqual(await refusal.json(),{source:"local"});
  assert.equal((await query(unavailable)).status,429);
  assert.equal((await query(ready)).status,200);
  assert.equal(calls,13);
  time+=61000;
  exhausted=false;
  assert.equal((await query(unavailable)).status,200);
  assert.equal(calls,14);
  assert.equal((await query("shifts:0:0")).status,200);
  assert.equal((await query("flex:0:0")).status,200);
  assert.equal(calls,16);
});
