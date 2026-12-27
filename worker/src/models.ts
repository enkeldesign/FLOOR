// Neurons per million tokens, checked 2026-12-27. No partner model fallback.
export const gemma = "@cf/google/gemma-4-26b-a4b-it";
export const glm = "@cf/zai-org/glm-4.7-flash";
const prices = {
  [gemma]: { input: 9091, output: 27273 },
  [glm]: { input: 5500, output: 36400 }
} as const;
export type Model = keyof typeof prices;
export function isModel(value:unknown): value is Model {
  return typeof value === "string" && Object.hasOwn(prices,value);
}

// Use actual token counts at the uncached rate. Never refund on a guessed
// token count, a provider change, or a partial/malformed usage report.
export function estimate(model:Model, usage:unknown): number | null {
  if (!isModel(model) || !usage || typeof usage !== "object") return null;
  const { prompt_tokens: input, completion_tokens: output, total_tokens: total } =
    usage as Record<string,number>;
  if (![input,output].every(n=>Number.isSafeInteger(n) && n>0 && n<=1_000_000) ||
      (total !== undefined && total !== input + output)) return null;
  const rates = prices[model];
  return Math.ceil((input * rates.input + output * rates.output) / 1_000_000);
}
