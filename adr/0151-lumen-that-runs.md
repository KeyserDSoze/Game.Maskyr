# 0151 Lumen that actually runs

## Context

The config had selected Lumen for global illumination and reflections since the
first native slice, but the build targeted DirectX 11 / Shader Model 5 and did not
generate mesh distance fields. Lumen therefore never ran: no bounced light, so
faces and everything out of the sun went black, and no reflections. The default
"High" quality also drew 87 % of the window.

## Decision

- Windows builds target DirectX 12 with Shader Model 6, and keep DirectX 11 SM5
  so that an older card still starts (without Lumen).
- Mesh distance fields are generated, for software Lumen. Hardware ray tracing
  stays off: the scene has too many instances for it to be affordable.
- High, the default, and a new Epic level draw at full resolution; Medium draws
  83 % and Low 67 %, both without Lumen (engine presets).
- Outdoor exposure bias drops from 0.6 to 0 and may stop down further; the
  extra bias under cover drops with it. These are first values, to be judged on a
  rebuilt game.

## Consequences

- The first graphics rebuild compiles shaders for two shader models and takes
  longer.
- Lumen costs frame time. Quality Medium or Low turns it off.
- Virtual shadow maps and Nanite stay off: not measured with this much
  non-Nanite geometry.
- Surfaces are still mostly flat colours and simple shapes. Better light does not
  replace models and photographic textures.

## Photographic surfaces (#323)

- Six families (plaster, ashlar, cobbles, roof tiles, brick floor, wood) use
  pinned Poly Haven CC0 maps, downloaded at the graphics rebuild and not
  committed.
- The maps are projected along world axes, chosen by each face's normal, so
  every shape has the same texel scale. Slopes near 45 degrees stretch, and the
  projection would slide on a moving mesh: it is used only on the static city.
- The plan's tone stays the surface's average colour; the photograph adds the
  variation. The shares that turn a tone into an albedo are first values.
- Models stay simple shapes: moulded stone, furniture and statues need real
  meshes.
