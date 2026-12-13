using System.Numerics;
using Dirtside.Assets;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-art-crew; docs/design/GAME_BIBLE.md 8.58 "The men"). The dress of the men of the air: looks only, the rules are not touched.
//  - A labourer who serves a hangar wears the hangar's things (worker_hangar.glb: sacking mitts, knee pads, the big square). The rules say who he is: his job.
//  - The crews inside the aircraft are no bodies of the rules. Whoever draws an aircraft asks for them here, seat by seat, each frame (Aboard): soldier_flyer.glb in one of its own clips.
public sealed partial class CrowdPart
{
    /// <summary>Most crew asked for in one frame: 64 aircraft with four each.</summary>
    private const int MostAboard = 256;
    private struct Seated { public Vector3 At, Was; public Quaternion Turn, TurnWas; public Act Act; public int Who; }
    private int _hangarKind = -1, _labourer = -1, _flyerKind = -1, _hangarOf = -1; private readonly Seated[] _aboard = new Seated[MostAboard]; private int _aboardCount; private double _aboardAt, _aboardWas;

    /// <summary>The two kinds, only where there is a base (no hangar stands without one). A missing or broken file is said: the labourer keeps his own clothes, and no crew is drawn.</summary>
    private void LoadCrews(List<CrowdKind> kinds, Action<string> say)
    {
        if (_c.Sim is not IWar { AtWar: true } war) return; var at = Array.FindIndex(_infos, k => k.Name == "worker" && !k.IsPlace); _labourer = at >= 0 ? _kindOf[at] : -1;
        for (var i = 0; i < war.BuildingKinds.Count; i++) if (war.BuildingKinds[i].Does == Purpose.Hangar) { _hangarOf = i; break; }
        if (_labourer >= 0 && Load("worker_hangar", Side.Humans) is { } dressed)
        {
            if (dressed.Clips.Length == kinds[_labourer].Clips.Length) { _hangarKind = kinds.Count; kinds.Add(dressed); } else say("BROKEN FILE worker_hangar: its clips are not the labourer's, so he keeps his own clothes"); // he changes clothes in the middle of a clip
        }
        if (Load("soldier_flyer", Side.Nobody) is { } flyer) { _flyerKind = kinds.Count; kinds.Add(flyer); } // Nobody: no man of the rules, so none of the clips a man dies by
        CrowdKind? Load(string name, Side side)
        {
            if (!File.Exists(Path.Combine(AssetFolder.Find(), "models", name + ".glb"))) { say($"MISSING FILE {name}.glb: not drawn"); return null; }
            try { return CrowdKind.Load(new KindInfo(name, side, false, 0.4f, 1.85f, ["standard"], []), say) is { } made && !made.Source.Model.Path.StartsWith("generated:", StringComparison.Ordinal) ? made : null; }
            catch (Exception e) when (e is AssetException or IOException or InvalidOperationException) { say($"BROKEN FILE {name}: not drawn ({e.Message})"); return null; }
        }
    }

    /// <summary>Whether this labourer wears the hangar's things: at work on an aircraft, or a hangar's own man between two jobs or on the run. Once dead he keeps what he had on.</summary>
    private bool Hangs(in Slot s, in BodyView b) => b.Act == Act.Dead ? !s.Fresh && s.Kind == _hangarKind : b.Job switch
    {
        (byte)BodyJob.LoadingAircraft => true,
        (byte)BodyJob.Crew => _hangarOf >= 0 && b.JobOf == _hangarOf,
        (byte)BodyJob.Mending or (byte)BodyJob.Running => !s.Fresh && s.Kind == _hangarKind, // mending an aircraft is the same job by another name; a man who runs for his life doesn't change first
        _ => false,
    };

    /// <summary>
    /// One man of an aircraft's crew this frame. Call it from a part's Frame (after the crowd's, as every part with the usual Order is), once for each man to be seen; nothing is kept for the next frame.
    /// False: no room, or the model is missing.
    /// </summary>
    /// <param name="act">Pilot, GunSeat, DoorGun, DoorGunFire, DoorGunLow or DoorGunLowFire.</param>
    /// <param name="at">His place in the picture (the sidecar's crew "at", carried by the aircraft): his clip's origin, on his floor. <paramref name="was"/>: last frame's, measured from this frame's origin.</param>
    /// <param name="turn">The aircraft's turn times <see cref="Seat"/> of the sidecar's crew "face"; <paramref name="turnWas"/>: last frame's.</param>
    /// <param name="who">A number that stays his (the aircraft's Number * 4 + his seat): his army's paint, and where in his clip he is.</param>
    public bool Aboard(Act act, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas, int who)
    {
        if (_flyerKind < 0 || _aboardCount >= _aboard.Length) return false; _aboard[_aboardCount++] = new Seated { At = at, Was = was, Turn = turn, TurnWas = turnWas, Act = act, Who = who }; return true;
    }

    /// <summary>The turn, in an aircraft's own frame, of a man who faces <paramref name="face"/> there (the sidecars' "face": level). Models face +X.</summary>
    public static Quaternion Seat(Vector3 face) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-face.Z, face.X));

    /// <summary>At the crowd's Frame: last frame's crews are forgotten, and the clock is read.</summary>
    private void CrewsNow(LiveContext c) { _aboardCount = 0; _aboardAt = c.Time; _aboardWas = c.PreviousTime; }

    /// <summary>The crews into the list of loads (Fill), after everything the bodies put there.</summary>
    private void FillCrews()
    {
        if (_flyerKind < 0) return; var kind = _kinds[_flyerKind];
        for (var i = 0; i < _aboardCount && _loadCount < _loads.Length; i++)
        {
            ref readonly var m = ref _aboard[i]; var play = kind.Acts[(int)m.Act][0]; ref readonly var clip = ref kind.Clips[play.Clip]; var ahead = Hash(m.Who, 5) * clip.Length; var turnWas = Quaternion.Dot(m.Turn, m.TurnWas) < 0 ? -m.TurnWas : m.TurnWas; var l = _loadCount++;
            _loads[l] = new CrowdPass.Body
            {
                Place = new Vector4(m.At, 1), Turn = m.Turn, OldPlace = new Vector4(m.Was, Hash(m.Who, 1)), OldTurn = turnWas, // size 1 for all of them: the seats are made for that man
                Pose = new Vector4(FrameOf(clip, (float)(_aboardAt % 3600) + ahead, play.Hold), 0, 0, 0.2f), OldPose = new Vector4(FrameOf(clip, (float)(_aboardWas % 3600) + ahead, play.Hold), 0, 0, 0),
                Look = (uint)kind.FirstLook | (kind.Source.Coat is null ? 0 : (uint)PaintSchemes.Of(m.Who) << 16),
            };
            _loadKind[l] = _flyerKind;
        }
    }
}
