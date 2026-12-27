import { z } from "zod";

export const triggers = ["quiet", "rush", "neighbour", "closing"] as const;
export type Trigger = typeof triggers[number];
const summary = {
  day: z.int().min(1).max(1_000_000),
  floors: z.int().min(0).max(1000),
  people: z.int().min(0).max(50_000),
  waitMinutes: z.int().min(0).max(1440),
  trigger: z.enum(triggers),
  save: z.string().min(4).max(87384).base64()
};
const revision = z.int().min(0).max(2147483646);
export const checkpoint = z.strictObject({
  expectedRevision: revision.max(2147483645), ...summary
});
export const snapshot = z.strictObject({
  revision, ...summary, catchupMinutes: z.int().min(0).max(120),
  story: z.string().max(512), storySource: z.enum(["local","gateway"])
});
export const notice = z.strictObject({ revision, reason: z.enum(["save","story","rest"]) });
export const job = z.strictObject({
  tower: z.uuid(), revision,
  kind: z.enum(["director","dialogue","reflection","archive"]),
  day: summary.day, waitMinutes: summary.waitMinutes, people: summary.people
});
export type Checkpoint = z.infer<typeof checkpoint>;
export type Snapshot = z.infer<typeof snapshot>;
export type Job = z.infer<typeof job>;

// Model output can only express flavour and a small set of UI intents.
// No model-provided IDs, amounts, code, HTML or direct mutations.
const text = (max: number) => z.string().min(1).max(max).regex(/^[^<>\u0000-\u001f]+$/u);
export const flows = {
  director: z.strictObject({
    headline: text(64), observation: text(180),
    voice: z.enum(["tenant","shopkeeper","caretaker"]),
    suggestion: z.enum(["watch_lift","review_noise","observe"])
  }),
  dialogue: z.strictObject({
    line: text(160), tone: z.enum(["calm","worried","delighted"]),
    topic: z.enum(["queue","home","lobby"])
  }),
  reflection: z.strictObject({
    memory: text(180), theme: z.enum(["arrival","rhythm","waiting"]),
    importance: z.int().min(1).max(5)
  })
};
export function schema(value: z.ZodType) {
  const { $schema, ...portable } = z.toJSONSchema(value,{target:"draft-7"});
  return portable;
}
export function localStory(trigger: Trigger, wait: number, people: number) {
  switch (trigger) {
    case "rush": return flows.director.parse({
      headline:"Morgon i motvind", observation:"Vid hissen räknar någon minuterna. Väntetiden är " + wait + " min.",
      voice:"caretaker", suggestion:"watch_lift"
    });
    case "neighbour": return flows.dialogue.parse({
      line: people > 1 ? "Vi ses varje morgon vid brevlådorna. I dag sa vi äntligen hej." : "Här tänker jag ställa en stickling.",
      tone:"calm",topic:"lobby"
    });
    case "closing": return flows.reflection.parse({
      memory: wait >= 8 ? "I kväll pratade grannarna om väntan vid hissen." : "Lugnet återvände när kvällsljuset föll.",
      theme: wait >= 8 ? "waiting" : "rhythm", importance: wait >= 8 ? 4 : 1
    });
    default: return null;
  }
}
export function display(story: ReturnType<typeof localStory>): string {
  if (!story) return "";
  if ("headline" in story) return story.headline + ". " + story.observation;
  return "line" in story ? story.line : story.memory;
}
