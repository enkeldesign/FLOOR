import { z } from "zod";
import type { Env } from "./env.ts";
import { dayOf, dayMs, maxBytes } from "./policy.ts";

export function failure(status:number, code:string) {
  const headers = new Headers({ "Cache-Control":"no-store" });
  if (status === 429) {
    const now = Date.now();
    headers.set("Retry-After", String(Math.ceil(((dayOf(now)+1)*dayMs-now)/1000)));
  }
  return Response.json({ error: code }, { status, headers });
}
export async function body(request:Request) {
  if (!request.body || Number(request.headers.get("content-length")) > maxBytes) return null;
  const reader = request.body.getReader();
  const decoder = new TextDecoder("utf-8",{fatal:true});
  let bytes = 0, text = "";
  try {
    for (;;) {
      const part = await reader.read();
      if (part.done) return JSON.parse(text + decoder.decode());
      bytes += part.value.byteLength;
      if (bytes > maxBytes) { void reader.cancel(); return null; }
      text += decoder.decode(part.value,{stream:true});
    }
  } catch { return null; }
}

// Per-tower, randomly generated 256-bit capability. Never send the raw
// capability to a Durable Object, logs or the query string.
export async function authenticate(request:Request, env:Env, socket:boolean) {
  const header = socket ? request.headers.get("Sec-WebSocket-Protocol") : request.headers.get("Authorization");
  const match = (socket ? /^floor\.v1,\s*auth\.([a-f0-9]{64})$/ : /^Bearer ([a-f0-9]{64})$/).exec(header ?? "");
  if (!match) return null;
  const digest = await crypto.subtle.digest("SHA-256",new TextEncoder().encode(match[1]));
  const hash = Array.from(new Uint8Array(digest), b=>b.toString(16).padStart(2,"0")).join("");
  const id = await env.REGISTRY.prepare("SELECT tower_id FROM tower_registry WHERE token_hash=? AND revoked=0")
    .bind(hash).first<string>("tower_id");
  return z.uuid().safeParse(id).success ? id : null;
}
