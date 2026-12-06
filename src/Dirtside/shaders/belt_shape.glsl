// Shared by the belt's colour and depth fragments, so both cut the same places away.
// A corner tile turns the plate's (u, v) into the bend's: across from its middle line and along its arc. False: outside the belt (the corner the bend leaves bare).
bool beltShape(vec2 local, vec4 state, out vec2 uv)
{
    uv = local; if (state.y < 0.5 || state.y > 2.5) return true;
    float side = state.y < 1.5 ? 1.0 : -1.0; float du = local.x * side + 0.75, dv = local.y - 1.5; float r = length(vec2(du, dv));
    uv = vec2(r - 0.75, atan(du, -dv) * 0.75); return abs(uv.x) <= 0.75;
}
// A ghost (being built): only its rails show until Engineers have laid that part of it.
bool beltGhostPart(vec2 uv, float len, float built) { return built < 0.999 && uv.y > built * len + 0.001; }
