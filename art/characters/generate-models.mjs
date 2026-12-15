// Original project-owned alpha character source. No external meshes, textures or motion.
export const archetypes=["noble","alchemist","mercenary","phantom"];
export const candidateArchetypes=["merchant","scholar","artisan","pilgrim"];
export const clips=["idle","walk","run","strike","hit","down","respawn","parry","climb","jump","stun"];
export const socialClips=[...clips,"talk_idle","talk_walk"];
export function buildCharacter(name,social=false){
    if(![...archetypes,...candidateArchetypes].includes(name))throw Error("Unknown archetype");
    const palette={
        noble:[[.16,.22,.37],[.36,.055,.075],[.76,.58,.25]],
        alchemist:[[.12,.29,.21],[.29,.19,.09],[.65,.55,.31]],
        mercenary:[[.30,.16,.09],[.13,.14,.16],[.48,.49,.50]],
        phantom:[[.10,.115,.15],[.19,.17,.24],[.42,.39,.45]],
        merchant:[[.46,.21,.08],[.16,.33,.31],[.73,.46,.17]],
        scholar:[[.24,.15,.38],[.47,.40,.26],[.53,.39,.14]],
        artisan:[[.11,.34,.42],[.43,.30,.15],[.63,.65,.59]],
        pilgrim:[[.54,.48,.31],[.20,.26,.12],[.50,.35,.17]]
    }[name];
    const colors=[palette[0],palette[1],palette[2],[.52,.31,.20],[.095,.055,.035],[.16,.10,.065],[.035,.035,.04],[.74,.72,.64]];
    const materials=colors.map((c,i)=>({name:["Outer cloth","Inner cloth","Trim and hardware","Skin","Hair","Leather","Dark detail","Linen"][i],
        pbrMetallicRoughness:{baseColorFactor:[...c,1],metallicFactor:i===2?.55:0,roughnessFactor:i===2?.42:i===3?.67:.86}}));
    const nodes=[],joints=[],absolute=[];
    function bone(n,p,pos){const i=nodes.length;const rel=p<0?pos:pos.map((v,k)=>v-absolute[p][k]);nodes.push({name:n,translation:rel});absolute.push(pos);joints.push(i);if(p>=0)(nodes[p].children??=[]).push(i);return i;}
    const pelvis=bone("pelvis",-1,[0,.94,0]),spine=bone("spine",pelvis,[0,1.10,0]),chest=bone("chest",spine,[0,1.39,0]),neck=bone("neck",chest,[0,1.58,0]),head=bone("head",neck,[0,1.72,0]);
    const limbs={};for(const side of [-1,1]){
        const suf=side<0?"_L":"_R";
        const clav=bone("clavicle"+suf,chest,[side*.16,1.48,0]),shoulder=bone("upperarm"+suf,clav,[side*.25,1.46,0]),
        elbow=bone("forearm"+suf,shoulder,[side*.34,1.20,.005]),wrist=bone("hand"+suf,elbow,[side*.39,.97,.025]),
        hip=bone("thigh"+suf,pelvis,[side*.105,.93,0]),knee=bone("shin"+suf,hip,[side*.11,.52,.008]),ankle=bone("foot"+suf,knee,[side*.115,.13,.025]),toe=bone("toe"+suf,ankle,[side*.115,.07,.155]);
        limbs[side]={clav,shoulder,elbow,wrist,hip,knee,ankle,toe};
    }
    const add=(a,b)=>a.map((v,i)=>v+b[i]),sub=(a,b)=>a.map((v,i)=>v-b[i]),mul=(a,s)=>a.map(v=>v*s);
    const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
    const norm=a=>mul(a,1/(Math.hypot(...a)||1));
    const groups=materials.map(()=>({p:[],n:[],uv:[],j:[],w:[],i:[]}));
    // Axial elliptical profiles with UV seams, tapered fabric and blended joint weights.
    function profile(material,origin,axis,rings,segments=12){
        const g=groups[material],base=g.p.length/3,dir=norm(axis);
        const u=norm(cross(dir,Math.abs(dir[2])<.9?[0,0,1]:[0,1,0])),v=cross(u,dir);
        for(let k=0;k<rings.length;k++){
            const [y,rx,rz,j0,j1=j0,w=0]=rings[k];
            const before=rings[Math.max(0,k-1)],after=rings[Math.min(rings.length-1,k+1)],dy=after[0]-before[0]||1;
            for(let s=0;s<=segments;s++){
                const a=s/segments*Math.PI*2,c=Math.cos(a),q=Math.sin(a);
                const radial=add(mul(u,rx*c),mul(v,rz*q));
                const p=add(add(origin,mul(dir,y)),radial);
                const along=add(dir,add(mul(u,(after[1]-before[1])/dy*c),mul(v,(after[2]-before[2])/dy*q)));
                const tangent=add(mul(u,-rx*q),mul(v,rz*c));
                const n=norm(cross(along,tangent));
                g.p.push(...p);g.n.push(...n);g.uv.push(s/segments,k/(rings.length-1));g.j.push(j0,j1,0,0);g.w.push(1-w,w,0,0);
            }
        }
        for(let k=0;k<rings.length-1;k++)for(let s=0;s<segments;s++){
            const a=base+k*(segments+1)+s,b=a+segments+1;g.i.push(a,b,a+1,a+1,b,b+1);
        }
        // End caps with outward winding. Tiny closed poles avoid singular normals.
        for(let s=1;s<segments-1;s++){
            g.i.push(base,base+s,base+s+1);
            const end=base+(rings.length-1)*(segments+1);g.i.push(end,end+s+1,end+s);
        }
    }
    function ell(mat,center,rx,ry,rz,j,segments=12){
        const rings=[];for(let i=0;i<=8;i++){const a=-Math.PI/2+i*Math.PI/8;const c=Math.max(.006,Math.cos(a));rings.push([Math.sin(a)*ry,rx*c,rz*c,j]);}
        profile(mat,center,[0,1,0],rings,segments);
    }
    function limb(mat,a,b,r1,r2,j0,j1){
        const d=sub(b,a),len=Math.hypot(...d);
        profile(mat,a,d,[[-.035,r1*.65,r1*.65,j0],[0,r1,r1,j0],[len*.40,r1*.98,r1*.93,j0,j1,.25],[len*.72,r2*1.12,r2,j0,j1,.7],[len,r2,r2,j1],[len+.028,r2*.65,r2*.65,j1]],12);
    }
    profile(0,[0,0,0],[0,1,0],[[.83,.16,.105,pelvis],[.96,.205,.135,pelvis],[1.10,.175,.115,pelvis,spine,.55],[1.27,.195,.13,spine,chest,.4],[1.43,.235,.127,chest],[1.51,.207,.10,chest],[1.57,.087,.07,chest,neck,.3]],16);
    profile(1,[0,0,.003],[0,1,0],[[.76,.183,.124,pelvis],[.85,.203,.132,pelvis],[.99,.201,.137,pelvis],[1.02,.185,.126,pelvis]],16);
    profile(5,[0,0,0],[0,1,0],[[.956,.208,.138,pelvis],[1.006,.208,.138,pelvis]],16);
    ell(2,[0,.98,.145],.047,.031,.019,pelvis,10);
    ell(3,[0,1.59,0],.065,.09,.062,neck);
    profile(3,[0,0,.015],[0,1,0],[[1.605,.045,.05,head],[1.64,.077,.068,head],[1.70,.094,.084,head],[1.77,.093,.083,head],[1.83,.072,.065,head],[1.86,.015,.018,head]],16);
    ell(3,[0,1.716,.101],.024,.032,.029,head,10);
    for(const side of [-1,1]){
        const b=limbs[side];
        ell(3,[side*.094,1.71,.008],.018,.032,.023,head,8);
        ell(7,[side*.035,1.744,.089],.024,.011,.008,head,8);
        ell(6,[side*.035,1.744,.097],.009,.009,.006,head,8);
        ell(4,[side*.036,1.762,.088],.027,.007,.008,head,8);
        limb(0,absolute[b.shoulder],absolute[b.elbow],.091,.066,b.shoulder,b.elbow);
        limb(1,absolute[b.elbow],absolute[b.wrist],.068,.046,b.elbow,b.wrist);
        ell(5,[side*.384,1.015,.022],.055,.046,.054,b.elbow);
        ell(3,[side*.403,.94,.037],.048,.080,.036,b.wrist);
        ell(3,[side*.364,.95,.066],.021,.038,.023,b.wrist,8);
        limb(1,absolute[b.hip],absolute[b.knee],.107,.077,b.hip,b.knee);
        limb(5,absolute[b.knee],absolute[b.ankle],.079,.057,b.knee,b.ankle);
        ell(5,[side*.115,.086,.093],.077,.079,.153,b.ankle);
        ell(2,[side*.115,.123,.15],.055,.018,.015,b.ankle,8);
        if(name==="mercenary")ell(2,[side*.242,1.46,.0],.125,.075,.126,b.shoulder);
        if(name==="noble")ell(7,[side*.25,1.45,.025],.087,.058,.097,b.shoulder);
    }
    ell(4,[0,1.673,.094],.036,.008,.009,head,10);
    profile(4,[0,0,-.013],[0,1,0],[[1.74,.094,.086,head],[1.80,.102,.091,head],[1.86,.077,.073,head],[1.88,.005,.006,head]],16);
    if(name==="noble"){
        profile(1,[0,0,0],[0,1,0],[[1.825,.15,.12,head],[1.85,.152,.124,head],[1.875,.106,.096,head],[1.92,.078,.073,head],[1.93,.006,.006,head]],16);
        profile(7,[0,0,0],[0,1,0],[[1.51,.112,.083,chest],[1.56,.127,.097,neck],[1.61,.086,.079,neck]],16);
        for(let i=0;i<5;i++)ell(2,[0,1.09+i*.084,.135],.014,.014,.009,chest,8);
    }else if(name==="alchemist"){
        ell(5,[.19,.91,.095],.105,.13,.075,pelvis);
        for(let i=0;i<3;i++){ell(2,[-.17+i*.055,1.03,.15],.022,.052,.022,pelvis,8);ell(5,[-.17+i*.055,1.078,.15],.021,.018,.021,pelvis,8);}
        profile(0,[0,0,-.025],[0,1,0],[[1.77,.107,.101,head],[1.84,.12,.11,head],[1.91,.068,.07,head],[1.97,.003,.004,head]],16);
    }else if(name==="mercenary"){
        ell(5,[0,1.33,.092],.19,.21,.062,chest,16);
        for(let i=0;i<4;i++)ell(2,[0,1.16+i*.09,.158],.11,.017,.012,chest,8);
        profile(2,[0,0,-.01],[0,1,0],[[1.79,.105,.093,head],[1.83,.11,.10,head],[1.9,.065,.069,head],[1.915,.004,.004,head]],16);
    }else if(name==="phantom"){
        profile(0,[0,0,-.065],[0,1,0],[[1.49,.175,.09,chest],[1.57,.126,.112,neck],[1.68,.112,.106,head],[1.82,.12,.107,head],[1.92,.085,.075,head],[1.99,.004,.005,head]],16);
        ell(1,[0,1.62,.087],.085,.06,.035,neck);
        ell(1,[0,1.31,-.106],.211,.29,.046,chest);
    }else if(name==="merchant"){
        // Wide felt hat, double-breasted vest and travelling purse.
        profile(0,[0,0,0],[0,1,0],[[1.81,.18,.15,head],[1.84,.18,.15,head],[1.86,.11,.095,head],[1.93,.085,.075,head],[1.95,.008,.008,head]],20);
        for(const side of [-1,1]){
            for(let i=0;i<4;i++)ell(2,[side*.063,1.12+i*.092,.133],.015,.014,.01,chest,8);
        }
        ell(5,[.185,.91,.095],.112,.10,.079,pelvis);
        ell(2,[.185,.98,.158],.025,.022,.012,pelvis,8);
    }else if(name==="scholar"){
        // Tall soft cap, linen collar and a closed folio strapped to the belt.
        profile(1,[0,0,-.01],[0,1,0],[[1.80,.114,.10,head],[1.86,.117,.103,head],[1.98,.08,.07,head],[2.015,.008,.008,head]],16);
        profile(7,[0,0,0],[0,1,0],[[1.48,.13,.09,chest],[1.53,.145,.105,chest],[1.59,.08,.068,neck]],16);
        profile(5,[-.17,.82,.13],[0,1,0],[[0,.07,.042,pelvis],[.02,.083,.05,pelvis],[.21,.083,.05,pelvis],[.23,.07,.042,pelvis]],8);
        ell(7,[-.17,.93,.179],.062,.085,.008,pelvis,10);
    }else if(name==="artisan"){
        // Work apron, rolled cuffs and close linen cap.
        profile(5,[0,0,.07],[0,1,0],[[.67,.16,.07,pelvis],[.83,.18,.081,pelvis],[1.04,.17,.085,pelvis],[1.29,.155,.078,spine,chest,.5],[1.40,.12,.065,chest]],16);
        profile(7,[0,0,0],[0,1,0],[[1.80,.102,.09,head],[1.83,.105,.094,head],[1.885,.066,.06,head],[1.90,.006,.006,head]],16);
        for(const side of [-1,1])ell(7,[side*.338,1.20,.005],.08,.042,.08,limbs[side].elbow,10);
        ell(2,[.17,.90,.11],.042,.085,.034,pelvis,8);
    }else if(name==="pilgrim"){
        // Broad rounded travelling mantle and knotted scarf.
        profile(1,[0,0,-.025],[0,1,0],[[1.12,.18,.10,spine,chest,.3],[1.28,.25,.13,chest],[1.43,.274,.14,chest],[1.51,.18,.10,chest],[1.57,.087,.07,neck]],18);
        profile(0,[0,0,-.018],[0,1,0],[[1.79,.15,.14,head],[1.82,.152,.142,head],[1.88,.109,.10,head],[1.94,.04,.045,head],[1.955,.006,.006,head]],18);
        ell(2,[0,1.50,.13],.038,.052,.025,chest,10);
        ell(5,[-.18,.88,-.08],.095,.13,.074,pelvis);
    }
    // Art revision 2: tailored construction, restrained facial anatomy and garment-specific hardware.
    // These are appearance assets, not per-player variations. Rig and gameplay envelope stay fixed.
    const facial={
        noble:[.034,.010,.018],alchemist:[.039,.016,.027],mercenary:[.042,.019,.034],
        phantom:[.033,.008,.014],merchant:[.041,.014,.026],scholar:[.032,.012,.022],
        artisan:[.037,.018,.030],pilgrim:[.040,.015,.029]
    }[name];
    const [jaw,beard,cheek]=facial;
    // Lower cheeks, bridge and lip line remain inside the shared head envelope.
    for(const side of [-1,1]){
        ell(3,[side*.056,1.687,.071],cheek,.043,.031,head,12);
        ell(3,[side*.035,1.752,.092],.025,.006,.010,head,12);
        ell(4,[side*.035,1.756,.096],.025,.003,.006,head,10);
        ell(3,[side*.016,1.701,.104],.014,.016,.014,head,10);
        ell(4,[side*.031,1.654,.092],jaw*.6,beard,.012,head,12);
        const b=limbs[side];
        // Cuff rings and folded knee/boot seams, attached to the same joints for every role.
        for(const y of [.028,.055]){
            profile(7,absolute[b.wrist],[side*-.05,1,-.005],[[y,.051,.047,b.wrist],[y+.009,.052,.048,b.wrist]],12);
        }
        profile(5,absolute[b.ankle],[0,1,0],[[.16,.061,.061,b.knee,b.ankle,.5],[.18,.065,.064,b.knee,b.ankle,.5],[.20,.06,.06,b.knee,b.ankle,.5]],12);
        for(let i=0;i<3;i++)ell(2,[side*.115,.13+i*.027,.109],.023,.008,.012,b.ankle,8);
        // Long, narrow ornamental seam on the fitted bodice.
        profile(2,[side*.097,0,.123],[0,1,0],[[1.10,.009,.007,spine],[1.23,.009,.007,spine,chest,.5],[1.40,.009,.007,chest]],8);
    }
    ell(3,[0,1.738,.089],.014,.047,.021,head,12);
    ell(4,[0,1.665,.102],.027,.004,.006,head,12);
    // Double-stitched hem and belt edge; each look uses its own existing palette.
    for(const y of [.795,.815,.965,1.001])
        profile(y<.9?2:5,[0,0,0],[0,1,0],[[y,.205,.138,pelvis],[y+.008,.206,.139,pelvis]],20);
    const chunks=[],views=[],accessors=[];let offset=0;
    function accessor(values,type,component,components,target,minmax=false){
        const size=component===5123?2:4;const bytes=new Uint8Array(values.length*size),dv=new DataView(bytes.buffer);
        values.forEach((v,i)=>component===5123?dv.setUint16(i*size,v,true):dv.setFloat32(i*size,v,true));
        const pad=(4-offset%4)%4;if(pad){chunks.push(new Uint8Array(pad));offset+=pad;}
        const view=views.length;views.push({buffer:0,byteOffset:offset,byteLength:bytes.length,...(target?{target}:{})});
        chunks.push(bytes);offset+=bytes.length;
        const a={bufferView:view,componentType:component,count:values.length/components,type};
        if(minmax){a.min=Array(components).fill(Infinity);a.max=Array(components).fill(-Infinity);values.forEach((v,i)=>{const k=i%components;a.min[k]=Math.min(a.min[k],v);a.max[k]=Math.max(a.max[k],v);});}
        accessors.push(a);return accessors.length-1;
    }
    const primitives=[];
    for(let i=0;i<groups.length;i++){
        const g=groups[i];if(!g.p.length)continue;
        primitives.push({attributes:{POSITION:accessor(g.p,"VEC3",5126,3,34962,true),NORMAL:accessor(g.n,"VEC3",5126,3,34962),TEXCOORD_0:accessor(g.uv,"VEC2",5126,2,34962),JOINTS_0:accessor(g.j,"VEC4",5123,4,34962),WEIGHTS_0:accessor(g.w,"VEC4",5126,4,34962)},indices:accessor(g.i,"SCALAR",5123,1,34963),material:i});
    }
    const inverse=accessor(absolute.flatMap(p=>[1,0,0,0,0,1,0,0,0,0,1,0,-p[0],-p[1],-p[2],1]),"MAT4",5126,16);
    const animations=[];
    const activeClips=social?socialClips:clips;
    const radians=x=>x*Math.PI/180;
    function quat(x,y,z){const [a,b,c]=[x,y,z].map(v=>radians(v)/2);return [Math.sin(a)*Math.cos(b)*Math.cos(c)-Math.cos(a)*Math.sin(b)*Math.sin(c),Math.cos(a)*Math.sin(b)*Math.cos(c)+Math.sin(a)*Math.cos(b)*Math.sin(c),Math.cos(a)*Math.cos(b)*Math.sin(c)-Math.sin(a)*Math.sin(b)*Math.cos(c),Math.cos(a)*Math.cos(b)*Math.cos(c)+Math.sin(a)*Math.sin(b)*Math.sin(c)];}
    for(const clip of activeClips){
        const dur={idle:3,walk:1.1,run:.7,strike:.65,hit:.4,down:1.2,respawn:1.1,parry:.4,climb:1.3,jump:.95,stun:1.5,talk_idle:3.2,talk_walk:1.1}[clip];
        const times=Array.from({length:31},(_,k)=>dur*k/30),input=accessor(times,"SCALAR",5126,1,0,true),anim={name:clip,samplers:[],channels:[]};
        function track(j,fn){const values=times.flatMap((_,k)=>quat(...fn(k/30)));const output=accessor(values,"VEC4",5126,4);anim.channels.push({sampler:anim.samplers.length,target:{node:j,path:"rotation"}});anim.samplers.push({input,output,interpolation:"LINEAR"});}
        const wave=t=>Math.sin(t*2*Math.PI),pulse=t=>Math.sin(t*Math.PI);
        const strike=t=>t<.32?-0.25*Math.sin(t/.32*Math.PI):Math.sin(Math.PI*(t-.32)/.68);
        const breath=t=>Math.sin(2*Math.PI*t);
        track(pelvis,t=>[clip==="down"?70*t:clip==="respawn"?70*(1-t):clip==="run"?9:clip==="stun"?5*pulse(t):0,0,0]);
        track(chest,t=>[clip==="hit"?-20*pulse(t):clip==="strike"?16*strike(t):clip==="parry"?-10*pulse(t):clip==="climb"?-12:clip==="talk_idle"?3*wave(t):0,(clip==="walk"||clip==="talk_walk")?5*wave(t):clip==="run"?9*wave(t):clip==="strike"?-38*strike(t):0,clip==="stun"?9*wave(t):clip==="talk_idle"?3*wave(t):0]);
        track(head,t=>[clip==="idle"?3*breath(t):clip==="hit"?-12*pulse(t):clip==="talk_idle"?6*wave(t):clip==="talk_walk"?3*wave(t):0,clip==="idle"?8*wave(t):clip==="talk_idle"?13*wave(t):clip==="talk_walk"?8*wave(t):0,0]);
        for(const side of [-1,1]){
            const b=limbs[side],gait=clip==="walk"||clip==="run"||clip==="talk_walk",amp=clip==="run"?42:24;
            track(b.shoulder,t=>[clip==="talk_idle"&&side===1?-32*pulse(t):clip==="talk_walk"&&side===1?-18-13*wave(t):gait?-side*amp*wave(t):clip==="strike"&&side===1?-105*strike(t):clip==="parry"?-75*pulse(t):clip==="climb"?-105+side*25*wave(t):clip==="jump"?-40*pulse(t):clip==="stun"?-20:0,0,clip==="parry"?side*25*pulse(t):clip==="talk_idle"&&side===1?10*pulse(t):clip==="talk_walk"&&side===1?7*pulse(t):0]);
            track(b.elbow,t=>[clip==="talk_idle"&&side===1?-52*pulse(t):clip==="talk_walk"&&side===1?-35-12*wave(t):gait?-15-20*Math.max(0,side*wave(t)):clip==="strike"&&side===1?-58*strike(t):clip==="parry"?-80*pulse(t):clip==="climb"?-60-20*side*wave(t):0,0,0]);
            track(b.hip,t=>[gait?side*amp*wave(t):clip==="climb"?-25+side*35*wave(t):clip==="jump"?-45*pulse(t):clip==="down"?-10*t:0,0,0]);
            track(b.knee,t=>[gait?Math.max(0,-side*wave(t))*45:clip==="jump"?65*pulse(t):clip==="climb"?30+side*20*wave(t):0,0,0]);
            track(b.ankle,t=>[gait?side*9*wave(t):clip==="jump"?-18*pulse(t):0,0,0]);
        }
        animations.push(anim);
    }
    const meshNode=nodes.length;nodes.push({name:"Maskyr_"+name,mesh:0,skin:0});
    const buffer=new Uint8Array(offset);let cursor=0;for(const c of chunks){buffer.set(c,cursor);cursor+=c.length;}
    const alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";let encoded="";
    for(let i=0;i<buffer.length;i+=3){const v=(buffer[i]<<16)|((buffer[i+1]||0)<<8)|(buffer[i+2]||0);encoded+=alphabet[v>>18]+alphabet[(v>>12)&63]+(i+1<buffer.length?alphabet[(v>>6)&63]:"=")+(i+2<buffer.length?alphabet[v&63]:"=");}
    return {asset:{version:"2.0",generator:"Maskyr original character generator v2",extras:{artRevision:2,source:"Project-authored procedural alpha geometry; metres, Y up, no external assets"}},scene:0,scenes:[{nodes:[pelvis,meshNode]}],nodes,skins:[{name:"MaskyrHumanoid",skeleton:pelvis,joints,inverseBindMatrices:inverse}],meshes:[{name:"SK_"+name,primitives}],materials,animations,accessors,bufferViews:views,buffers:[{byteLength:buffer.length,uri:"data:application/octet-stream;base64,"+encoded}]};
}
