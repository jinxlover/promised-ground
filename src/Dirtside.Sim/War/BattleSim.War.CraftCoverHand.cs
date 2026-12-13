using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-cover, issue 81; docs/v0310/20-aircraft-plan.md 5.6): a Billygoat's chin gun in the player's hands. The rules' side: the window names the aircraft in Steer.Craft (its Number), sends where he looks and the
// Fire key, and reads SteerNow (Craft, Mode 4).
// The crew go on flying it, over its circle or on its way; their own door gun and rockets go on too. The gun turns to the look at its own rate and only as far as its ball lets it; it uses the same rounds, and it won't fire
// where a round would land within cover.ours metres of one of ours, nor while it breaks away from a dart. It ends when he lets go, when it lands, and when it is shot down.
// Held state like the rest of the hands: not saved, nobody's order. No body is driven meanwhile (BattleSim.Steer.cs: _steerI is -1).
public sealed partial class BattleSim
{
    private const string HandNoGun = "No gun to take", HandOnGround = "Not in the air", HandShotDown = "Shot down", HandLanded = "Landed", HandNoRounds = "No rounds", HandOurs = "Ours are there", HandOffArc = "Out of its reach", HandBreaks = "Dodging", HandTurning = "Turning", HandReady = "Ready";

    /// <summary>The eye: over the gun's ball and behind it (m), so that the model's nose and barrel stand below the sight. It goes with the model (billygoat.vehicle.json, turret).</summary>
    private const float ChinEyeUp = 0.55f, ChinEyeBack = 0.5f;
    /// <summary>The same from its middle, in its own frame (X metres ahead, Y up): the window stands the eye on the aircraft as it is drawn between two ticks, so the view doesn't jerk (v0310-hand).</summary>
    public static readonly Vector2 ChinEye = new(ChinAhead - ChinEyeBack, ChinUp + ChinEyeUp);

    /// <summary>The Number of the aircraft whose gun the player holds (0 none), and the one the window last asked for: asked again for one that ended, nothing happens.</summary>
    [Save.Made("the player's hands: held state, not an order; a loaded war starts with nobody driven")] private int _steerCraft, _steerCraftAsked;
    [Save.Made("the player's hands: held state")] private string _steerCraftWord = HandReady;
    [Save.Made("the player's hands: held state")] private Vector3 _steerCraftEye, _steerCraftWay, _steerCraftLand;

    private bool InHand(in CraftSlot c) => _steerCraft != 0 && _steerCraft == c.Number;

    /// <summary>SteerHands, first: the hands are on an aircraft's gun, or were. True: they are, and no body is driven.</summary>
    private bool CraftHeld(in Sim.Steer steer)
    {
        if (steer.Craft <= 0) { _steerCraft = _steerCraftAsked = 0; return false; }
        if (steer.Craft != _steerCraftAsked)
        {
            _steerCraftAsked = steer.Craft; _steerAsked = -1; var k = _w is null ? -1 : CraftAt(steer.Craft); var why = k < 0 ? SteerNobody : _craft[k].Kind != CraftKind.Billygoat ? HandNoGun : !Aloft(_craft[k]) || Downed(_craft[k].Doing) ? HandOnGround : ""; LetGo(why);
            if (why.Length == 0) { _steerCraft = steer.Craft; _steerCraftWord = HandTurning; ref readonly var c = ref _craft[k]; _steer = new Sim.Steer(-1, Vector2.Zero, c.Yaw + c.GunYaw, c.GunPitch, SteerKeys.None, c.X, c.Z, 1, steer.Craft); _steerCraftEye = new(c.X, c.Y, c.Z); }
        }
        if (_steerCraft == 0) return true; _steerHeld = steer.Keys; var was = _steer; _steer = steer with { Body = -1, Yaw = float.IsFinite(steer.Yaw) ? steer.Yaw : was.Yaw, Pitch = float.IsFinite(steer.Pitch) ? Math.Clamp(steer.Pitch, -1.4f, 1.4f) : was.Pitch, Move = Vector2.Zero }; return true;
    }

    /// <summary>StepCovers, first: it landed or was lost: the hand ends, and Steering says why.</summary>
    private void CraftHandEnds() { if (_steerCraft == 0) return; var k = CraftAt(_steerCraft); if (k < 0 || _craft[k].Hp <= 0 || Downed(_craft[k].Doing)) LetGo(HandShotDown); else if (!Aloft(_craft[k])) LetGo(HandLanded); }

    /// <summary>CoverGuns: the chin gun follows his look, and fires while Fire is held.</summary>
    private void HandGun(int k, ref CraftSlot c, ref CoverSlot v, Vector3 ahead, Vector3 left, Vector3 up, int by)
    {
        var pivot = new Vector3(c.X, c.Y, c.Z) + ahead * ChinAhead + up * ChinUp; var (sy, cy) = MathF.SinCos(_steer.Yaw); var (sp, cp) = MathF.SinCos(_steer.Pitch); var laid = ChinLays(ref c, new Vector3(sy * cp, sp, cy * cp), ahead, left, up, out var dir); v.Burst = 0; v.Pause = 0;
        _steerCraftEye = pivot + up * ChinEyeUp - ahead * ChinEyeBack; _steerCraftWay = dir; var muzzle = pivot + dir * ChinLong; var free = ChinLands(muzzle, dir, by, out var far); _steerCraftLand = muzzle + dir * far; var out1 = far >= ChinMost;
        _steerCraftWord = c.Rounds <= 0 ? HandNoRounds : c.Breaks > 0 ? HandBreaks : !laid ? HandTurning : out1 ? HandOffArc : !free ? HandOurs : HandReady; if ((_steerHeld & SteerKeys.Fire) != 0 && free && c.Rounds > 0 && c.Breaks == 0 && v.Cool <= 0) ChinFires(k, ref c, ref v, pivot, dir, by);
    }

    /// <summary>Steering while an aircraft's gun is in hand: Mode 4; the gun as it lies in the world, the eye over it, where a round would land, its rounds, the word.</summary>
    private SteerNow CraftGunNow()
    {
        var k = CraftAt(_steerCraft); if (k < 0) return SteerNow.Nobody; ref readonly var c = ref _craft[k]; var d = _steerCraftWay; var e = _steerCraftEye; return new SteerNow(-1, true, "", Rounds: c.Rounds, HullYaw: c.Yaw, TurretYaw: MathF.Atan2(d.X, d.Z), TurretPitch: MathF.Asin(Math.Clamp(d.Y, -1, 1)), Speed: c.Speed,
            Settled: true, Reach: Cv.Reach, LandX: _steerCraftLand.X, LandZ: _steerCraftLand.Z, OnBearing: !ReferenceEquals(_steerCraftWord, HandTurning), Word: _steerCraftWord, Rockets: c.Rockets, Mode: 4, EyeX: e.X, EyeY: e.Y, EyeZ: e.Z, Craft: _steerCraft);
    }
}
