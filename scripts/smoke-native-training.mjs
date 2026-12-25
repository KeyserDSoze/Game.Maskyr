import assert from "node:assert/strict";
import {once} from "node:events";
import {setTimeout as delay} from "node:timers/promises";
const port=process.env.MASKYR_TRAINING_SMOKE_PORT??"8099";
assert.match(port,/^\d{4,5}$/);assert.ok(Number(port)>=1024&&Number(port)<=65535);
const base="http://127.0.0.1:"+port;
async function allocate(character,palette,headers={},difficulty,mode){
 return fetch(base+"/training/session",{method:"POST",headers:{"Content-Type":"application/json","X-Maskyr-Local":"1",...headers},body:JSON.stringify({character,palette,...(difficulty===undefined?{}:{difficulty}),...(mode===undefined?{}:{mode})})});
}
async function result(id,ticket,headers={}){
 return fetch(base+"/training/result/"+id,{headers:{...(ticket?{Authorization:"Bearer "+ticket}:{}),...headers}});
}
async function leave(session){
 return fetch(base+"/training/session/"+session.matchId+"/leave",{method:"POST",headers:{"X-Maskyr-Local":"1",Authorization:"Bearer "+session.ticket}});
}
async function connect(session,character){
 const socket=new WebSocket("ws://127.0.0.1:"+port+"/vertical/match/"+session.matchId);
 const frames=[];socket.addEventListener("message",e=>frames.push(JSON.parse(e.data)));
 await once(socket,"open");socket.send(JSON.stringify({version:2,ticket:session.ticket,catalog:"social-v2",character}));
 for(let i=0;i<100&&!frames.length;i++)await delay(50);
 assert.ok(frames.length>0);
 return {socket,frames};
}
assert.equal((await fetch(base+"/health/training")).status,200);
assert.equal((await allocate("noble",6,{Origin:"https://example.test"})).status,400);
assert.equal((await allocate("unknown",6)).status,409);
assert.equal((await allocate("noble",6,{},"impossible")).status,409);
let first=await allocate("merchant",8,{},"expert");assert.equal(first.status,200);first=await first.json();
assert.equal(first.difficulty,"expert");
assert.equal((await result(first.matchId,first.ticket)).status,404);
assert.equal((await result(first.matchId,null)).status,404);
assert.equal((await result(first.matchId,first.ticket,{Origin:"https://example.test"})).status,400);
assert.equal((await allocate("noble",6)).status,409);
const old=await connect(first,"merchant");
try{
 const initial=old.frames[0];
 assert.equal(initial.entities.length,151);assert.equal(new Set(initial.entities.map(b=>b.appearance).filter(a=>a<8)).size,8);
 assert.equal(initial.entities.find(b=>b.entityId===initial.self.entityId).appearance,4);
 old.socket.send(JSON.stringify({version:2,sequence:1,x:0,z:-1,run:false,action:"none",target:0,link:0}));
 for(let i=0;i<100&&!old.frames.some(f=>f.self.ack===1);i++)await delay(30);
 assert.ok(old.frames.some(f=>f.self.ack===1));
 const previous={"X-Maskyr-Previous-Session":first.matchId,Authorization:"Bearer "+first.ticket};
 assert.equal((await allocate("noble",6,{...previous,Authorization:"Bearer "+'0'.repeat(64)})).status,409);
 // Simulate Escape with a lost leave response while the old socket is still open.
 const replacement=await allocate("noble",6,previous);assert.equal(replacement.status,200);
 const second=await replacement.json();assert.notEqual(first.matchId,second.matchId);
 assert.equal(second.difficulty,"standard");
 assert.equal((await leave(first)).status,404);
 const current=await connect(second,"noble");
 try{
   assert.equal((await leave(second)).status,204);
   const third=await allocate("artisan",4);assert.equal(third.status,200);
   const thirdSession=await third.json();
   assert.equal((await leave(second)).status,404);
   const fresh=await connect(thirdSession,"artisan");
   try{assert.equal((await leave(thirdSession)).status,204);}finally{fresh.socket.close();}
   assert.equal((await allocate("noble",8,{},undefined,"unknown")).status,409);
   const contract=await allocate("scholar",8,{},undefined,"contract");assert.equal(contract.status,200);
   const contractSession=await contract.json();assert.equal(contractSession.mode,"contract");
   const hunt=await connect(contractSession,"scholar");
   try{
     for(let i=0;i<100&&!hunt.frames.some(f=>f.self?.radar);i++)await delay(30);
     const fix=hunt.frames.find(f=>f.self?.radar);
     assert.ok(fix);assert.equal(fix.mode,"contract");assert.ok(fix.self.targetAppearance>=0);
     assert.ok(fix.self.radar.band>=0&&fix.self.radar.band<=3&&fix.self.radar.sector>=-1&&fix.self.radar.sector<=11);
     assert.equal((await leave(contractSession)).status,204);
   }finally{hunt.socket.close();}
 }finally{current.socket.close();}
}finally{old.socket.close();}
console.log("NATIVE_TRAINING_TRANSPORT_OK allocated, connected, replaced, released, restarted");
