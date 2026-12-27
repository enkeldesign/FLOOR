import { display, flows, schema, type Job } from "../../contracts/game.ts";
import { aiReady, budget } from "./policy.ts";
import type { Env } from "./env.ts";

export function requestBody(j: Job) {
  if (j.kind === "archive") throw new Error("No archive inference");
  const task = {
    director: "Föreslå ett litet vardagsproblem vid hisskön.",
    dialogue: "Skriv en grannes korta replik i lobbyn.",
    reflection: "Sammanfatta kvällen i ett kort minne."
  }[j.kind];
  const body = JSON.stringify({
    model: "@cf/google/gemma-4-26b-a4b-it",
    stream: false, max_tokens: 256,
    messages: [
      { role: "system", content: "Skriv varmt på svenska. Endast JSON enligt angivet schema. Inga beslut om pengar." },
      { role: "user", content: task + " Dag " + j.day + ", " + j.people + " personer, väntetid " + j.waitMinutes + " min." }
    ],
    response_format: {
      type:"json_schema", json_schema:{name:j.kind,strict:true,schema:schema(flows[j.kind])}
    }
  });
  // Bound the entire request, including the schema, not just the prose.
  if (new TextEncoder().encode(body).length > 4096) throw new Error("Input budget");
  return body;
}

export async function infer(env:Env, j:Job, send:typeof fetch = fetch) {
  if (j.kind === "archive" || !aiReady(env)) return null;
  const body = requestBody(j);
  const permission = j.kind === "reflection" ? "reflection" : "inference";
  // A redelivery, a timeout and an invalid answer all spend their full reservation.
  if (!await budget(env).reserve(permission,j.tower)) return null;
  const res = await send("https://api.cloudflare.com/client/v4/accounts/" + env.ACCOUNT_ID + "/ai/v1/chat/completions", {
    method:"POST", body, signal:AbortSignal.timeout(6000),
    headers:{
      "Content-Type":"application/json", "cf-aig-gateway-id":env.GATEWAY,
      "cf-aig-cache-ttl":"300", "cf-aig-collect-log":"false",
      Authorization:"Bearer " + env.INFERENCE_TOKEN
    }
  });
  if (!res.ok) return null;
  const result = await res.json<{choices?: {message?:{content?:unknown}}[]}>();
  const message = result.choices?.[0]?.message?.content;
  if (typeof message !== "string" || message.length > 2048) return null;
  let json: unknown;
  try { json = JSON.parse(message); } catch { return null; }
  const parsed = flows[j.kind].safeParse(json);
  return parsed.success ? display(parsed.data) : null;
}
