import assert from "node:assert/strict";

const keys=["version","map","mode","tick","remainingMs","state","entities","self","movables"];

// Solo training publishes loose objects. Multiplayer deliberately omits them.
export function assertSoloSnapshotEnvelope(frame){
  // Something happening in the city is named while it lasts, doors only while some stand open and
  // movements on walls only while somebody is making one.
  assert.deepEqual(Object.keys(frame).filter(k=>k!=="city"&&k!=="openDoors"&&k!=="moves").sort(),[...keys].sort());
  if("moves" in frame)assert.ok(frame.moves.length>0&&frame.moves.every(m=>
    Number.isInteger(m.entityId)&&m.ticks>=1&&m.ticks<=120&&m.tick>=0&&m.tick<m.ticks));
  if("openDoors" in frame)assert.ok(frame.openDoors.length>0&&frame.openDoors.every((id,i)=>
    Number.isInteger(id)&&id>(frame.openDoors[i-1]??0)&&id<=64));
  assert.ok(Array.isArray(frame.movables)&&frame.movables.length>0);
}
