// Dry builds are network-free. Production and staging stay unroutable by default.
import { readFileSync, mkdirSync, writeFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { resolve } from "node:path";
const config = JSON.parse(readFileSync("wrangler.jsonc","utf8"));
const [mode,stage] = process.argv.slice(2);
if (!["dry","configure"].includes(mode)) throw new Error("Expected dry or configure");
if (mode === "configure" && !Object.hasOwn(config.env,stage)) throw new Error("Unknown environment");
for (const [key, env] of Object.entries<any>(config.env)) {
  if (mode === "configure" && key !== stage) continue;
  const db = env.d1_databases[0];
  const id = process.env["FLOOR_D1_" + key.toUpperCase()] || db.database_id;
  if (mode === "configure" && !/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(id))
    throw new Error("Missing FLOOR_D1_" + key.toUpperCase());
  if (mode === "configure" && Object.keys(config.env).some(k =>
    k !== key && id === process.env["FLOOR_D1_" + k.toUpperCase()])) throw new Error("Database reuse");
  db.database_id = id;
}
if (mode === "configure") {
  // A local file with paths relative to this repository. No API keys.
  const env = config.env[stage];
  if (process.env.FLOOR_ARCHIVE === "1") {
    env.r2_buckets = [{binding:"ARCHIVE",bucket_name:env.name+"-history"}];
    env.vars.ARCHIVE_ENABLED = "1";
  }
  if (process.env.FLOOR_GATEWAY === "1") {
    const id = process.env.CLOUDFLARE_ACCOUNT_ID;
    if (!/^[a-f0-9]{32}$/.test(id ?? "")) throw new Error("Missing account id");
    env.vars.ACCOUNT_ID = id;
    env.vars.AI_ENABLED = "1";
    // Gateway chat completions use REST. AI binding is reserved for catalog tooling.
    env.ai = {binding:"AI"};
  }
  writeFileSync("wrangler.local.jsonc", JSON.stringify(config,null,2)+"\n");
} else {
  for (const stage of Object.keys(config.env)) {
    const out = resolve("dist/worker",stage);
    mkdirSync(out,{recursive:true});
    execFileSync(process.execPath,["node_modules/wrangler/bin/wrangler.js","deploy","--dry-run",
      "--env",stage,"--outdir",out],{stdio:"inherit"});
  }
}
