namespace Dirtside.Anim;

/// <summary>
/// v0.3.1 (v031-ragdoll; plan 07 D.2 "the shared pin table"): how each kill move takes hold of a man, for the offline bake (tools/killbake) and the live ragdolls
/// (Crowd/CrowdLive.cs) alike, so the two can't drift apart. Pins: (his bone, the bug's socket) pairs while held; a socket is the bug's own "grip_l", "grip_r" or "jaw" (its
/// body.json sockets), or "partner" / "partner2", the grip of a pack move's partner bug (the first partner's left grip, the second's right). Strike: the bug's joints that strike
/// him as boxes (half size, m). A move not listed holds his chest in the bug's left grip. Picture only: the rules decide who is held, where and for how long.
/// </summary>
public static class KillPins
{
    public static readonly Dictionary<string, ((string Bone, string Socket)[] Pins, (string Joint, float Half)[] Strike)> Ways = new()
    {
        ["blade_shears"] = ([("RightForeArm", "grip_r"), ("Spine2", "grip_l")], []), ["blade_lip"] = ([("Spine2", "grip_l"), ("Neck", "grip_r")], [("head", 0.18f)]), ["blade_jaws"] = ([("Spine2", "jaw")], []),
        ["blade_tug"] = ([("LeftForeArm", "grip_l"), ("RightLeg", "partner")], []), ["blade_pin"] = ([("Spine2", "grip_r"), ("LeftLeg", "grip_l")], []),
        ["shield_throw"] = ([("Hips", "grip_l"), ("Spine2", "grip_r")], []), ["shield_rim"] = ([], [("arm_l_c", 0.35f), ("arm_r_c", 0.35f)]), ["shield_dig"] = ([("Hips", "grip_l"), ("Spine2", "grip_r")], []),
        ["tunnel_furrow"] = ([("Spine2", "grip_r")], [("head", 0.9f)]), ["tunnel_tear"] = ([("Spine2", "grip_l"), ("Hips", "grip_r")], []), ["tunnel_stamp"] = ([], [("leg_l1_d", 0.45f)]),
        ["tunnel_shake"] = ([("Spine2", "jaw")], []), ["psy_snatch"] = ([("Spine2", "grip_l"), ("Spine", "grip_r")], []), ["psy_spread"] = ([("LeftForeArm", "grip_l"), ("RightForeArm", "grip_r")], []),
        ["psy_lift"] = ([("Spine2", "grip_l"), ("Neck", "jaw")], []), ["psy_hold"] = ([("Spine2", "grip_l"), ("RightForeArm", "grip_r")], []), ["glue_pull"] = ([("LeftForeArm", "jaw")], []),
        ["glue_seal"] = ([], []), ["glue_twist"] = ([("LeftLeg", "jaw")], []), ["glue_drag"] = ([("Spine2", "jaw")], []), ["flame_embrace"] = ([("Spine2", "grip_l"), ("Spine", "grip_r")], []),
        ["flame_jaws"] = ([("Spine2", "jaw")], []), ["mason_swat"] = ([], [("arm_r_c", 0.3f)]), ["mason_plaster"] = ([], [("arm_l_c", 0.25f), ("arm_r_c", 0.25f)]),
        ["mason_scoop"] = ([("Hips", "grip_l"), ("Spine2", "grip_r")], []), ["biter_snip"] = ([("LeftForeArm", "jaw")], []), ["biter_hock"] = ([("LeftLeg", "jaw")], []), ["biter_drag"] = ([("Spine2", "jaw")], []),
        ["guard_crush"] = ([("Spine2", "grip_l")], [("head", 0.45f)]), ["guard_toss"] = ([("Hips", "grip_l"), ("Spine2", "grip_r")], []), ["guard_jaws"] = ([("Spine2", "jaw")], []),
        ["guard_gore"] = ([("Spine2", "grip_l")], [("head", 0.4f)]),
        // v0.3.1 (v031-melee, plan 07 A.7, B.4): the big bugs' mauls (the jaws take him; a foreleg pins him for the rend) and the small bugs' packs (each partner's own grip, from its
        // spot beside the main bug: kills.json partnerAhead/Aside, partner2Ahead/Aside, where the rules walk it).
        ["tunnel_maul"] = ([("Spine2", "jaw"), ("Hips", "grip_l")], []), ["tunnel_rend"] = ([("Hips", "grip_l"), ("Spine2", "jaw")], [("leg_l1_d", 0.45f)]),
        ["shield_maul"] = ([("Hips", "grip_l"), ("Spine2", "grip_r")], [("arm_r_c", 0.35f)]), ["guard_maul"] = ([("Spine2", "jaw"), ("Hips", "grip_l")], []),
        ["blade_pack"] = ([("LeftForeArm", "grip_l"), ("RightForeArm", "partner"), ("LeftLeg", "partner2")], []), ["biter_pair"] = ([("Spine2", "jaw"), ("Hips", "partner")], []),
    };

    /// <summary>A move with no row of its own: his chest in the bug's left grip.</summary>
    public static readonly ((string Bone, string Socket)[] Pins, (string Joint, float Half)[] Strike) Usual = ([("Spine2", "grip_l")], []);

    /// <summary>The most pins one move has (blade_pack's three).</summary>
    public const int Most = 3;

    /// <summary>The bug's own sockets a pin can name, by number (a partner's grip is its own grip_l or grip_r).</summary>
    public static readonly string[] Sockets = ["grip_l", "grip_r", "jaw"];

    /// <summary>How a move takes hold: its row, else <see cref="Usual"/>.</summary>
    public static ((string Bone, string Socket)[] Pins, (string Joint, float Half)[] Strike) Of(string move) => Ways.TryGetValue(move, out var w) ? w : Usual;

    /// <summary>Seconds into the move when the grip closes (the bake's beat, and the live pins').</summary>
    public static float Grip(Sim.Battle.BattleData.KillMove m) => Math.Clamp(m.SaveWindow * 0.35f, 0.12f, 0.45f);

    /// <summary>Seconds into the move when the grip opens: the throw, else the move's end.</summary>
    public static float Release(Sim.Battle.BattleData.KillMove m) => m.ThrowSpeed > 0 ? m.ThrowAt : m.Length;

    /// <summary>The ragdoll bone a rules part tears at (kills.json "arm", "leg_r", "halves"...): either arm or leg alone is the left one.</summary>
    public static string Bone(string part) => part switch { "arm" or "arm_l" => "LeftArm", "arm_r" => "RightArm", "leg" or "leg_l" => "LeftUpLeg", "leg_r" => "RightUpLeg", "head" => "Neck", "halves" => "Spine", _ => "" };
}
