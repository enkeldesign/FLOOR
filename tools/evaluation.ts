// Fixed, synthetic tower histories. No credentials, account IDs or network.
import { job, localStory, type Job } from "../contracts/game.ts";
import { gemma, glm } from "../worker/src/models.ts";
import { requestBody, type Memory } from "../worker/src/stories.ts";

const series = [
  ["director","rush",[
    ["First queue",1,3,8,""], ["Just before opening",2,4,9,"s"],
    ["Third rush",3,16,19,"dd"], ["Shorter queue today",4,11,8,"ds"],
    ["Long wait in a small tower",5,5,28,"ms"], ["Full house",8,64,32,"dm"],
    ["Recurring problem",15,29,18,"dd"], ["Large tower at threshold",20,74,8,"sm"],
    ["Meeting after a queue",31,18,26,"md"], ["Queue after a quiet week",90,42,12,"s"]
  ]],
  ["dialogue","neighbour",[
    ["Two neighbours",1,2,0,""], ["One minute together",1,3,1,""],
    ["After the morning queue",2,8,17,"d"], ["Meeting again",3,5,0,"mm"],
    ["Before the queue builds",6,22,7,"sm"], ["Long wait together",7,2,28,"ms"],
    ["Quiet lobby",10,4,0,"ss"], ["Many new faces",12,60,2,"ds"],
    ["Another queue",21,31,15,"dd"], ["Back after a month",60,12,4,"md"]
  ]],
  ["reflection","closing",[
    ["A lonely evening",1,1,0,""], ["First day",1,7,3,""],
    ["Remembering a meeting",2,7,1,"m"], ["First busy day",2,17,13,"d"],
    ["Quieter tonight",3,17,0,"dm"], ["Same rhythm",6,6,0,"ss"],
    ["Exactly eight minutes",8,18,8,"ds"], ["Two meetings",14,12,5,"mm"],
    ["The queue persists",30,29,22,"dd"], ["Hundredth evening",100,52,4,"ms"]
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
