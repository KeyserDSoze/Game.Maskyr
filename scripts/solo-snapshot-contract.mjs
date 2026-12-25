import assert from "node:assert/strict";

const keys=["version","map","mode","tick","remainingMs","state","entities","self","movables"];

// Solo training publishes loose objects. Multiplayer deliberately omits them.
export function assertSoloSnapshotEnvelope(frame){
  // Something happening in the city is named while it lasts.
  assert.deepEqual(Object.keys(frame).filter(k=>k!=="city").sort(),[...keys].sort());
  assert.ok(Array.isArray(frame.movables)&&frame.movables.length>0);
}
