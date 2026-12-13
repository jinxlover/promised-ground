using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-picture, issue 89): a labourer who takes his trolley back to the store for more. The rules send him to it, and then back with it (v0310-trolley). The picture has it in his hands (Places/HangarWork.cs), so he is drawn as
// a man who draws it: turned toward it, both fists on its bar, going backwards with the pushing clip played the other way (the crowd plays a walk backwards by itself when its man goes backwards). He turns about in under half
// a second, and back again when he lets go. From many threads: each call writes only its own slot.
public sealed partial class CrowdPart
{
    /// <summary>Radians a second he turns about with the bar; and one who is down, on his belly, as he crawls off.</summary>
    private const float TurnsWithIt = 8, TurnsDown = 2;

    private void StepDrawing(ref Slot s, in BodyView b)
    {
        // Somebody else has him: the rules turn him with whoever holds, drags or carries him, as they turn any man, so he lies that way from then on.
        if (TakenUp(in s, in b)) { s.Swung = 0; Step(ref s, in b); return; }
        // Killed, hurt, thrown down or still getting up, he can't turn himself: he falls and lies the way he was turned. On his feet again he turns back, below.
        if (Lies(b.Act) || b.Act is Act.Dead or Act.Flinch || b.Move != 0 || s.MoveWas != 0 || s.UpLeft > 0) { var lies = b; lies.Yaw += s.Swung; lies.Move = Flown(b.Move, s.Swung); Step(ref s, in lies); return; }
        if (b.Act == Act.Crawl && b.Downed) // he crawls to cover: he comes round slowly from the way he lay, however fast the rules turn him
        {
            var way = s.Yaw1 + Math.Clamp(MathF.IEEERemainder(b.Yaw - s.Yaw1, MathF.Tau), -TurnsDown * Dt, TurnsDown * Dt); s.Swung = MathF.IEEERemainder(way - b.Yaw, MathF.Tau); if (MathF.Abs(s.Swung) < 0.02f) s.Swung = 0;
            var crawls = b; crawls.Yaw += s.Swung; Step(ref s, in crawls); return;
        }
        var yaw = 0f; var draws = PlacesPart.Current is { } places && places.DrawsTrolley(b.Id, out yaw); var bare = draws && float.IsNaN(yaw); if (bare) draws = false; /* it stands at the store here: he walks there with empty hands */ var gap = MathF.IEEERemainder((draws ? yaw - b.Yaw : 0) - s.Swung, MathF.Tau); s.Swung += Math.Clamp(gap, -TurnsWithIt * Dt, TurnsWithIt * Dt);
        if (!draws && MathF.Abs(MathF.IEEERemainder(s.Swung, MathF.Tau)) < 0.02f) { s.Swung = 0; if (!bare) { Step(ref s, in b); return; } }
        var he = b; he.Yaw = b.Yaw + s.Swung; he.Act = draws ? Act.PushTrolley : bare ? Act.Walk : b.Act; Step(ref s, in he);
    }

    /// <summary>Down, and not crawling: he stays where he is and as he is turned.</summary>
    private static bool Lies(Act act) => act is Act.Wounded or Act.CallMedic or Act.Bandage;

    /// <summary>A bug holds him, or he is carried, dragged, on a stretcher or aboard an aircraft. A man alive whom a bug drags off has no mark of it in the view: one who lies and yet is turned by the rules.</summary>
    private static bool TakenUp(in Slot s, in BodyView b) => b.Killer >= 0 || b.Carrier >= 0 || b.Where == 7 || (b.Marks & (BodyMarks.Dragged | BodyMarks.OnStretcher)) != 0
        || Lies(s.Act) && Lies(b.Act) && MathF.Abs(MathF.IEEERemainder(b.Yaw + s.Swung + s.Drift - s.Yaw1, MathF.Tau)) > 0.01f;

    /// <summary>A knock's way (KillClips.Knocked) as seen from how he is turned: the rules tell it from the way they have him face, and half turned about, thrown back is thrown forward.</summary>
    private static byte Flown(byte move, float swung)
    {
        var way = move - KillClips.KnockBase; if (move == 0 || way is < 0 or 4 or > 6) return move; var quarters = (int)MathF.Round(swung / (MathF.PI / 2)) & 3; if (way > 4) return quarters == 2 ? (byte)(KillClips.KnockBase + 11 - way) : move; // a dive to his left, to his right
        ReadOnlySpan<byte> turned = [2, 0, 1, 3], ways = [1, 2, 0, 3]; return (byte)(KillClips.KnockBase + ways[turned[way] - quarters & 3]); // back, forward, left, right in quarter turns from straight ahead, and the other way round
    }
}
