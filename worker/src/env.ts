import type { AccountBudget } from "./account.ts";
import type { Tower, DailyBudget } from "./index.ts";
import type { Job } from "../../contracts/game.ts";

export interface Env {
  STAGE: "dev" | "staging" | "production";
  TOWERS: DurableObjectNamespace<Tower>;
  BUDGET: DurableObjectNamespace<DailyBudget>;
  REGISTRY: D1Database;
  JOBS: Queue<Job>;
  GATEWAY: string;
  // No remote AI binding in offline/dev builds. The only inference path
  // is the Gateway chat endpoint, provisioned separately after review.
  AI_ENABLED: string;
  AI_MODEL?: string;
  ACCOUNT_BUDGET?: DurableObjectNamespace<AccountBudget>;
  ACCOUNT_ID?: string;
  INFERENCE_TOKEN?: string;
  ARCHIVE_ENABLED: string;
  ARCHIVE?: R2Bucket;
}
