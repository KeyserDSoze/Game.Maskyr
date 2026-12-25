"use strict";
const $=id=>document.getElementById(id);
const names=["Nobile","Alchimista","Mercenario","Fantasma","Mercante","Studioso","Artigiano","Pellegrino"];
const colors=["#9b4540","#467d62","#b38e42","#40546f","#ac6238","#74518e","#3d8892","#b5a36d"];
const canvas=$("scene"),ctx=canvas.getContext("2d");
const params=new URLSearchParams(location.hash.slice(1)),match=params.get("match"),ticket=params.get("key");
history.replaceState(null,"",location.pathname);
let layout=null,frame=null,previous=null,receivedAt=0,socket=null,seq=0,lock=0,queued=null,done=false;
const keys=new Set();
let camera={x:0,z:-12},scale=32,lastView=null;
function status(s){$("status").textContent=s;}
function own(){return frame?.entities.find(b=>b.entityId===frame.self.entityId);}
function distance(a,b){return Math.hypot(a.x-b.x,a.z-b.z);}
function candidates(range){const a=own();return a?frame.entities.filter(b=>b.entityId!==a.entityId&&b.visible&&Math.abs(b.height-a.height)<.3&&distance(a,b)<=range):[];}
function aligned(range){const a=own();return candidates(range).filter(b=>{const d=distance(a,b);return d>.001&&((b.x-a.x)*a.facingX+(b.z-a.z)*a.facingZ)/d>=.5;}).sort((a,b)=>distance(own(),a)-distance(own(),b)||a.entityId-b.entityId)[0];}
function action(name,target=0,link=0){if(!queued||name==="parry")queued={action:name,target,link};}
function nearbyLink(){const a=own();return a&&layout?layout.links.filter(l=>Math.abs(a.height-l.entry[2])<.15&&Math.hypot(a.x-l.entry[0],a.z-l.entry[1])<=.24).sort((a,b)=>a.id-b.id)[0]:null;}
function keydown(e){
 if(!["KeyW","KeyA","KeyS","KeyD","ArrowUp","ArrowDown","ArrowLeft","ArrowRight","ShiftLeft","ShiftRight","Space","KeyQ","KeyE","KeyF","KeyG","KeyR"].includes(e.code))return;
 e.preventDefault();keys.add(e.code);if(e.repeat||!frame||done||!own()?.visible)return;
 switch(e.code){
 case "KeyQ":lock=lock?0:(aligned(12)?.entityId??0);break;
 case "KeyE":action("strike",lock||aligned(2)?.entityId||0);break;
 case "KeyF":action("parry");break;
 case "KeyG":action("social",frame.self.social?0:(lock||aligned(2.4)?.entityId||0));break;
 case "KeyR":{const l=nearbyLink();if(l)action("traverse",0,l.id);break;}
 case "Space":action("jump");break;
 }
}
addEventListener("keydown",keydown);addEventListener("keyup",e=>keys.delete(e.code));
function clear(){keys.clear();queued=null;}
addEventListener("blur",clear);document.addEventListener("visibilitychange",()=>{if(document.hidden)clear();});
canvas.addEventListener("pointerdown",e=>{
 canvas.focus();if(!lastView||done)return;
 const rect=canvas.getBoundingClientRect(),x=(e.clientX-rect.left-lastView.w/2)/scale+camera.x,z=(e.clientY-rect.top-lastView.h/2)/scale+camera.z;
 const target=candidates(12).filter(b=>Math.hypot(x-b.x,z-b.z)<.7).sort((a,b)=>Math.hypot(x-a.x,z-a.z)-Math.hypot(x-b.x,z-b.z))[0];
 lock=target?(lock===target.entityId?0:target.entityId):0;
});
function update(){
 const s=frame.self,a=own(),seconds=Math.ceil(frame.remainingMs/1000);
 $("clock").textContent=Math.floor(seconds/60)+":"+String(seconds%60).padStart(2,"0");
 $("score").textContent=String(s.score);$("target").textContent=names[s.targetAppearance]??"Libero";
 $("condition").textContent=!s.alive?"Rientro":s.stunnedUntilTick>frame.tick?"Stordito":s.social?"In gruppo":"Libero";
 if(lock&&!candidates(14).some(b=>b.entityId===lock))lock=0;
 $("hint").textContent=done?"Partita terminata":!s.alive?"Attendi il rientro":s.incomingUntilTick>frame.tick?"F — PARA ORA":s.stunnedUntilTick>frame.tick?"Stordito":s.social?"G — Lascia il gruppo":nearbyLink()?"R — Attraversa":aligned(2.4)?"G — Cammina e parla":a?"Esplora la città e osserva i sospetti":"Preparazione";
}
function send(){
 if(!frame||done||!socket||socket.readyState!==WebSocket.OPEN||seq-frame.self.ack>=256||socket.bufferedAmount>4096)return;
 const pressed=(...codes)=>codes.some(k=>keys.has(k));
 let x=Number(pressed("KeyD","ArrowRight"))-Number(pressed("KeyA","ArrowLeft")),z=Number(pressed("KeyS","ArrowDown"))-Number(pressed("KeyW","ArrowUp"));
 const d=Math.hypot(x,z);if(d>1){x/=d;z/=d;}
 const a=queued??{action:"none",target:0,link:0};queued=null;
 socket.send(JSON.stringify({version:2,sequence:++seq,x,z,run:pressed("ShiftLeft","ShiftRight"),...a}));
}
function draw(){
 const rect=canvas.getBoundingClientRect(),w=rect.width,h=rect.height,dpr=Math.min(devicePixelRatio||1,2);
 if(w>0&&h>0&&(canvas.width!==Math.round(w*dpr)||canvas.height!==Math.round(h*dpr))){canvas.width=Math.round(w*dpr);canvas.height=Math.round(h*dpr);}
 ctx.setTransform(dpr,0,0,dpr,0,0);ctx.fillStyle="#a49b82";ctx.fillRect(0,0,w,h);
 if(frame&&layout){
 const a=own();if(a){camera.x=a.x;camera.z=a.z;}scale=Math.max(16,Math.min(w/27,h/19));lastView={w,h};
 const X=x=>w/2+(x-camera.x)*scale,Z=z=>h/2+(z-camera.z)*scale,level=a?.height??0;
 const [left,right,top,bottom]=layout.bounds;
 ctx.fillStyle="#b6ae94";ctx.fillRect(X(left),Z(top),(right-left)*scale,(bottom-top)*scale);
 ctx.strokeStyle="#827b641f";ctx.lineWidth=1;
 for(let x=left;x<=right;x+=2){ctx.beginPath();ctx.moveTo(X(x),Z(top));ctx.lineTo(X(x),Z(bottom));ctx.stroke();}
 for(let z=top;z<=bottom;z+=2){ctx.beginPath();ctx.moveTo(X(left),Z(z));ctx.lineTo(X(right),Z(z));ctx.stroke();}
 // Only what the window shows: the piazza has thousands of walls and furnishings.
 const reachX=w/2/scale,reachZ=h/2/scale;
 for(const b of layout.boxes){
 const [x,z,height]=b.center,[dx,dz,dh]=b.size;
 if(Math.abs(x-camera.x)>reachX+dx/2||Math.abs(z-camera.z)>reachZ+dz/2)continue;
 if(height-dh/2>level+1.6||height+dh/2<=level+.05)continue;
 ctx.fillStyle=dh>.5?"#645f54":"#8c826e";ctx.fillRect(X(x-dx/2),Z(z-dz/2),dx*scale,dz*scale);
 }
 for(const l of layout.links){if(Math.abs(l.entry[2]-level)>.4)continue;ctx.fillStyle="#d4b16b";ctx.beginPath();ctx.arc(X(l.entry[0]),Z(l.entry[1]),4,0,Math.PI*2);ctx.fill();}
 const t=Math.min(1,Math.max(0,(performance.now()-receivedAt)/34));
 for(const b of frame.entities){
 if(!b.visible||Math.abs(b.height-level)>.8)continue;
 const old=previous?.entities.find(p=>p.entityId===b.entityId&&p.visible);
 const lerp=old&&distance(old,b)<1.5?old:b;
 const x=X(lerp.x+(b.x-lerp.x)*t),y=Z(lerp.z+(b.z-lerp.z)*t),r=Math.max(5,scale*.33);
 ctx.save();ctx.translate(x,y);
 ctx.fillStyle="#24272045";ctx.beginPath();ctx.ellipse(2,3,r*1.25,r*.92,0,0,Math.PI*2);ctx.fill();
 if(b.entityId===frame.self.entityId||b.entityId===lock){
 ctx.strokeStyle=b.entityId===frame.self.entityId?"#fff6d5":"#e6bb50";ctx.lineWidth=2;ctx.beginPath();ctx.arc(0,0,r+5,0,Math.PI*2);ctx.stroke();}
 ctx.rotate(Math.atan2(b.facingZ,b.facingX));
 ctx.fillStyle=colors[b.appearance]??"#777";ctx.beginPath();ctx.ellipse(0,0,r*.8,r*1.23,0,0,Math.PI*2);ctx.fill();
 ctx.fillStyle="#d5aa80";ctx.beginPath();ctx.arc(r*.42,0,r*.46,0,Math.PI*2);ctx.fill();
 ctx.fillStyle=colors[b.appearance]??"#777";ctx.beginPath();ctx.arc(r*.56,0,r*(b.appearance===4?.65:.42),0,Math.PI*2);ctx.fill();
 if(b.windup||b.staggered){ctx.strokeStyle=b.windup?"#8b302b":"#e2cb87";ctx.lineWidth=2.5;ctx.beginPath();ctx.arc(0,0,r+2,-.8,.8);ctx.stroke();}
 ctx.restore();
 }
 }
 requestAnimationFrame(draw);
}
async function result(){
 try{
 const response=await fetch("/training/result",{headers:{Authorization:"Bearer "+ticket}});if(!response.ok)throw Error();
 const data=await response.json();$("outcome").textContent=data.winners.includes(1)?(data.winners.length>1?"Primo posto a pari merito":"Hai vinto!"):"Allenamento completato";
 for(const s of [...data.scores].sort((a,b)=>b.score-a.score||a.slot-b.slot)){
 const tr=document.createElement("tr");for(const v of [s.bot?"Bot "+(s.slot-1):"Tu",names[["noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim"].indexOf(s.character)]??s.character,String(s.score)]){const td=document.createElement("td");td.textContent=v;tr.append(td);}$("ranking").append(tr);}
 $("results").hidden=false;
 }catch{$("hint").textContent="Partita terminata · classifica non disponibile";}
}
async function start(){
 if(!/^[0-9a-f-]{36}$/i.test(match??"")||! /^[0-9a-f]{64}$/i.test(ticket??"")){status("Avvia dal launcher");$("hint").textContent="Sessione locale mancante";return;}
 try{
 const response=await fetch("/training/layout");if(!response.ok)throw Error();layout=await response.json();
 socket=new WebSocket("ws://"+location.host+"/vertical/match/"+match);
 socket.onopen=()=>socket.send(JSON.stringify({version:2,ticket,catalog:"social-v2"}));
 socket.onmessage=e=>{
 try{
 const next=JSON.parse(e.data);if(next.version!==2||!next.self||!Array.isArray(next.entities)||next.entities.length!==151||frame&&next.tick<frame.tick)throw Error();
 previous=frame;frame=next;receivedAt=performance.now();done=next.state==="finished";status(done?"Terminata":"Allenamento in corso");update();if(done){clear();void result();}
 }catch{status("Frame non valido");socket.close();}
 };
 socket.onclose=()=>{clear();if(!done)status("Disconnesso · riavvia");};
 socket.onerror=()=>status("Connessione non riuscita");
 }catch{status("Avvio non riuscito");}
}
setInterval(send,1000/30);requestAnimationFrame(draw);void start();
