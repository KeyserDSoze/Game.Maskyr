import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { buildCharacter, archetypes, candidateArchetypes, clips, socialClips } from "./generate-models.mjs";

assert.deepEqual(archetypes,["noble","alchemist","mercenary","phantom"]);
assert.deepEqual(candidateArchetypes,["merchant","scholar","artisan","pilgrim"]);
const all=[...archetypes,...candidateArchetypes];
assert.equal(new Set(all).size,8);
const visualSignatures=new Set();
let signature;
assert.deepEqual(socialClips,[...clips,"talk_idle","talk_walk"]);
for(const file of [...all,"social-motion"]){
    const social=file==="social-motion",name=social?"noble":file;
    const doc=buildCharacter(name,social),expected=social?socialClips:clips;
    assert.equal(doc.asset.version,"2.0");
    const visual=JSON.stringify(doc.materials)+doc.buffers[0].uri;
    assert.ok(!visualSignatures.has(visual),"Duplicate visual model "+name);
    visualSignatures.add(visual);
    assert.equal(doc.skins.length,1);
    assert.equal(doc.animations.length,expected.length);
    assert.deepEqual(doc.animations.map(a=>a.name),expected);
    const joints=doc.skins[0].joints.map(i=>doc.nodes[i].name);
    assert.ok(joints.length>=19);
    if(signature)assert.deepEqual(joints,signature);else signature=joints;
    assert.ok(doc.meshes[0].primitives.length>=5);
    const bytes=Buffer.from(doc.buffers[0].uri.split(",")[1],"base64");
    assert.equal(bytes.length,doc.buffers[0].byteLength);
    const data=new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength);
    const read=(index,components,fn,size)=>{
        const a=doc.accessors[index],v=doc.bufferViews[a.bufferView],offset=v.byteOffset+(a.byteOffset||0);
        return Array.from({length:a.count},(_,i)=>Array.from({length:components},(_,c)=>data[fn](offset+(i*components+c)*size,true)));
    };
    let vertices=0;
    for(const p of doc.meshes[0].primitives){
        const a=p.attributes;
        const pos=read(a.POSITION,3,"getFloat32",4),norm=read(a.NORMAL,3,"getFloat32",4);
        const j=read(a.JOINTS_0,4,"getUint16",2),w=read(a.WEIGHTS_0,4,"getFloat32",4);
        assert.equal(pos.length,j.length);assert.equal(pos.length,w.length);assert.equal(pos.length,norm.length);
        for(let i=0;i<pos.length;i++){
            assert.ok(pos[i].every(Number.isFinite));
            assert.ok(pos[i][1]>=-.03&&pos[i][1]<=2.05&&Math.abs(pos[i][0])<.54&&Math.abs(pos[i][2])<.32);
            assert.ok(Math.abs(Math.hypot(...norm[i])-1)<.001);
            assert.ok(j[i].every(x=>x>=0&&x<joints.length));
            assert.ok(w[i].every(x=>x>=0&&x<=1));
            assert.ok(Math.abs(w[i].reduce((x,y)=>x+y,0)-1)<.0001);
        }
        const idx=read(p.indices,1,"getUint16",2).flat();
        assert.equal(idx.length%3,0);assert.ok(idx.every(i=>i<pos.length));
        vertices+=pos.length;
    }
    assert.ok(vertices>=4800 && vertices<=10000, 'Detailed mesh budget '+name);
    for(const anim of doc.animations)for(const sampler of anim.samplers){
        const t=read(sampler.input,1,"getFloat32",4).flat();
        assert.ok(t.length>=21&&t[0]===0&&t.every((v,i)=>i===0||v>t[i-1]));
        const q=read(sampler.output,4,"getFloat32",4);
        assert.equal(t.length,q.length);assert.ok(q.every(v=>Math.abs(Math.hypot(...v)-1)<.001));
    }
    assert.equal(doc.asset.extras.artRevision,2);
    const saved=readFileSync(new URL("./"+file+".gltf",import.meta.url),"utf8");
    assert.equal(saved,JSON.stringify(doc)+"\n","Regenerate "+name);
    console.log(name+": "+vertices+" vertices, "+joints.length+" joints, "+doc.animations.length+" clips");
}
