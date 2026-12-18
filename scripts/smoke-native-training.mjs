import assert from "node:assert/strict";
import {once} from "node:events";
import {setTimeout as delay} from "node:timers/promises";
const port=process.env.MASKYR_TRAINING_SMOKE_PORT??"8099";
assert.match(port,/^\d{4,5}$/);assert.ok(Number(port)>=1024&&Number(port)<=65535);
const base="http://127.0.0.1:"+port;
async function allocate(character,palette,headers={},difficulty){
 return fetch(base+"/training/session",{method:"POST",headers:{"Content-Type":"application/json","X-Maskyr-Local":"1",...headers},body:JSON.stringify({character,palette,...(difficulty===undefined?{}:{difficulty})})});
}
assert.equal((await fetch(base+"/health/training")).status,200);
assert.equal((await allocate("noble",6,{Origin:"https://example.test"})).status,400);
assert.equal((await allocate("unknown",6)).status,409);
assert.equal((await allocate("noble",6,{},"impossible")).status,409);
let first=await allocate("merchant",8,{},"expert");assert.equal(first.status,200);first=await first.json();
assert.equal(first.difficulty,"expert");
async function result(id,ticket,headers={}){
 return fetch(base+"/training/result/"+id,{headers:{...(ticket?{Authorization:"Bearer "+ticket}:{}),...headers}});
}
assert.equal((await result(first.matchId,first.ticket)).status,404);
assert.equal((await result(first.matchId,null)).status,404);
assert.equal((await result(first.matchId,first.ticket,{Origin:"https://example.test"})).status,400);
assert.equal((await allocate("noble",6)).status,409);
const socket=new WebSocket("ws://127.0.0.1:"+port+"/vertical/match/"+first.matchId);
const frames=[];socket.addEventListener("message",e=>frames.push(JSON.parse(e.data)));
await once(socket,"open");socket.send(JSON.stringify({version:2,ticket:first.ticket,catalog:"social-v2",character:"merchant"}));
try{
 for(let i=0;i<100&&!frames.length;i++)await delay(50);
 assert.ok(frames.length>0);const initial=frames[0];
 assert.equal(initial.entities.length,28);assert.equal(new Set(initial.entities.map(b=>b.appearance)).size,8);
 assert.equal(initial.entities.find(b=>b.entityId===initial.self.entityId).appearance,4);
 assert.equal((await result(first.matchId,first.ticket)).status,404);
 assert.equal((await result(first.matchId,'0'.repeat(64))).status,404);
 socket.send(JSON.stringify({version:2,sequence:1,x:0,z:-1,run:false,action:"none",target:0,link:0}));
 for(let i=0;i<100&&!frames.some(f=>f.self.ack===1);i++)await delay(30);
 assert.ok(frames.some(f=>f.self.ack===1));
}finally{socket.close();}
let second;
for(let i=0;i<100;i++){const r=await allocate("noble",6);if(r.ok){second=await r.json();break;}await delay(50);}
assert.ok(second);assert.notEqual(first.matchId,second.matchId);
assert.equal(second.difficulty,'standard');
assert.equal((await result(first.matchId,first.ticket)).status,404);
console.log("NATIVE_TRAINING_TRANSPORT_OK allocated, connected, acknowledged, disconnected, restarted");
