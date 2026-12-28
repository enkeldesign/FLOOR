import { test } from "node:test";
import assert from "node:assert/strict";
import { Miniflare,convertV4MiniflareOptions } from "miniflare";
import { build } from "esbuild";
import { gemma } from "../../worker/src/models.ts";

test("one SQLite account actor admits simultaneous stages, prioritizes, reconciles once and rolls over", async()=>{
  // The HTTP harness and deterministic clock exist only in this test bundle.
  const bundle = await build({stdin:{resolveDir:process.cwd(),contents:`
    export {AccountBudget} from "./worker/src/account.ts";
    export default {async fetch(req,env) {
      const {method,args} = await req.json();
      const meter = env.ACCOUNT_BUDGET.getByName("account");
      if (method === "time") { now = args[0]; return Response.json(true); }
      return Response.json(await meter[method](...args));
    }};`},bundle:true,format:"esm",target:"es2023",external:["cloudflare:workers"],
    banner:{js:"let now=Date.UTC(2026,11,27,12); const clock=()=>now;"},define:{"Date.now":"clock"},write:false});
  const mf = new Miniflare(convertV4MiniflareOptions({workers:[{
    name:"account-test",modules:true,script:bundle.outputFiles[0].text,compatibilityDate:"2026-09-01",
    durableObjects:{ACCOUNT_BUDGET:{className:"AccountBudget",useSQLite:true}},
    bindings:{OTHER_PROJECT_NEURONS:"8416"}
  }]}));
  async function call(method:string,...args:unknown[]) {
    const res = await mf.dispatchFetch("https://test.invalid/",{method:"POST",body:JSON.stringify({method,args})});
    assert.equal(res.status,200);
    return res.json();
  }
  const stages=["dev","staging","production"];
  const hold=(stage:string,id:string,kind="director")=>call("reserve",stage,id,gemma,kind);
  try {
    assert.equal(await hold("dev","routine","reflection"),true);
    assert.equal(await hold("staging","more","reflection"),false);
    assert.equal(await hold("production","chat","dialogue"),true);
    assert.equal(await hold("staging","another","dialogue"),false);
    assert.equal(await hold("staging","urgent"),true);
    assert.equal(await hold("dev","limit"),false);
    assert.equal(await call("settle","staging","urgent",{prompt_tokens:-1,completion_tokens:3}),false);
    assert.equal(await hold("dev","limit"),false);
    const usage={prompt_tokens:120,completion_tokens:44};
    const results=await Promise.all([call("settle","staging","urgent",usage),call("settle","staging","urgent",usage)]);
    assert.equal(results.filter(Boolean).length,1);
    assert.equal(await hold("staging","urgent"),false);
    assert.equal(await hold("dev","final"),true);
    assert.equal(await hold("dev","full"),false);

    await call("time",Date.UTC(2026,11,28,0,0,1));
    const jobs=await Promise.all(Array.from({length:18},(_,i)=>hold(stages[i%3],"job"+i)));
    assert.equal(jobs.filter(Boolean).length,3);
    assert.equal(await call("settle","dev","final",usage),false);
    await call("time",Date.UTC(2026,11,28,23,59,45));
    assert.equal(await hold("dev","boundary"),false);
    await call("time",Date.UTC(2026,11,29));
    assert.equal(await hold("dev","too-large"),true);
    assert.equal(await call("settle","dev","too-large",{prompt_tokens:8000,completion_tokens:3}),true);
    assert.equal(await hold("staging","blocked"),false);
  } finally { await mf.dispose(); }
});
