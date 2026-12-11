using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

// v034-sky (contract decision 5): the turning gun mounts of ours (IWar.CopyMounts, each frame), as DefenceDraw.cs turns the spotlight's yoke. For each row: the building's place (its Number in
// the place list), its kind's "<kind>_mount.place" turned by Yaw at the kind's place head "mountAt" (in the building's frame), and "<kind>_barrels.place" (when there is one) at "barrelsAt"
// (in the mount's frame), pitched by Pitch: the barrels' model is one turning part about its own X (tools/blender/sky_mount.py), so the pitch is that part's phase. The Sky gun's hood and
// twin barrels (Kind 1), the Gun nest's machine gun on its post (Kind 2), the gun tower's ring (Kind 3, v034-garrison's model and head). Drawn as moving pieces (Twin), so turning them redraws
// no kept shadow. Only on a finished building that stands. Nothing is made per frame after a kind's first sight.
public sealed partial class PlacesPart
{
    /// <summary>One mounted kind: its turning pieces and their joints (from the building's place head; the art's numbers in tools/blender).</summary>
    private sealed class MountKind { public KindDraw? Mount, Barrels; public Vector3 MountAt, BarrelsAt; }
    private readonly Dictionary<string, MountKind?> _mountKinds = [];
    private readonly MountView[] _mountsNow = new MountView[256];
    /// <summary>By building Number: its last place in the place list (checked before use; looked for again when it moved).</summary>
    private readonly Dictionary<int, int> _mountPlace = [];

    partial void Mounts(LiveContext c)
    {
        if (_war is null) return; var n = _war.CopyMounts(_mountsNow); if (n <= 0) return; var kinds = c.Sim.Kinds;
        for (var i = 0; i < n; i++)
        {
            ref readonly var m = ref _mountsNow[i]; var at = MountPlace(m.Building); if (at < 0) continue; ref readonly var v = ref _view[at];
            if (v.Built < 0.999f || v.Health <= 0 || v.RuinAge > 0 || v.Kind >= kinds.Count) continue; var mk = MountKindOf(kinds[v.Kind].Name); if (mk?.Mount is null) continue;
            var foot = new Vector3((float)(v.X - c.OriginX), c.Sim.Ground(v.X, v.Z), (float)(v.Z - c.OriginZ)); var head = foot + Yawed(mk.MountAt, v.Yaw); var seed = ((uint)m.Building * 2654435761u >> 8) / 16777216f;
            var yaw = float.IsFinite(m.Yaw) ? m.Yaw : v.Yaw; var pitch = float.IsFinite(m.Pitch) ? m.Pitch : 0;
            Add(mk.Mount, new PlaceInstance { Place = new Vector4(head, yaw), State = new Vector4(1, 1, m.Firing ? 1 : 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0) });
            if (mk.Barrels is { } b) Add(b, new PlaceInstance { Place = new Vector4(head + Yawed(mk.BarrelsAt, yaw), yaw), State = new Vector4(1, 1, m.Firing ? 1 : 0, 0), Move = new Vector4(pitch, pitch, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0) });
        }
    }

    /// <summary>A point in a frame turned by yaw (the place pass's own turn: its +Z goes to (sin, cos)).</summary>
    private static Vector3 Yawed(Vector3 p, float yaw) { var (s, c) = MathF.SinCos(yaw); return new Vector3(p.X * c + p.Z * s, p.Y, -p.X * s + p.Z * c); }

    /// <summary>The place list's index of the building with this Number, or -1.</summary>
    private int MountPlace(int number)
    {
        if (_mountPlace.TryGetValue(number, out var at) && (uint)at < (uint)_count && _view[at].Id == number) return at;
        for (var k = 0; k < _count; k++) if (_view[k].Id == number) { _mountPlace[number] = k; return k; }
        return -1;
    }

    /// <summary>A kind's turning pieces, loaded once: "&lt;kind&gt;_mount.place" (none: the kind has no mount drawn), "&lt;kind&gt;_barrels.place", and the joints from "&lt;kind&gt;.place"'s head.</summary>
    private MountKind? MountKindOf(string kind)
    {
        if (_mountKinds.TryGetValue(kind, out var known)) return known;
        MountKind? mk = null; var mount = kind + "_mount"; var barrels = kind + "_barrels";
        if (PlaceModel.Exists(mount))
        {
            mk = new MountKind { Mount = Twin(Load(mount)), Barrels = PlaceModel.Exists(barrels) ? Twin(Load(barrels)) : null };
            try
            {
                if (PlaceModel.Exists(kind))
                {
                    using var f = File.OpenRead(PlaceModel.PathOf(kind)); var four = new byte[8]; if (f.Read(four, 0, 8) == 8 && BitConverter.ToInt32(four, 4) is var len and > 0 and <= 1 << 20)
                    {
                        var head = new byte[len]; if (f.Read(head, 0, len) == len) { using var j = JsonDocument.Parse(head); var r = j.RootElement; mk.MountAt = Joint(r, "mountAt"u8); mk.BarrelsAt = Joint(r, "barrelsAt"u8); }
                    }
                }
            }
            catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { } // no joints: at the foot
        }
        _mountKinds[kind] = mk; return mk;
    }

    private static Vector3 Joint(JsonElement r, ReadOnlySpan<byte> name) => r.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() >= 3 ? new Vector3(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle()) : Vector3.Zero;
}
