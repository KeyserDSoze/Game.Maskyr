import assert from "node:assert/strict";
import {assertSoloSnapshotEnvelope} from "./solo-snapshot-contract.mjs";
import {spawn} from "node:child_process";
import {randomBytes,randomUUID} from "node:crypto";
import {createServer} from "node:net";
import {once} from "node:events";
import {setTimeout as delay} from "node:timers/promises";
import {resolve} from "node:path";

const reserve=createServer();
reserve.listen(0,"127.0.0.1");await once(reserve,"listening");
const port=reserve.address().port;await new Promise(r=>reserve.close(r));
const match=randomUUID(),key=randomBytes(32).toString("hex");
const origin="http://127.0.0.1:"+port;
const child=spawn("dotnet",[resolve("src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll"),
 "--solo-training",String(port),match,"merchant","19","8"],{env:{...process.env,MASKYR_TRAINING_KEY:key},stdio:"inherit"});
let socket=null,duplicate=null;
try{
 let ready=false;
 for(let i=0;i<100;i++){
   if(child.exitCode!==null)throw Error("Training host exited");
   try{const response=await fetch(origin+"/health/training");if(response.ok&&(await response.json()).matchId===match){ready=true;break;}}catch{}
   await delay(100);
 }
 assert.ok(ready);
 for(const path of ["/","/training.css","/training.js","/training/layout"]){
   const response=await fetch(origin+path);assert.equal(response.status,200);assert.ok((await response.text()).length>100);
 }
 assert.equal((await fetch(origin+"/training/result",{headers:{Authorization:"Bearer "+key}})).status,404);
 const frames=[];
 socket=new WebSocket("ws://127.0.0.1:"+port+"/vertical/match/"+match);
 socket.addEventListener("message",e=>frames.push(JSON.parse(e.data)));
 await once(socket,"open");
 socket.send(JSON.stringify({version:2,ticket:key,catalog:"social-v2",character:"merchant"}));
 for(let i=0;i<100&&frames.length===0;i++)await delay(50);
 assert.ok(frames.length>0);
 const start=frames[0];
 assert.equal(start.tick,0);assert.equal(start.entities.length,151);assert.equal(new Set(start.entities.map(b=>b.appearance).filter(a=>a<8)).size,8);
 assert.equal(start.entities.find(b=>b.entityId===start.self.entityId).appearance,4);
 assertSoloSnapshotEnvelope(start);assert.equal(Object.keys(start.self).length,13+(start.self.radar?1:0));
 assert.ok(start.entities.every(b=>Object.keys(b).length===12&&!Object.hasOwn(b,"bot")&&!Object.hasOwn(b,"slot")));
 duplicate=new WebSocket("ws://127.0.0.1:"+port+"/vertical/match/"+match);
 await once(duplicate,"open");
 const closed=once(duplicate,"close");
 duplicate.send(JSON.stringify({version:2,ticket:key,catalog:"social-v2"}));
 const [rejected]=await Promise.race([closed,delay(3000).then(()=>{throw Error("Reused ticket not rejected");})]);
 assert.equal(rejected.code,1008);
 for(let seq=1;seq<=45;seq++){
   socket.send(JSON.stringify({version:2,sequence:seq,x:0,z:-1,run:false,action:"none",target:0,link:0}));
   await delay(34);
 }
 assert.ok(frames.some(f=>f.self.ack>0));
 assert.ok(frames.at(-1).tick>20);
 assert.ok(frames.some(f=>Math.hypot(f.self.x-start.self.x,f.self.z-start.self.z)>.5));
 console.log("SOLO_TRAINING_SOCKET_OK one human, 151 bodies, eight player appearances, movement ack, replay rejection, no private bot data");
}catch(error){console.error(error);process.exitCode=1;}
finally{
 socket?.close();duplicate?.close();
 if(child.exitCode===null){child.kill();await Promise.race([once(child,"exit"),delay(3000)]);if(child.exitCode===null)child.kill("SIGKILL");}
}
