using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-picture, issue 89): a labourer who takes his trolley back to the store for more. The rules send him to it, and then back with it (v0310-trolley). The picture has it in his hands (Places/HangarWork.cs), so he is drawn as
// a man who draws it: turned toward it, both fists on its bar, going backwards with the pushing clip played the other way (the crowd plays a walk backwards by itself when its man goes backwards). He turns about in under half
// a second, and back again when he lets go. From many threads: each call writes only its own slot.
public sealed partial class CrowdPart
{
    /// <summary>Radians a second he turns about with the bar.</summary>
    private const float TurnsWithIt = 8;

    private void StepDrawing(ref Slot s, in BodyView b)
    {
        if (b.Act == Act.Dead && b.Carrier < 0) { var lies = b; lies.Yaw += s.Swung; Step(ref s, in lies); return; } // killed while he drew it: he falls the way he was turned, and doesn't spin about in a tick
        var yaw = 0f; var draws = b.Act != Act.Dead && PlacesPart.Current is { } places && places.DrawsTrolley(b.Id, out yaw); var bare = draws && float.IsNaN(yaw); if (bare) draws = false; /* it stands at the store here: he walks there with empty hands */ var gap = MathF.IEEERemainder((draws ? yaw - b.Yaw : 0) - s.Swung, MathF.Tau); s.Swung += Math.Clamp(gap, -TurnsWithIt * Dt, TurnsWithIt * Dt);
        if (!draws && (MathF.Abs(MathF.IEEERemainder(s.Swung, MathF.Tau)) < 0.02f || b.Act == Act.Dead)) { s.Swung = 0; if (!bare) { Step(ref s, in b); return; } }
        var he = b; he.Yaw = b.Yaw + s.Swung; he.Act = draws ? Act.PushTrolley : bare ? Act.Walk : b.Act; Step(ref s, in he);
    }
}
