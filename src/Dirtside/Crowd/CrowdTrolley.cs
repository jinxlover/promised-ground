using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-picture, issue 89): a labourer who takes his trolley back to the store for more. The rules know of no trolley: to them he walks there. The picture has it in his hands (Places/HangarWork.cs), so he is drawn as
// a man who draws it: turned toward it, both fists on its bar, going backwards with the pushing clip played the other way (the crowd plays a walk backwards by itself when its man goes backwards). He turns about in under half
// a second, and back again when he lets go. From many threads: each call writes only its own slot.
public sealed partial class CrowdPart
{
    /// <summary>Radians a second he turns about with the bar.</summary>
    private const float TurnsWithIt = 8;

    private void StepDrawing(ref Slot s, in BodyView b)
    {
        var yaw = 0f; var draws = b.Act != Act.Dead && PlacesPart.Current is { } places && places.DrawsTrolley(b.Id, out yaw); var gap = MathF.IEEERemainder((draws ? yaw - b.Yaw : 0) - s.Swung, MathF.Tau); s.Swung += Math.Clamp(gap, -TurnsWithIt * Dt, TurnsWithIt * Dt);
        if (!draws && (MathF.Abs(MathF.IEEERemainder(s.Swung, MathF.Tau)) < 0.02f || b.Act == Act.Dead)) { s.Swung = 0; Step(ref s, in b); return; }
        var he = b; he.Yaw = b.Yaw + s.Swung; if (draws) he.Act = Act.PushTrolley; Step(ref s, in he);
    }
}
