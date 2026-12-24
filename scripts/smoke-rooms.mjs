// Checks a running local stack: a host and a friend play in one room, the computer in the other seats.
// MASKYR_SERVER is the address a friend would type; with --full-match the eight minutes are played
// out and the result is read back from both accounts.
import assert from "node:assert/strict";
import {randomBytes} from "node:crypto";
import {setTimeout as delay} from "node:timers/promises";

const server=process.env.MASKYR_SERVER??"127.0.0.1";
const api=`http://${server}:${process.env.MASKYR_API_PORT??"8080"}`;
const game=`${server}:8099`;
const full=process.argv.includes("--full-match");

async function call(url,method,token,body){
 const headers={"X-Maskyr-Local":"1",...(token?{Authorization:"Bearer "+token}:{})};
 if(body)headers["Content-Type"]="application/json";
 const response=await fetch(url,{method,headers,body:body?JSON.stringify(body):undefined});
 const text=await response.text();
 return {status:response.status,value:text?JSON.parse(text):null};
}
async function player(){
 const name="room"+randomBytes(6).toString("hex");
 const created=await call(api+"/api/accounts","POST",null,{userName:name,password:randomBytes(12).toString("hex")});
 assert.equal(created.status,200,"account creation failed");
 const token=created.value.accessToken;
 const home=await call(api+"/api/game/home","GET",token);
 assert.equal(home.status,200,"no home");
 return {name,token,grant:home.value.grant};
}
async function connect(matchId,ticket,character){
 const seat={last:null,closed:false};
 const socket=new WebSocket(`ws://${game}/vertical/match/${matchId}`);
 socket.onmessage=e=>{seat.last=JSON.parse(e.data);};
 socket.onclose=()=>{seat.closed=true;};
 await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=()=>reject(new Error("socket refused"));});
 socket.send(JSON.stringify({version:2,ticket,catalog:"social-v2",character}));
 seat.socket=socket;
 return seat;
}
async function until(condition,message,seconds=10){
 for(let i=0;i<seconds*20;i++){if(condition())return;await delay(50);}
 assert.fail(message);
}

const host=await player(),friend=await player();
const mode=full?"manhunt":"wanted";
const made=await call(`http://${game}/training/room`,"POST",null,
 {character:"noble",palette:8,difficulty:"beginner",mode,profileGrant:host.grant,name:host.name});
assert.equal(made.status,200,"room refused");
const joined=await call(`http://${game}/training/room/${made.value.code}/join`,"POST",null,
 {character:"scholar",profileGrant:friend.grant,name:friend.name});
assert.equal(joined.status,200,"the friend cannot join");
let view=(await call(`http://${game}/training/room`,"GET",joined.value.ticket)).value;
assert.deepEqual(view.members.map(m=>[m.name,m.character,m.host,m.you]),
 [[host.name,"noble",true,false],[friend.name,"scholar",false,true]]);
assert.equal((await call(`http://${game}/training/room/start`,"POST",joined.value.ticket)).status,409,"only the host starts");
assert.equal((await call(`http://${game}/training/room/start`,"POST",made.value.ticket)).status,204);
view=(await call(`http://${game}/training/room`,"GET",joined.value.ticket)).value;
assert.equal(view.playing,true);

const first=await connect(view.matchId,made.value.ticket,"noble");
const second=await connect(view.matchId,joined.value.ticket,"scholar");
await until(()=>first.last?.state==="running"&&second.last?.state==="running","the match did not start");
assert.notEqual(first.last.self.entityId,second.last.self.entityId);
assert.equal(first.last.mode,mode);
second.socket.send(JSON.stringify({version:2,sequence:1,x:0,z:1,run:false,action:"none",target:0,link:0}));
await until(()=>second.last.self.ack===1,"the friend's command was not applied");
assert.equal(first.last.self.ack,0);

if(full){
 await until(()=>first.last.state==="finished"&&second.last.state==="finished","the match did not finish",600);
 const result=(await call(`http://${game}/training/result/${view.matchId}`,"GET",joined.value.ticket)).value;
 assert.equal(result.you,2);
 assert.deepEqual(result.scores.map(s=>s.bot),[false,false,true,true]);
 assert.ok(["1,2","3,4","1,2,3,4"].includes(result.winners.join()),"manhunt is won by a team");
 for(const [person,slot] of [[host,1],[friend,2]]){
  let entry=null;
  for(let i=0;i<50&&!entry;i++){
   await delay(200);
   entry=(await call(api+"/api/game/home","GET",person.token)).value.history.find(m=>m.matchId===view.matchId)??null;
  }
  assert.ok(entry,"the finished match was not saved");
  assert.deepEqual([entry.kind,entry.mode,entry.xp,entry.score],["training","manhunt",0,result.scores[slot-1].score]);
  assert.equal(entry.outcome,result.winners.length===4?"Draw":result.winners.includes(slot)?"Victory":"Defeat");
 }
 console.log("SAVED_ROOM_MATCH",JSON.stringify({winners:result.winners,scores:result.scores.map(s=>s.score)}));
}
first.socket.close();second.socket.close();
assert.equal((await call(`http://${game}/training/room/leave`,"POST",joined.value.ticket)).status,204);
assert.equal((await call(`http://${game}/training/room/leave`,"POST",made.value.ticket)).status,204);
for(const person of [host,friend])
 assert.equal((await call(api+"/api/sessions/current","DELETE",person.token)).status,204);
console.log("ROOMS_SMOKE_OK",server,full?"full match saved for both players":"two players and the computer");
