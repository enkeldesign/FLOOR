// Create one private dev capability on disk. No remote calls or console token.
import { randomBytes, randomUUID, createHash } from "node:crypto";
import { mkdirSync, writeFileSync } from "node:fs";

const stage = process.argv[2];
if (!["local","dev"].includes(stage)) throw new Error("Choose local or dev");
const dir = ".floor-private/" + stage;
mkdirSync(".floor-private",{recursive:true,mode:0o700});
mkdirSync(dir,{mode:0o700}); // Refuse to overwrite an existing enrolment.
const token = randomBytes(32).toString("hex");
const digest = createHash("sha256").update(token).digest("hex");
const tower = randomUUID();
const row = "INSERT INTO tower_registry(tower_id,owner_id,token_hash) VALUES('" +
  tower + "','" + randomUUID() + "','" + digest + "');\n";
const opts = { flag:"wx",mode:0o600 };
writeFileSync(dir+"/tower.key",token,opts);
writeFileSync(dir+"/register.sql",row,opts);
writeFileSync(dir+"/revoke.sql","UPDATE tower_registry SET revoked=1 WHERE tower_id='"+tower+"';\n",opts);
console.log("Prepared a private enrolment in " + dir + ". No server changes.");
