using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.1.2 (crates W2, B2; the model is warart's, tools/blender/war/build_crate.py): ammo crates are drawn as their open box and three bays (laser cartridges, shells, rockets), each bay
// filled with its own kind's share, so a kind switched off is seen to be missing. A crate on the ground comes from the places list (its bays from what it holds, asked twice a second);
// a crate carried by its team comes from IWar.CopyLifts, at the height of their hands, turned along their walk. Nothing is made per crate or per frame after the first.
// v0.3.2 (v032-orbit): every kind of ammo crate the rules have (Purpose.Crate: the plain crate, the ammunition drop from orbit), each with its own <name>_box and <name>_<bay> files
// (tools/blender/war/build_drops.py); a carried one is drawn as the kind it was on the ground.
public sealed partial class PlacesPart
{
    /// <summary>One kind of ammo crate as drawn: its rules' kind, its box and bays, and their moving twins for carrying.</summary>
    private sealed class CrateLook { public int Sim; public KindDraw Box = null!, BoxHeld = null!; public readonly KindDraw?[] Bays = new KindDraw?[3], BaysHeld = new KindDraw?[3]; }
    private CrateLook[] _crateLooks = []; private bool _crateLooked; private int _crateHash;
    private readonly Dictionary<int, Vector3> _crateFill = []; private readonly Dictionary<int, int> _crateKindOf = []; private readonly StoreNow[] _crateStore = new StoreNow[16]; private readonly LiftNow[] _lifts = new LiftNow[64];
    private int _crateFillAt = -100;
    private static readonly string[] Bays = ["cartridges", "shells", "rockets"];

    /// <summary>The kinds of ammo crate whose box and bays are all there to draw them by (the rest: their plain model, as any building). Found once.</summary>
    private CrateLook[] CrateLooks(LiveContext c)
    {
        if (_crateLooked) return _crateLooks; _crateLooked = true; if (_war is null) return _crateLooks; var found = new List<CrateLook>(); var kinds = _war.BuildingKinds;
        for (var i = 0; i < c.Sim.Kinds.Count; i++)
        {
            var info = c.Sim.Kinds[i]; if (!info.IsPlace) continue; var crate = false; foreach (var b in kinds) if (b.Name == info.Name && b.Does == Purpose.Crate) { crate = true; break; } if (!crate) continue;
            var name = info.Name; if (!PlaceModel.Exists(name + "_box")) continue; var all = true; foreach (var bay in Bays) all &= PlaceModel.Exists(name + "_" + bay); if (!all) continue;
            var look = new CrateLook { Sim = i, Box = Load(name + "_box") }; for (var b = 0; b < 3; b++) look.Bays[b] = Load(name + "_" + Bays[b]);
            look.BoxHeld = Twin(look.Box); for (var b = 0; b < 3; b++) look.BaysHeld[b] = Twin(look.Bays[b]!); found.Add(look); // v0.1.3 (perf, playtest 13): carried crates are drawn as moving pieces
        }
        return _crateLooks = [.. found];
    }

    private CrateLook? CrateLookOf(LiveContext c, int sim) { foreach (var l in CrateLooks(c)) if (l.Sim == sim) return l; return null; }

    /// <summary>Twice a second: how full each standing crate's bays are (its store, by kind, of what a crate holds of that kind), and which kind each crate is (for when it is carried).</summary>
    private void CrateFills(LiveContext c)
    {
        if (CrateLooks(c).Length == 0 || c.Sim.Tick - _crateFillAt < 10 && c.Sim.Tick >= _crateFillAt) return; _crateFillAt = (int)c.Sim.Tick; if (_crateFill.Count > 1024) { _crateFill.Clear(); _crateKindOf.Clear(); } var su = (c.Sim as Dirtside.Sim.Battle.IChanging)?.Data.Supply; if (su is null) return;
        for (var i = 0; i < _count; i++)
        {
            ref readonly var v = ref _view[i]; if (CrateLookOf(c, v.Kind) is null || v.Health <= 0.001f) continue; var n = _war!.CopyStore(v.Id, _crateStore); var fill = Vector3.Zero;
            for (var k = 0; k < n; k++) { ref readonly var s = ref _crateStore[k]; var most = s.Good switch { Good.Cartridges => su.CrateCartridges, Good.Shells => su.CrateShells, Good.Rockets => su.CrateRockets, _ => 0 }; if (most <= 0) continue; var share = Math.Clamp(s.Has / (float)most, 0, 1); if (s.Good == Good.Cartridges) fill.X = share; else if (s.Good == Good.Shells) fill.Y = share; else fill.Z = share; }
            _crateFill[v.Id] = fill; _crateKindOf[v.Id] = v.Kind;
        }
    }

    /// <summary>A standing crate of ours: its box and its three bays. True: drawn here.</summary>
    private bool StandingCrate(LiveContext c, ref Held h, in PlaceView v)
    {
        if (CrateLookOf(c, v.Kind) is not { } look) return false; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ)); var fill = _crateFill.TryGetValue(v.Id, out var f) ? f : new Vector3(v.Full);
        Crate(look, at, v.Yaw, v.Health, h.Seed, fill); return true;
    }

    /// <summary>The crates being carried (or lifted, or lowered) now, in their carriers' hands.</summary>
    private void CarriedCrates(LiveContext c)
    {
        var looks = CrateLooks(c); if (_war is null) return; var n = _war.CopyLifts(_lifts); var hash = 0; foreach (var l in looks) hash = hash * 31 + l.Box.Count;
        for (var i = 0; i < n; i++)
        {
            ref readonly var l = ref _lifts[i]; if (l.Cartridges < 0) { CarriedCradle(c, l); continue; } /* v0.3.5 (v035-raid): a cradle, by its own model (Crowd/CradleDraw.cs) */ if (looks.Length == 0) continue; var look = _crateKindOf.TryGetValue(l.Crate, out var kind) && CrateLookOf(c, kind) is { } own ? own : looks[0]; // never seen on the ground: the first crate kind (the plain crate)
            Crate(look, new Vector3((float)(l.X - c.OriginX), l.Y, (float)(l.Z - c.OriginZ)), l.Yaw, 1, (uint)l.Crate * 2654435761u / 4294967296f, new Vector3(l.Cartridges, l.Shells, l.Rockets), held: true);
        }
        // v0.1.3 (perf, playtest 13): carried crates are moving pieces (their shadows follow them every frame by themselves); the kept shadows of the crates on the ground are
        // made again only when those change (before, every frame anything was carried redrew every kept shadow)
        foreach (var look in looks) for (var b = 0; b < 3; b++) if (look.Bays[b] is { } k) for (var j = 0; j < k.Count; j++) hash = hash * 31 + (int)(k.Items[j].Place.X * 8) * 7 + (int)(k.Items[j].Place.Z * 8) + (int)(k.Items[j].State.W * 40) * 3 + (int)(k.Items[j].Place.W * 16);
        if (hash != _crateHash) foreach (var look in looks) { look.Box.StillChanged = true; foreach (var k in look.Bays) if (k is not null) k.StillChanged = true; } _crateHash = hash;
    }

    /// <summary>One crate: the open box, and each bay with its own share (a STACK part that empties from the top).</summary>
    private void Crate(CrateLook look, Vector3 at, float yaw, float health, float seed, Vector3 fill, bool held = false)
    {
        var item = new PlaceInstance { Place = new Vector4(at, yaw), State = new Vector4(1, health, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0) };
        var bays = held ? look.BaysHeld : look.Bays; Add(held ? look.BoxHeld : look.Box, item); for (var b = 0; b < 3; b++) if (bays[b] is { } k) Add(k, item with { State = new Vector4(1, health, 0, b == 0 ? fill.X : b == 1 ? fill.Y : fill.Z) });
    }
}
