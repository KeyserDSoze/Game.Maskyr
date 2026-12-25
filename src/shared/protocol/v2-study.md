# Experimental vertical study protocol v2

Status: explicit local study gateway and room source implemented; native and end-to-end execution pending. v1 unchanged. Fixed 480-second study duration for native decoder; no reconnect or outcome persistence. All gameplay coordinates in metres (x/z horizontal, height up). Native UE rendering maps to (x*100,z*100,height*100). 
   
Intent JSON exact keys: version=2, sequence positive int32, x/z finite in [-1,1], run boolean, action string none/jump/traverse/strike/parry, target nonnegative int32 (nonzero only for strike; 0 means geometry selection), link nonnegative int32 (positive only for traverse). Unknown, duplicate and wrong-type fields rejected by managed decoder, max 2048 characters. No slot/player/position/role/client timestamp. Host supplies authenticated slot; current offline probes supply trusted slots. Sequence grows by <=1024 from server ack, replay rejected. Latest axes, first discrete edge, independent 8-tick lifetime, detach clears pending edges without resetting ack. Native encoder refuses exhausted ack window (future client waits for next snapshot). Existing one-shot practice admission supplies trusted slots to the exclusive vertical room; private worker bridge is separate.

Snapshot top-level version/map/mode/tick/remainingMs/state/entities/self. Map hollow-district-v2-study; running or finished. Public entity exact fields entityId, appearance, x, z, height, facingX, facingZ, speed, visible, motion (grounded/traversing/airborne/interrupted/hanging), windup, staggered. No role, slot, score, target or private incoming deadline. Same ordered public projection for all four recipients. Own self contains entityId, ack, score, x/z/height, alive, incomingUntilTick, stunnedUntilTick, targetAppearance, round, hunter. Deadlines are server logical ticks, zero if absent; attack 9 ticks, stun <=150. Native validates expected mode/map/version, bounded coordinates, stable identity/order, monotonic tick/ack and own public/private consistency. No native decoder duplicate-key claim (UE JSON object parser); managed intent decoder rejects duplicates.

Mode-dependent action determined server-side. No abilities, ranked settlement, XP, v2 reconnect, or verified native compatibility. Generated eight study sequences used by Maskyr.Native.VerticalWire. Next add versioned private worker bridge, authenticated v2 room selection/handshake, native input/presentation and NPC navigation; preserve v1 until verified. #112.

## Local gateway lifecycle
Enable exactly one provider via Harness:VerticalProvider=Reference or Unreal. The process exposes /vertical/match/{UUID} only, with strict version=2 and ticket handshake. Loopback and no Origin; 64 connections, four peers per room, 32 rooms; existing admission, 90 input messages/second, 2048-byte and fragment/time bounds. Waiting and abort use identical top-level keys, tick=0/remainingMs=480000, state=waiting or aborted, entities=[], self=null. Waiting cannot follow a running observation; abort can redact a previous running state. Finished closes study without scores or XP; disconnect aborts. Each accepted logical tick is broadcast to bounded channels, which can drop oldest frames under backpressure. Current window is provisional and network latency is not yet compensated. No v1 route in vertical mode. #113 #115 #116.

## Social intent and own group status (#122)
The experimental v2 revision adds action `social` with target >=0 and link=0. Positive target requests a role-neutral interaction; zero is disengage (if already grouped, any social intent leaves). All other intent fields unchanged. Own self now includes boolean `social`, indicating group membership for the private HUD. Public entities remain unchanged, no group ownership, displaced identity, player/NPC classifier or selected roster transmitted. Clients and native worker must use the same revision; previous v2 binaries are not compatible, v1 remains unchanged. Server verifies range, LOS, grounding and availability, owns formation and return movement, and does not award score or progression for joining.

### Explicit expanded local catalog

The default hello remains {"version":2,"ticket":"<64 hex>"} and uses saved legacy selection. An explicitly configured social-v2 host instead requires catalog:"social-v2" on hello and optionally character (one of noble/alchemist/mercenary/phantom/merchant/scholar/artisan/pilgrim). Authentication still uses the scoped practice ticket, with choice validated by the server before slot pinning. Temporary practice-only selection does not mutate progression. Reject mismatched or unknown catalog/character before consuming a ticket. Local /health/vertical/catalog advertises catalog, catalogSize and appearanceLimit for launcher preflight. Existing v2 public frame schema stays unchanged; selected expanded clients accept appearance 0..7 and targetAppearance -1..7; default remains 0..3. Gateway validates stable IDs/appearance, matching copies, exact configured palette size and balanced civilian counts. No public social group, role, gesture, audio or identity mapping fields.

## Ledges and drop attacks (#283, #284)

No new intent or frame field. Public motion adds `hanging`: climbing down onto an edge, hanging, moving along it, pulling up. `release` climbs down from a rim and lets go once hanging; `jump` pulls up, or leaps back with axes away from the wall. `strike` with nobody within reach may drop the sender onto a target below: the body is `airborne` with `windup` until the attack resolves. `incomingUntilTick` still appears only in the last nine ticks. The layout export adds `hangEdges` entries `{a:[x,z,height], b:[x,z,height], outward:[x,z], wall}`. Client, gateway and worker must be from the same revision: earlier builds reject `hanging` frames. See ADR 0143.

## Only what changed (#333)

A client may add `"delta":true` to the hello of a training or room server. The first frame of a
connection is whole. After it, a running frame carries `moved` in place of `entities`: one array for
each body that changed, `[entityId,x,z,height,facingX,facingZ,speed,flags]`, in ascending id order,
with flags visible 1, windup 2, staggered 4 and 8 times the motion (grounded, traversing, interrupted,
airborne, hanging). Bodies not listed and all appearances stay as before. `movables` lists only the
objects that changed, matched by id, and is left out when none did. Every other field is as in a whole frame. A frame that is not running, or whose bodies
differ, is whole. The practice gateway does not accept `delta`. See ADR 0154.
