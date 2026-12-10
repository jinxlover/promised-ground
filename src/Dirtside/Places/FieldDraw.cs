using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.3.2 (v032-field; plan-v032-field.md 1-3; the models are tools/blender/war/build_defences.py). What the field track draws among the places:
// - Land mines, piece by piece (IWar.CopyPieces, kind 3): a live mine half sunk in a ring of turned earth (land_mine_armed), one the bugs have found with the earth clawed back
//   (land_mine_found, the view's state 8), the empty scrape a Biter left (land_mine_hole, state 7). One gone off (state 6) is the blast's crater in the ground itself. The bugs' eyes get only
//   the found ones (the rules leave the rest out).
// - Our fall-back flag (G15): a lean iron stake with our flag strip, beside the flagged building's rear corner (a trench line: behind its middle). Ours only.
// - Flares (G16, IWar.CopyFlares each frame): rising, the burning canister on its streak; hanging, the canister under its chute, swaying down, a thin smoke trail; each lights the ground
//   with a hard white point light whose circle matches the rules' (flares.radius under it), the next flares.slots point lights after the spotlights' pools. No sound.
// Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    private KindDraw? _mineArmed, _mineFound, _mineHole, _fallFlag, _flareUp, _flareDown; private bool _fieldLoaded;
    private const byte LightFlare = 4;
    private int _flareSlots; private float _flareGlow = 60, _flareRadius = 120;
    private readonly FlareView[] _flaresNow = new FlareView[64];
    private readonly BuildingNow[] _fieldAll = new BuildingNow[IWar.MostBuildings + 64]; private int _flagAt = -1; private long _flagLooked = -100; private Vector3 _flagSpot; private float _flagYaw;
    private static readonly Vector3 FlareColour = new(1f, 0.96f, 0.88f);

    private void LoadField()
    {
        _fieldLoaded = true; KindDraw? Own(string n) => PlaceModel.Exists(n) ? Load(n) : null;
        _mineArmed = Own("land_mine_armed"); _mineFound = Own("land_mine_found") ?? _mineArmed; _mineHole = Own("land_mine_hole"); _fallFlag = Own("fallback_flag");
        var up = Own("flare_rising"); var down = Own("flare_hanging"); _flareUp = up is null ? null : Twin(up); _flareDown = down is null ? null : Twin(down); // they move every frame: drawn as moving, so kept shadows stay kept
    }

    /// <summary>A mine piece (DefenceDraw's loop, kind 3) in its state.</summary>
    private void MinePiece(in PieceView p, Vector3 at, float seed)
    {
        if (!_fieldLoaded) LoadField(); var k = p.State switch { 1 or 2 => _mineArmed, 8 => _mineFound, 7 => _mineHole, _ => null }; if (k is not null) Add(k, Piece(at, p.Yaw + seed * 6.28f, seed));
    }
    private void MinesChanged() { if (!_fieldLoaded) LoadField(); Changed(_mineArmed); Changed(_mineFound); Changed(_mineHole); }

    /// <summary>Each frame after the defences: the flag (looked for twice a second) and the flares with their light.</summary>
    private void Field(LiveContext c, float dark)
    {
        if (_war is null) return; if (!_fieldLoaded) LoadField(); var data = (c.Sim as Dirtside.Sim.Battle.IChanging)?.Data;
        if (data?.Flares is { } fl) { _flareSlots = Math.Clamp(fl.Slots, 0, FrameLighting.MaxPointLights); _flareGlow = MathF.Max(0, fl.Glow); _flareRadius = MathF.Max(1, fl.Radius); }
        if (c.Sim.Tick - _flagLooked >= 10 || c.Sim.Tick < _flagLooked) { _flagLooked = c.Sim.Tick; FindFlag(c); }
        if (_flagAt >= 0 && _fallFlag is not null) Add(_fallFlag, new PlaceInstance { Place = new Vector4(_flagSpot, _flagYaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, 0.5f, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0) });
        var n = _war.CopyFlares(_flaresNow); var time = c.Sim.Tick / (float)ISimView.TicksPerSecond;
        for (var i = 0; i < n; i++)
        {
            ref readonly var f = ref _flaresNow[i]; var at = new Vector3((float)(f.X - c.OriginX), f.Y, (float)(f.Z - c.OriginZ)); var seed = i * 0.37f;
            if (f.Rising) { if (_flareUp is not null) Add(_flareUp, Glowing(at, seed * 9, f.Burn)); }
            else
            {
                var sway = new Vector3(MathF.Sin(time * 0.7f + seed * 5) * 0.9f, 0, MathF.Cos(time * 0.55f + seed * 3) * 0.7f); // the chute swings; the light stays over the rules' spot
                if (_flareDown is not null) Add(_flareDown, Glowing(at + sway, time * 0.3f + seed * 9, f.Burn)); if (f.Burn > 0.05f) Ask(at + sway + new Vector3(0, 1.2f, 0), 0.7f, 0.45f * f.Burn, seed, 0.05f, -1);
            }
            if (f.Burn <= 0.02f) continue; var ground = c.Sim.Ground(f.X, f.Z); var high = MathF.Max(1, f.Y - ground); var r = _flareRadius * MathF.Sqrt(f.Burn);
            _lights.Add((at, f.Burn * MathF.Max(0.25f, dark), MathF.Sqrt(high * high + r * r) * 1.15f, LightFlare)); // its reach: down to the edge of the lit circle, softened past it
        }
    }
    private static PlaceInstance Glowing(Vector3 at, float yaw, float burn) => new() { Place = new Vector4(at, yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, 0.5f, 0), Tint = Vector4.Zero, Light = new Vector4(burn, burn, 1, 0) };

    /// <summary>The building our flag stands on (ours only: the bugs' view never carries it), and where its stake goes: behind a bunker's or depot's rear corner, behind a trench line's middle.</summary>
    private void FindFlag(LiveContext c)
    {
        var was = _flagAt; _flagAt = -1; var n = _war!.CopyBuildings(_fieldAll);
        for (var i = 0; i < n; i++)
        {
            ref var b = ref _fieldAll[i]; if (!b.FallBack || b.Ruin || (uint)b.Kind >= (uint)_buildings.Length) continue; var k = _buildings[b.Kind]; var (s, co) = MathF.SinCos(b.Yaw);
            Vector2 local = k.Does.IsLine() ? new Vector2(1.2f, -2.6f) : new Vector2(MathF.Max(1, k.HalfWide) * 0.75f, -(MathF.Max(1, k.HalfDeep) + 1.4f)); // x across, z along its front (+Z)
            var x = b.X + local.X * co + local.Y * s; var z = b.Z - local.X * s + local.Y * co; _flagSpot = new Vector3((float)(x - c.OriginX), c.Sim.Ground(x, z), (float)(z - c.OriginZ)); _flagYaw = b.Yaw + 0.5f; _flagAt = b.Number; break;
        }
        if (_flagAt != was) Changed(_fallFlag);
    }

    private Vector3 FlareLight(byte kind, float strength) => kind == LightFlare ? FlareColour * _flareGlow * strength : default;
}
