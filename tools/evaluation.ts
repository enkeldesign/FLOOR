// Fixed, synthetic tower histories. No credentials, account IDs or network.
import { job, localStory, type Job } from "../contracts/game.ts";
import { gemma, glm } from "../worker/src/models.ts";
import { requestBody, type Memory } from "../worker/src/stories.ts";

const series = [
  ["director","rush",[
    ["Första kön",1,3,8,""], ["Strax före öppning",2,4,9,"s"],
    ["Tredje rusningen",3,16,19,"dd"], ["Kortare kö i dag",4,11,8,"ds"],
    ["Lång väntan i litet hus",5,5,28,"ms"], ["Fullt hus",8,64,32,"dm"],
    ["Återkommande problem",15,29,18,"dd"], ["Stora huset vid gränsen",20,74,8,"sm"],
    ["Mötet efter kön",31,18,26,"md"], ["Kön efter en lugn vecka",90,42,12,"s"]
  ]],
  ["dialogue","neighbour",[
    ["Två grannar",1,2,0,""], ["En minut ihop",1,3,1,""],
    ["Efter morgonkön",2,8,17,"d"], ["Återseende",3,5,0,"mm"],
    ["Innan kön växer",6,22,7,"sm"], ["Lång väntan ihop",7,2,28,"ms"],
    ["Tyst lobby",10,4,0,"ss"], ["Många nya ansikten",12,60,2,"ds"],
    ["Ännu en kö",21,31,15,"dd"], ["Tillbaka efter en månad",60,12,4,"md"]
  ]],
  ["reflection","closing",[
    ["En ensam kväll",1,1,0,""], ["Första dagen",1,7,3,""],
    ["Minnet av ett möte",2,7,1,"m"], ["Första rusningsdagen",2,17,13,"d"],
    ["Lugnare i kväll",3,17,0,"dm"], ["Samma rytm",6,6,0,"ss"],
    ["Precis åtta minuter",8,18,8,"ds"], ["Två möten",14,12,5,"mm"],
    ["Kön består",30,29,22,"dd"], ["Hundrade kvällen",100,52,4,"ms"]
  ]]
] as const;
const kinds:Record<string,string> = {d:"director", m:"dialogue", s:"reflection"};
export const cases = series.flatMap(([kind,trigger,rows],group) =>
  rows.map(([label,day,people,waitMinutes,history],i) => {
    const revision = group*10+i+1;
    const input:Job = job.parse({tower:"11a032a5-0536-412e-b158-af312aa0b152",
      revision,kind,day,people,waitMinutes});
    const context:Memory[] = [...history].map((k,index)=>({kind:kinds[k], day:day-index-1}));
    const local = localStory(trigger,waitMinutes,people);
    return {label,input,context,local};
  })
);

// Print matched prompts in alternating order. Review labels are never model input.
if (import.meta.main) {
  for (const [i,c] of cases.entries()) {
    for (const model of i%2 ? [glm,gemma] : [gemma,glm]) {
      console.log(JSON.stringify({id:i+1,label:c.label,request:JSON.parse(requestBody(c.input,model,c.context))}));
    }
  }
}
