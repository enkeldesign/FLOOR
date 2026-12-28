import { display, flows, schema, type Job } from "../../contracts/game.ts";
import { aiReady, triggerKind } from "./policy.ts";
import { gemma, isModel, type Model } from "./models.ts";
import type { Env } from "./env.ts";

export type Memory = { kind:string; day:number };
export function requestBody(j:Job, model:Model = gemma, context:Memory[] = []) {
  if (j.kind === "archive" || !isModel(model)) throw new Error("Unsupported inference");
  const task = {
    director: "Write a small dilemma in the lift queue. Use caretaker and watch_lift or observe.",
    dialogue: "Give a neighbour one line on meeting in the lobby. Choose lobby" + (j.waitMinutes ? " or queue." : "."),
    reflection: "Sum up the evening in a short memory. Choose rhythm" + (j.waitMinutes ? " or waiting." : ".")
  }[j.kind];
  const body = JSON.stringify({
    model, stream:false, max_tokens:256, options:{rejectIfBusy:true},
    ...(model === gemma ? {chat_template_kwargs:{enable_thinking:false}} : {}),
    messages: [
      { role:"system", content:"Write warmly in British English only. Stick to the facts. Use only the requested JSON schema. No financial decisions, names or invented rooms." },
      { role:"user", content:task + " " + JSON.stringify({
        day:j.day, people:j.people, waitMinutes:j.waitMinutes,
        previous:context.slice(0,2).map(m=>({day:m.day,event:m.kind}))
      })}
    ],
    response_format:{
      type:"json_schema", json_schema:{name:j.kind,strict:true,schema:schema(flows[j.kind])}
    }
  });
  if (new TextEncoder().encode(body).length > 4096) throw new Error("Input budget");
  return body;
}

export function validateStory(j:Job, value:unknown) {
  if (j.kind === "archive") return null;
  const trigger = {director:"rush",dialogue:"neighbour",reflection:"closing"} as const;
  if (triggerKind(trigger[j.kind],j.waitMinutes,j.people) !== j.kind) return null;
  const parsed = flows[j.kind].safeParse(value);
  if (!parsed.success) return null;
  const story = parsed.data;
  // No evidence of a particular tenant, trade or noisy room in a rush summary.
  if ("suggestion" in story && (story.suggestion === "review_noise" || story.voice !== "caretaker")) return null;
  if ("topic" in story && (story.topic === "home" || (story.topic === "queue" && !j.waitMinutes))) return null;
  if ("theme" in story && (story.theme === "arrival" || (story.theme === "waiting" && !j.waitMinutes))) return null;
  return display(story);
}

export async function infer(env:Env, j:Job, send:typeof fetch = fetch, context:Memory[] = []) {
  const model = env.AI_MODEL;
  if (j.kind === "archive" || !aiReady(env) || !isModel(model) || !env.ACCOUNT_BUDGET) return null;
  const id = j.tower + ":" + j.revision + ":" + j.kind;
  try {
    const body = requestBody(j,model,context);
    const meter = env.ACCOUNT_BUDGET.getByName("account");
    if (!await meter.reserve(env.STAGE,id,model,j.kind)) return null;
    const res = await send("https://api.cloudflare.com/client/v4/accounts/" + env.ACCOUNT_ID + "/ai/v1/chat/completions", {
      method:"POST", body, signal:AbortSignal.timeout(6000),
      headers:{
        "Content-Type":"application/json", "cf-aig-gateway-id":env.GATEWAY,
        "cf-aig-cache-ttl":"300", "cf-aig-collect-log":"false",
        Authorization:"Bearer " + env.INFERENCE_TOKEN
      }
    });
    if (!res.ok) return null;
    const result = await res.json<{model?:string;usage?:unknown;choices?:{message?:{content?:unknown}}[]}>();
    if (result.model !== undefined && result.model !== model) return null;
    if (result.usage) await meter.settle(env.STAGE,id,result.usage);
    const message = result.choices?.[0]?.message?.content;
    if (typeof message !== "string" || message.length > 2048) return null;
    return validateStory(j,JSON.parse(message));
  } catch {
    // Failed or uncertain requests keep the reservation and the local story.
    return null;
  }
}
