import { DurableObject } from "cloudflare:workers";
import { dayOf, dayMs, limits, neuronReserve } from "./policy.ts";
import { estimate, isModel, type Model } from "./models.ts";
import type { Job } from "../../contracts/game.ts";

type Stage = keyof typeof limits;
type Story = Exclude<Job["kind"],"archive">;
type MeterEnv = { OTHER_PROJECT_NEURONS: string };

// Every enabled stage binds this same private script and uses the same name.
// Other products can consume the allowance independently. Reserve at least
// 4,000 for them plus 1,000 for uncertainty in accounting and reset timing.
export class AccountBudget extends DurableObject<MeterEnv> {
  constructor(ctx:DurableObjectState, env:MeterEnv) {
    super(ctx,env);
    ctx.storage.sql.exec(`CREATE TABLE IF NOT EXISTS ledger (
      day INTEGER PRIMARY KEY, dev INTEGER, staging INTEGER, production INTEGER,
      blocked INTEGER);
      CREATE TABLE IF NOT EXISTS holds (
      id TEXT PRIMARY KEY, day INTEGER, stage TEXT, model TEXT, settled INTEGER);`);
  }

  reserve(stage:Stage, id:string, model:Model, kind:Story):boolean {
    const now = Date.now(), day = dayOf(now);
    const external = Number(this.env.OTHER_PROJECT_NEURONS);
    if (!Number.isSafeInteger(external) || external < 4000 ||
        !Object.hasOwn(limits,stage) || !isModel(model) ||
        !["director","dialogue","reflection"].includes(kind) ||
        typeof id !== "string" || !/^[a-z0-9:-]{1,120}$/.test(id) ||
        (day+1)*dayMs - now < 30_000) return false;
    // Extra cushion on this private service only. The standalone public
    // game shares the provider's actual Free allowance with every project.
    const cap = 9000 - external - 384;
    const factor = kind === "reflection" ? .40 : kind === "dialogue" ? .80 : 1;
    return this.ctx.storage.transactionSync(()=>{
      const sql = this.ctx.storage.sql;
      const row = sql.exec<{dev:number;staging:number;production:number;blocked:number}>(
        "SELECT dev,staging,production,blocked FROM ledger WHERE day=?", day).toArray()[0];
      if (!row) {
        sql.exec("DELETE FROM holds WHERE day<?",day-1);
        sql.exec("DELETE FROM ledger WHERE day<?",day-1);
        sql.exec("INSERT INTO ledger VALUES(?,0,0,0,0)",day);
      }
      const used = row ? row.dev+row.staging+row.production : 0;
      if (row?.blocked || used+neuronReserve > cap * factor ||
          (row?.[stage] ?? 0)+neuronReserve > limits[stage].neurons * factor) return false;
      const inserted = sql.exec("INSERT OR IGNORE INTO holds VALUES(?,?,?,?,0)",
        stage+":"+id,day,stage,model);
      if (!inserted.rowsWritten) return false;
      sql.exec(`UPDATE ledger SET ${stage}=${stage}+? WHERE day=?`,neuronReserve,day);
      return true;
    });
  }

  settle(stage:Stage,id:string,usage:unknown):boolean {
    if (!Object.hasOwn(limits,stage)) return false;
    const key = stage+":"+id;
    return this.ctx.storage.transactionSync(()=>{
      const sql = this.ctx.storage.sql;
      const hold = sql.exec<{day:number;model:Model}>(
        "SELECT day,model FROM holds WHERE id=? AND settled=0",key).toArray()[0];
      if (!hold || hold.day !== dayOf(Date.now())) return false;
      const amount = estimate(hold.model,usage);
      if (amount === null) return false;
      // Retain a rounding cushion and shut down further work on any overrun.
      const cost = Math.max(8,amount+1);
      sql.exec("UPDATE holds SET settled=1 WHERE id=?",key);
      sql.exec(`UPDATE ledger SET ${stage}=${stage}+?, blocked=MAX(blocked,?) WHERE day=?`,
        cost-neuronReserve, cost>neuronReserve ? 1 : 0,hold.day);
      return true;
    });
  }
}

export default { fetch: () => new Response(null,{status:404}) };
