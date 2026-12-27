import { test } from "node:test";
import assert from "node:assert/strict";
import { cases } from "../../tools/evaluation.ts";
import { gemma, glm } from "../../worker/src/models.ts";
import { requestBody, validateStory } from "../../worker/src/stories.ts";
import { display } from "../../contracts/game.ts";

test("30 paired prompts exercise the real serializer, rules and local alternatives offline",()=>{
  assert.equal(cases.length,30);
  const prompts = new Set<string>();
  for (const kind of ["director","dialogue","reflection"])
    assert.equal(cases.filter(c=>c.input.kind === kind).length,10);
  for (const {input,context,local} of cases) {
    assert.ok(context.every(m=>m.day>0 && m.day<input.day));
    const a=JSON.parse(requestBody(input,gemma,context));
    const b=JSON.parse(requestBody(input,glm,context));
    assert.deepEqual(a.messages,b.messages);
    assert.deepEqual(a.response_format,b.response_format);
    assert.equal(b.chat_template_kwargs,undefined);
    assert.equal(validateStory(input,local),display(local));
    assert.equal(validateStory(input,{...local,grantMoney:900}),null);
    prompts.add(a.messages[1].content);
  }
  assert.equal(prompts.size,30);
});
