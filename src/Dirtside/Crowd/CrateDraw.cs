using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.1.2 (crates W2, B2; the model is warart's, tools/blender/war/build_crate.py): ammo crates are drawn as their open box and three bays (laser cartridges, shells, rockets), each bay
// filled with its own kind's share, so a kind switched off is seen to be missing. A crate on the ground comes from the places list (its bays from what it holds, asked twice a second);
// a crate carried by its team comes from IWar.CopyLifts, at the height of their hands, turned along their walk. Nothing is made per crate or per frame after the first.
public sealed partial class PlacesPart
{
    private KindDraw? _crateBox, _crateBoxHeld; private readonly KindDraw?[] _crateBays = new KindDraw?[3], _crateBaysHeld = new KindDraw?[3]; private int _crateSim = -2, _crateHash;
    private readonly Dictionary<int, Vector3> _crateFill = []; private readonly StoreNow[] _crateStore = new StoreNow[16]; private readonly LiftNow[] _lifts = new LiftNow[64];
    private int _crateFillAt = -100;
    private static readonly string[] BayFiles = ["crate_cartridges", "crate_shells", "crate_rockets"];

    /// <summary>The rules' kind of the ammo crate, when its box and bays are all there to draw it by (else -1: the plain model, as any building).</summary>
    private int CrateSim(LiveContext c)
    {
        if (_crateSim != -2) return _crateSim; _crateSim = -1; if (_war is null || !PlaceModel.Exists("crate_box")) return -1; foreach (var f in BayFiles) if (!PlaceModel.Exists(f)) return -1;
        for (var i = 0; i < c.Sim.Kinds.Count; i++) if (c.Sim.Kinds[i].IsPlace && c.Sim.Kinds[i].Name == "crate") { _crateSim = i; break; }
        if (_crateSim < 0) return -1; _crateBox = Load("crate_box"); for (var b = 0; b < 3; b++) _crateBays[b] = Load(BayFiles[b]);
        _crateBoxHeld = Twin(_crateBox); for (var b = 0; b < 3; b++) _crateBaysHeld[b] = Twin(_crateBays[b]!); return _crateSim; // v0.1.3 (perf, playtest 13): carried crates are drawn as moving pieces
    }

    /// <summary>Twice a second: how full each standing crate's bays are (its store, by kind, of what a crate holds of that kind).</summary>
    private void CrateFills(LiveContext c)
    {
        if (CrateSim(c) < 0 || c.Sim.Tick - _crateFillAt < 10 && c.Sim.Tick >= _crateFillAt) return; _crateFillAt = (int)c.Sim.Tick; if (_crateFill.Count > 1024) _crateFill.Clear(); var su = (c.Sim as Dirtside.Sim.Battle.IChanging)?.Data.Supply; if (su is null) return;
        for (var i = 0; i < _count; i++)
        {
            ref readonly var v = ref _view[i]; if (v.Kind != _crateSim || v.Health <= 0.001f) continue; var n = _war!.CopyStore(v.Id, _crateStore); var fill = Vector3.Zero;
            for (var k = 0; k < n; k++) { ref readonly var s = ref _crateStore[k]; var most = s.Good switch { Good.Cartridges => su.CrateCartridges, Good.Shells => su.CrateShells, Good.Rockets => su.CrateRockets, _ => 0 }; if (most <= 0) continue; var share = Math.Clamp(s.Has / (float)most, 0, 1); if (s.Good == Good.Cartridges) fill.X = share; else if (s.Good == Good.Shells) fill.Y = share; else fill.Z = share; }
            _crateFill[v.Id] = fill;
        }
    }

    /// <summary>A standing crate of ours: its box and its three bays. True: drawn here.</summary>
    private bool StandingCrate(LiveContext c, ref Held h, in PlaceView v)
    {
        if (v.Kind != CrateSim(c) || _crateBox is null) return false; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ)); var fill = _crateFill.TryGetValue(v.Id, out var f) ? f : new Vector3(v.Full);
        Crate(at, v.Yaw, v.Health, h.Seed, fill); return true;
    }

    /// <summary>The crates being carried (or lifted, or lowered) now, in their carriers' hands.</summary>
    private void CarriedCrates(LiveContext c)
    {
        if (_war is null || CrateSim(c) < 0 || _crateBox is null) return; var n = _war.CopyLifts(_lifts); var hash = _crateBox.Count;
        for (var i = 0; i < n; i++) { ref readonly var l = ref _lifts[i]; Crate(new Vector3((float)(l.X - c.OriginX), l.Y, (float)(l.Z - c.OriginZ)), l.Yaw, 1, (uint)l.Crate * 2654435761u / 4294967296f, new Vector3(l.Cartridges, l.Shells, l.Rockets), held: true); }
        // v0.1.3 (perf, playtest 13): carried crates are moving pieces (their shadows follow them every frame by themselves); the kept shadows of the crates on the ground are
        // made again only when those change (before, every frame anything was carried redrew every kept shadow)
        for (var b = 0; b < 3; b++) if (_crateBays[b] is { } k) for (var j = 0; j < k.Count; j++) hash = hash * 31 + (int)(k.Items[j].Place.X * 8) * 7 + (int)(k.Items[j].Place.Z * 8) + (int)(k.Items[j].State.W * 40) * 3 + (int)(k.Items[j].Place.W * 16);
        if (hash != _crateHash) { _crateBox.StillChanged = true; foreach (var k in _crateBays) if (k is not null) k.StillChanged = true; } _crateHash = hash;
    }

    /// <summary>One crate: the open box, and each bay with its own share (a STACK part that empties from the top).</summary>
    private void Crate(Vector3 at, float yaw, float health, float seed, Vector3 fill, bool held = false)
    {
        var item = new PlaceInstance { Place = new Vector4(at, yaw), State = new Vector4(1, health, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0) };
        var bays = held ? _crateBaysHeld : _crateBays; Add((held ? _crateBoxHeld : _crateBox)!, item); for (var b = 0; b < 3; b++) if (bays[b] is { } k) Add(k, item with { State = new Vector4(1, health, 0, b == 0 ? fill.X : b == 1 ? fill.Y : fill.Z) });
    }
}
