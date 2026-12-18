import assert from "node:assert/strict";
import {spawn} from "node:child_process";
import {once} from "node:events";
import {createServer} from "node:net";
import {resolve} from "node:path";
import {setTimeout as delay} from "node:timers/promises";
const reserve=createServer();
reserve.listen(0,"127.0.0.1");await once(reserve,"listening");
const port=String(reserve.address().port);await new Promise(r=>reserve.close(r));
const host=spawn("dotnet",[resolve("src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll"),"--native-training",port],{stdio:"inherit"});
try{
 let ready=false;
 for(let i=0;i<100;i++){
   if(host.exitCode!==null||host.signalCode!==null)throw Error("Loopback host exited");
   try{
     const r=await fetch("http://127.0.0.1:"+port+"/health/training");
     if(r.ok&&(await r.json()).nativeClient===true){ready=true;break;}
   }catch{}
   await delay(100);
 }
 assert.ok(ready);
 const smoke=spawn(process.execPath,[resolve("scripts/smoke-native-training.mjs")],
   {stdio:"inherit",env:{...process.env,MASKYR_TRAINING_SMOKE_PORT:port}});
 const [code]=await once(smoke,"exit");assert.equal(code,0);
 console.log("NATIVE_LOOPBACK_TRAINING_OK");
}finally{
 if(host.exitCode===null&&host.signalCode===null){const exited=once(host,"exit");host.kill();await exited;}
}
