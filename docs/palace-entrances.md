# Palace entrances

A guard stands beside each of the two piazza doors and never leaves it. Ask
him for admission. The flights start with ordinary forward movement and can
be descended the same way. The usable width includes a bounded inward step at
the edge.

## The noble house (west)

It is the model for later buildings (#267, ADR 0137).

- Ground floor: entrance hall, kitchen, storeroom, guard room and the grand
  stone stair against the back wall.
- Noble floor: great hall, the lord's chamber, studio and the narrow timber
  stair to the roof.
- Roof: pitched tiles to the front, a terrace with a pergola behind.
- Outside: jump toward a balcony to climb from the street. From the side and
  back balconies a second climb reaches the terrace. A drop returns to the
  street behind the house. Windows open onto the balconies; going on from a
  window into the house still needs the invitation.

To review it in Unreal, rebuild the graphics, then compare the facade from the
piazza, walk both stairs, open a window from each side and climb to the roof.

## The second residence (east)

It keeps the screened vestibule: walk around the screen to the central flight.

The district layout remains authoritative for movement and access. Stair
traversal advances along the authored path and sweeps each movement segment
against the blockout world. A solid wedge beneath the palace treads blocks
entry through the side and supports the walking slope. The native scene
displays the corresponding steps.

The entrance leaves are currently animated presentation components. Nearby
visible residents and players trigger their opening and closing. A reaching
hand follows the visible handle when the body is within reach. Door
collision, native validation, lock state and the input-sequence lockpicking game
still need authoritative integration. Track the lockpicking work in #249 and
stair collision work in #250.

The shared rhythm rule defines five timed inputs, a fixed acceptance window,
failure, cancellation and completion. It is not yet connected to door state,
network input or the client prompts. The door interaction work is tracked in
#251.

Daylight uses a stronger sun and sky fill, with bounded warm local fixtures.
Check exposure, door motion and stair alignment in a rebuilt Unreal client.
