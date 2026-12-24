// Checks a running local stack: the test player, account creation and the link from a
// training match to the account. With --full-match it plays out the eight minutes and
// reads the saved result back.
import assert from "node:assert/strict";
import {randomBytes} from "node:crypto";
import {setTimeout as delay} from "node:timers/promises";

const api="http://127.0.0.1:"+(process.env.MASKYR_API_PORT??"8080");
const training="http://127.0.0.1:8099";
const full=process.argv.includes("--full-match");

async function call(path,method,token,body){
 const response=await fetch(api+path,{method,headers:{...(body?{"Content-Type":"application/json"}:{}),...(token?{Authorization:"Bearer "+token}:{})},body:body?JSON.stringify(body):undefined});
 const text=await response.text();
 return {status:response.status,value:text?JSON.parse(text):null};
}

const seeded=await call("/api/sessions","POST",null,{userName:"user1",password:"user1"});
assert.equal(seeded.status,200,"user1 cannot sign in");
assert.equal((await call("/api/sessions/current","DELETE",seeded.value.accessToken)).status,204);

const name="smoke"+randomBytes(6).toString("hex"),password=randomBytes(12).toString("hex");
const created=await call("/api/accounts","POST",null,{userName:name,password});
assert.equal(created.status,200);
const token=created.value.accessToken;
assert.equal((await call("/api/players/me/account","GET",token)).value.userName,name);

const grant=await call("/api/players/me/training-grants","POST",token);
assert.equal(grant.status,200);
const allocation=await fetch(training+"/training/session",{method:"POST",headers:{"Content-Type":"application/json","X-Maskyr-Local":"1"},
 body:JSON.stringify({character:"scholar",palette:8,difficulty:"beginner",mode:"contract",profileGrant:grant.value.grant})});
assert.equal(allocation.status,200,"training session refused");
const session=await allocation.json();
const socket=new WebSocket("ws://127.0.0.1:8099/vertical/match/"+session.matchId);
let last=null,failed=false;
socket.onmessage=e=>{last=JSON.parse(e.data);};
socket.onerror=()=>{failed=true;};
await new Promise(resolve=>{socket.onopen=resolve;});
socket.send(JSON.stringify({version:2,ticket:session.ticket,catalog:"social-v2",character:"scholar"}));
for(let i=0;i<100&&!last;i++)await delay(50);
assert.ok(last&&!failed,"no training frame");

if(full){
 const deadline=Date.now()+600_000;
 while(last.state!=="finished"&&Date.now()<deadline&&!failed)await delay(1000);
 assert.equal(last.state,"finished","the match did not finish");
 let entry=null;
 for(let i=0;i<50&&!entry;i++){
  await delay(200);
  entry=(await call("/api/players/me/matches?limit=5","GET",token)).value.items.find(m=>m.matchId===session.matchId)??null;
 }
 assert.ok(entry,"the finished match was not saved");
 assert.deepEqual([entry.kind,entry.mode,entry.awardedXp,entry.score,entry.training.character,entry.training.difficulty],
  ["training","contract",0,last.self.score,"scholar","beginner"]);
 const row=(await call("/api/players/me/statistics","GET",token)).value.modes.find(m=>m.kind==="training");
 assert.equal(row.completed,1);
 assert.equal((await call("/api/players/me/progression","GET",token)).value.totalXp,0);
 console.log("SAVED_MATCH",JSON.stringify({score:entry.score,outcome:entry.outcome,...entry.training}));
}
socket.close();
await fetch(training+"/training/session/"+session.matchId+"/leave",{method:"POST",headers:{"X-Maskyr-Local":"1",Authorization:"Bearer "+session.ticket}});
assert.equal((await call("/api/sessions/current","DELETE",token)).status,204);
assert.equal((await call("/api/players/me/account","GET",token)).status,401);
console.log("ACCOUNTS_SMOKE_OK",full?"full match saved":"account and training session");
