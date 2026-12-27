import type { Env } from "./env.ts";
import type { Trigger, Job } from "../../contracts/game.ts";

export const limits = {
  dev:        { requests: 500, jobs: 50, neurons: 500, tower: 40 },
  staging:    { requests: 1500, jobs: 150, neurons: 1000, tower: 48 },
  production: { requests: 9500, jobs: 1300, neurons: 6000, tower: 64 }
};
export const dayMs = 86_400_000;
export const restMs = dayMs / 12;
export const neuronReserve = 64;
export const maxBytes = 90112;
export type Resource = "request" | "job" | "inference" | "reflection";
export interface Counts { requests:number; jobs:number; neurons:number }
export const dayOf = (time:number) => Math.floor(time / dayMs);

export function nextCounts(stage:Env["STAGE"], old:Counts, resource:Resource): Counts | null {
  const cap = limits[stage];
  if (!cap || !Object.hasOwn(limits,stage)) return null;
  const next = { ...old };
  switch (resource) {
    case "request": ++next.requests; break;
    case "job": ++next.jobs; break;
    case "reflection":
      if (next.neurons + neuronReserve > cap.neurons / 2) return null;
      next.neurons += neuronReserve;
      break;
    case "inference": next.neurons += neuronReserve; break;
    default: return null;
  }
  return next.requests <= cap.requests && next.jobs <= cap.jobs && next.neurons <= cap.neurons ? next : null;
}

export function triggerKind(trigger: Trigger, wait: number, population:number): Job["kind"] | null {
  if (trigger === "rush" && wait >= 8 && population >= 3) return "director";
  if (trigger === "neighbour" && population >= 2) return "dialogue";
  if (trigger === "closing" && population > 0) return "reflection";
  return null;
}

export function budget(env: Env) {
  return env.BUDGET.getByName("daily");
}
export function archiveReady(env: Env) {
  return env.ARCHIVE_ENABLED === "1" && !!env.ARCHIVE;
}
export function aiReady(env: Env) {
  return env.AI_ENABLED === "1" && !!env.INFERENCE_TOKEN &&
    /^[a-f0-9]{32}$/.test(env.ACCOUNT_ID ?? "") &&
    env.GATEWAY === "floor-stories-" + env.STAGE;
}
