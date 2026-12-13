using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90): direct control and the host's answer. On this PC the rules answer in the same call. For an online guest the answer to T comes a round trip later, and what he reads meanwhile is still the answer
// to what he did before: so T keeps asking until it comes (interface.json craft.ask seconds at most), and an old answer is not taken for a new one. One for men and vehicles (here) and for an aircraft's gun (DirectPart.Air.cs).
public sealed partial class DirectPart
{
    private const string NoAnswer = "No answer", Cancelled = "Cancelled";
    /// <summary>The body asked for and not answered yet, by its Id (-1 none).</summary>
    private int _manAsk = -1;
    /// <summary>How long the answer may still take, and what the rules said last before he asked.</summary>
    private float _askTill; private string _askOld = "";
    /// <summary>Online, after he let go: so long the host's frames may still name what he let go of. Over as soon as one names nobody; Firm: not before its time, as the ask itself was never answered and that answer may still come.</summary>
    private float _old; private bool _oldFirm;

    private static float AskFor => MathF.Max(0.5f, InterfaceData.Now.Craft.Ask);
    private void Asks(PlayContext c) { _askTill = AskFor; _askOld = c.Battle.Steering().Why; }
    private void LetGoOnline(PlayContext c, bool firm) { if (c.Battle is not Net.RemoteWar) return; _old = AskFor / 2; _oldFirm = firm; }

    /// <summary>Steer, first, once a frame.</summary>
    private void AnswersAge(PlayContext c, float dt) { if (_old <= 0) return; _old -= dt; if (!_oldFirm && c.Battle.Steering() is { Body: < 0, Craft: 0 }) _old = 0; }

    /// <summary>Why he doesn't get what he asked for; null: no answer yet. Online the words may still be those of the last time, for the first half of the wait.</summary>
    private string? Refused(PlayContext c, in SteerNow now, float dt)
    {
        _askTill -= dt; return now.Why is { Length: > 0 } why && (c.Battle is not Net.RemoteWar || why != _askOld || _askTill < AskFor / 2) ? why : _askTill <= 0 ? NoAnswer : null;
    }
    private void NotTaken(PlayContext c, string why) { c.Battle.Steer(new Sim.Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); LetGoOnline(c, why is NoAnswer or Cancelled); Say(why); }

    // ---- A man or a vehicle, online

    private void ManAsk(PlayContext c, int id) { _manAsk = id; Asks(c); ManAsks(c, 0); }

    /// <summary>Steer, once a frame with nobody driven: the ask goes on; Esc ends it.</summary>
    private void ManHeld(PlayContext c, PlayInput input, float dt) { if (_manAsk < 0) return; if (input.Take("Escape")) { _manAsk = -1; NotTaken(c, Cancelled); return; } ManAsks(c, dt); }

    private void ManAsks(PlayContext c, float dt)
    {
        if (!Find(c, _manAsk, out var b) || b.Act == Act.Dead) { _manAsk = -1; NotTaken(c, "Nobody there"); return; }
        c.Battle.Steer(new Sim.Steer(_manAsk, Vector2.Zero, b.Yaw, 0, SteerKeys.None, (float)b.X, (float)b.Z, 1)); var now = c.Battle.Steering();
        if (now.Body >= 0 && _old <= 0) { _manAsk = -1; TakenInHand(c, now); return; } if (Refused(c, now, dt) is { } why) { _manAsk = -1; NotTaken(c, why); }
    }
}
