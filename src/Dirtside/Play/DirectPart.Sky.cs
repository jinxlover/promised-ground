using System.Numerics;
using Dirtside.Scene;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v034-sky (B03): the Sky gun by hand (T on one of its crew; the rules' SteerNow Mode 3). First: the layer's sight over his shoulder behind the breech, looking where the hands lay the guns
// (the mount follows at its crew's rate; the rules and the look both hold the pitch between Least and 85 degrees); right narrows it as the nest's sight does. Second (T): low behind the mount,
// looking up along the look. No held hands: the guns are the mount's, drawn on it (Places/MountDraw.cs), and the layer himself is out of the way.
public sealed partial class DirectPart
{
    partial void SkyView(PlayContext c, PlayCamera hand, BattleData.SteerData st, float dt, Vector3 fwd, bool scope)
    {
        var n = st.Nest ?? Nest0; var eye = new Vector3(_now.EyeX, _now.EyeY, _now.EyeZ);
        if (!float.IsFinite(eye.X + eye.Y + eye.Z) || eye == default) eye = new Vector3(_eye.X, c.Battle.Ground(_eye.X, _eye.Y) + st.Eye + 0.4f, _eye.Y);
        Crowd.CrowdPart.HiddenBody = _body;
        if (_view == DirectView.Shoulder)
        {
            Ease(st.Fov, dt); var flat = Ahead3(_now.TurretYaw, 0); var want = eye - flat * 4.5f + Vector3.UnitY * 1.2f;
            Hold(c, hand, PullIn(c, eye, want), fwd, Lens.Direct(_fov, st.FarClamp)); return;
        }
        Ease(scope ? n.ScopeFov : n.Fov, dt); Hold(c, hand, eye, fwd, LensOf(st));
    }
}
