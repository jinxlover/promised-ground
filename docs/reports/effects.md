# Track effects

**Plan (kept true as it goes).** Explosions, gunfire, hits, fires and smoke made live from `ISimView.Happenings`.

1. `src/Dirtside/Effects/EffectsPart.cs` (part "effects"): reads happenings, fills fixed rings of events, never allocates per event.
2. Volumes: pooled live instances over the authored set and the simulated small blasts; lean in the wind, long hanging smoke, pushed by later blasts; least visible dropped first.
3. Particles on the card from a seed per event (no processor work per particle): dirt fountains, clods, sparks, embers, dust ring, tracers, flashes, hits.
4. Cheaper marching (screen tiles, tight boxes, half resolution with upsampling, longer steps far away), measured against 9 ms.
5. `Effects/FxRange.cs`: a test range (`--live range`) that sets off chosen happenings, for pictures and timing.

**State:** starting.
