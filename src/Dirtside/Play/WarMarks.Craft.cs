using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-picture, issue 89; docs/v0310/20-aircraft-plan.md 8.3): the signs of our own aircraft, once the aircraft themselves grow too small to read (600 to 900 m of view): for each that flies for the player now, and for
// the one in hand. A plate with the aircraft's picture stands where it flies, as high as it flies, with a point toward where it goes; the medics' square when they are aboard; amber when it is hurt. It is never joined with
// another, and where two signs meet it is this one that moves aside. Its words are the hand's (a click asks CraftUnder). The bugs' player has none. No garbage in a frame.
public sealed partial class WarMarks
{
    private static readonly (float, float) CraftFrom = (600f, 900f);
    private static readonly string[] CraftIcons = ["craft.sparrow", "craft.billygoat", "craft.lifter"];
    private CraftView[] _craft = []; private int _craftN;

    /// <summary>The Number of the aircraft in hand this frame, 0 none (CraftHand, the commands' own): its sign shows also when it flies for nobody or stands on the ground, with a bone rim.</summary>
    private int _craftInHand;

    /// <summary>The Number of our aircraft whose sign stands under a place on the window, 0 none.</summary>
    public int CraftUnder(Vector2 at) => At(at) is >= 0 and var m && _marks[m] is { Sign: Sign.Craft } q && (uint)(q.Craft - 1) < (uint)_craftN ? _craft[q.Craft - 1].Number : 0;

    private static bool InAir(in CraftView a) => a.Doing is CraftDoing.Climbing or CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes or CraftDoing.Landing || a.Doing == CraftDoing.Landed && a.Task != CraftTask.None;

    private void Aircraft(PlayContext c, IWar war)
    {
        _craftN = 0; if (c.BugsPlayed || c.Me != Side.Humans || Show(Sign.Craft) <= 0) return; _craftInHand = CraftHand.Of(c).Chosen; var all = AirBook.Of(c).Craft(war); if (_craft.Length < all.Length) _craft = new CraftView[64]; var t = c.Live.Blend;
        foreach (ref readonly var a in all)
        {
            if (_craftN == _craft.Length || !InAir(a) && a.Number != _craftInHand) continue; _craft[_craftN++] = a; float x = float.Lerp(a.X, a.ToX, t), z = float.Lerp(a.Z, a.ToZ, t);
            Add(new Thing { Sign = Sign.Craft, Craft = _craftN, Ours = true, Now = true, High = MathF.Max(1, float.Lerp(a.Y, a.ToY, t) - c.Battle.Ground(x, z)), X = x, Z = z, Group = -1, Building = -1, Many = 1, Share = a.Health, Text = "" });
        }
    }

    /// <summary>Which way on the window it goes; nothing for one that hangs or stands.</summary>
    private void Heads(ref Mark q, Ui.Projection project)
    {
        q.Way = default; if ((uint)(q.Craft - 1) >= (uint)_craftN) return; ref readonly var a = ref _craft[q.Craft - 1]; q.Chosen = a.Number == _craftInHand && a.Number != 0; if (a.Speed < 3 || !project(new Vector2(q.X + MathF.Sin(a.Yaw) * 20, q.Z + MathF.Cos(a.Yaw) * 20), q.High, out var on)) return; var d = on - q.At; if (d.LengthSquared() > 0.01f) q.Way = Vector2.Normalize(d);
    }

    private void CraftSign(IUi ui, in Mark q, Vector2 p, Vector2 h, float a)
    {
        if ((uint)(q.Craft - 1) >= (uint)_craftN) return; ref readonly var v = ref _craft[q.Craft - 1]; var ink = Bone with { W = a }; var hurt = q.Share < 0.6f;
        if (q.Way != default)
        {
            // From the plate's edge, whichever way that is, a point as long as a letter is high.
            var edge = MathF.Min(h.X / MathF.Max(0.01f, MathF.Abs(q.Way.X)), h.Y / MathF.Max(0.01f, MathF.Abs(q.Way.Y))) + 2; var root = p + q.Way * edge; var tip = root + q.Way * 6; var side = new Vector2(-q.Way.Y, q.Way.X) * 5; ui.Line2(root + side, tip, ink, 2.2f); ui.Line2(root - side, tip, ink, 2.2f);
        }
        ui.Box(p - h - new Vector2(1.5f, 1.5f), h * 2 + new Vector2(3, 3), q.Chosen ? Bone : new Vector4(0.02f, 0.02f, 0.02f, a), 3); ui.Box(p - h, h * 2, q.Chosen ? new Vector4(0.42f, 0.09f, 0.008f, a) : new Vector4(0.16f, 0.036f, 0.005f, a), 2);
        ui.Icon(CraftIcons[Math.Min((int)v.Kind, CraftIcons.Length - 1)], p - new Vector2(10, 10), 20, hurt ? Amber with { W = a } : new Vector4(1, 1, 1, a)); if (q.Share < 0.95f) Bar(ui, p + new Vector2(-h.X + 2, h.Y - 4), h.X * 2 - 4, q.Share, a);
        if (v.Medics >= 0) ui.Icon("craft.medics", p + new Vector2(h.X - 4, -h.Y - 7), 12, new Vector4(1, 1, 1, a));
    }
}
