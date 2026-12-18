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

test("unexpected fields cannot silently enter the solo envelope",()=>{
  const extra=snapshot();extra.internalState={};
  assert.throws(()=>assertSoloSnapshotEnvelope(extra));
});
