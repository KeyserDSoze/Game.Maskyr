import test from "node:test";
import assert from "node:assert/strict";
import {assertSoloSnapshotEnvelope} from "./solo-snapshot-contract.mjs";

const snapshot=()=>({version:2,map:"hollow-district-v3",mode:"deathmatch",tick:0,
  remainingMs:480000,state:"running",entities:[],self:{},movables:[{id:1}]});

test("solo snapshots require the movable projection",()=>{
  assert.doesNotThrow(()=>assertSoloSnapshotEnvelope(snapshot()));
  const missing=snapshot();delete missing.movables;
  assert.throws(()=>assertSoloSnapshotEnvelope(missing));
  const empty=snapshot();empty.movables=[];
  assert.throws(()=>assertSoloSnapshotEnvelope(empty));
});

test("open doors are an ascending list of ids",()=>{
  const open=snapshot();open.openDoors=[2,30];
  assert.doesNotThrow(()=>assertSoloSnapshotEnvelope(open));
  for(const wrong of [[],[30,2],[0],[65],["2"]]){
    const frame=snapshot();frame.openDoors=wrong;
    assert.throws(()=>assertSoloSnapshotEnvelope(frame));
  }
});

test("unexpected fields cannot silently enter the solo envelope",()=>{
  const extra=snapshot();extra.internalState={};
  assert.throws(()=>assertSoloSnapshotEnvelope(extra));
});
