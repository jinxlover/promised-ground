using System.Numerics;
using Dirtside.Audio;
using Dirtside.Live;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// The battle's sound, from what happened in each tick, and the soundtrack. The hearing (<see cref="Hearing"/>) turns the tick's happenings,
/// the bodies and the buildings into sounds; the mixer plays each when its sound arrives, duller with distance, and lets the quietest give way.
/// </summary>
public sealed class PlaySound : IDisposable
{
    private readonly LiveAudio _audio;
    private readonly Hearing _hearing;
    private double _wasTime; private float _rate; private int _epoch;
    public long Heard => _hearing.Heard;
    public LiveAudio Audio => _audio;
    public Hearing Hearing => _hearing;

    public PlaySound(SoundBank bank, OrbitCamera camera, float aspect, float volume, bool silent)
    {
        var d = AudioData.Current;
        var wind = new List<Cue>(); for (var side = 0; side < 2; side++) wind.Add(new Cue(d.Sound("wind"), 0, Vector3.Zero, side, "wind") { Positional = false, Pan = side == 0 ? -0.7f : 0.7f, Persistent = true, FadeIn = 1.5f });
        var ears = Listener.From(camera, aspect);
        _audio = LiveAudio.Start(bank, wind, ears, 0, silent, volume, muted: false, live: true, music: new MusicPlayer(d.Music) { Changed = song => GameLog.Say(Area.Sound, song) }); // v0.1.2 (app; issue 17): song changes in the log
        _hearing = new Hearing(new LiveOut(_audio), bank) { Ears = ears };
    }

    public float Volume { set => _audio.Volume = value; }

    /// <summary>The soundtrack, once a frame: <paramref name="fighting"/> is the war's "not quiet" (outside a war: shots or blasts in the last few seconds,
    /// <see cref="FoughtLately"/>), <paramref name="menu"/> the main menu (calm songs, quieter), <paramref name="volume"/> the Music slider.</summary>
    public void Music(bool fighting, bool menu, float volume) => _audio.Music(fighting, menu, volume);

    /// <summary>A shot or a blast was heard in the last few seconds of battle time (data/audio.json music.fightingWithin). A clock that went back (a new battle) forgets the old one's fighting.</summary>
    public bool FoughtLately(double now) => _hearing.FoughtLately(now);

    /// <summary>Right after a tick, with its happenings.</summary>
    public void Tick(LiveContext c) => _hearing.Tick(c.Sim, c.TickTime);

    /// <summary>Once a frame: the clock as the battle really runs (a PC that can't keep up plays slower, the sound with it), where the ears are, and the interface's clicks and order answers.</summary>
    public void Frame(double time, float dt, bool stands, OrbitCamera camera, float aspect, double originX = 0, double originZ = 0)
    {
        var ears = Listener.From(camera, aspect); ears = ears with { Position = ears.Position + new Vector3((float)originX, 0, (float)originZ) }; _hearing.Ears = ears;
        var now = dt > 0 ? (float)((time - _wasTime) / dt) : 0; if (time < _wasTime || time > _wasTime + 2) { _epoch++; now = _rate; } _wasTime = time; _rate = stands ? 0 : _rate <= 0 ? now : _rate + (Math.Clamp(now, 0, 6) - _rate) * Math.Clamp(dt * 4, 0, 1); _audio.Update((float)time, _rate, _epoch, ears);
        _hearing.Frame(time);
    }

    public void Dispose() => _audio.Dispose();
}

/// <summary>
/// What the ears make of each tick. Every group in data/audio.json "sounds" is hooked here:
/// <list type="bullet">
/// <item>Happenings: shots by calibre and weapon (rifle, machine gun, launcher and rocket, mortar, howitzer, glue spray, flame), smoke shells and the bugs' gas, blasts by size
/// (glue splash, fuel burst, a rocket's end), hits and torn parts (ours or theirs), deaths (ours plain; theirs quiet, a mass take for many),
/// built (ours clank, theirs soil), wrecked, fire (a loop for as long as it burns), horn, research, unloading and moulting, thrown bodies
/// landing, the fence's thumps, the ground heaving over a tunnel, tank rounds.</item>
/// <item>Build 5 (sound-final): the Sower's ripple, each rocket off the rack (sowerRipple) and its rising howl in flight (sowerHowl), or, heard from beyond
/// hooks.sowerFarFrom, the whole ripple as one far take (sowerFar); the Plough's work loop while it scoops, rising with the lift (ploughWork), its bite
/// (ploughBite) and its dump (ploughDump); a moving tunnel heave rumbles (heaveRumble) only where somebody of ours watches; a bug building growing
/// where we watch swells wetly (bugGrow). Sounds whose new takes still wait for the owner's yes (data/audio.json "waiting") are wired but play nothing.</item>
/// <item>Bodies, in one pass: the swarm and its chitter and links (<see cref="PlayBugSound"/>), engines of the nearest vehicles by speed,
/// the shovels of the nearest diggers.</item>
/// <item>v0.3.1 (v031-audio; plans 04, 06, 07; contract 5.4), from acts and happenings only: a Medbug's spit (Salve) and its claws as it climbs on (Board);
/// a big bug's charge: the rumble as it braces (the chitter round it stops), its footfalls by its real pace, the bodies it strikes, its skid; a big bug
/// mauling a man: each bite that tears (PartOff on a man it holds) and its shakes; the Blade bug's slash and rip, the Biter's snip, a rifle snapped;
/// a truck going over (Tip past a right angle or a half turn) and scraping as it slides; kill_tear on a part a bug tears off, kill_crunch on a kill
/// move's kill beat; tunnel_burrow when a Tunnel bug goes under or comes up. At gore Off the tearing sounds play hit_body. Every bug sound rests
/// (data/audio.json "cooldown", "takeCooldown"; the mixer refuses the rest). New sounds still "waiting" for the owner's yes play nothing, or what
/// played before them.</item>
/// <item>Shells in flight (<see cref="BattleSim.CopyShells"/>): the incoming sound before they land. Rockets: a flight loop from ignition to end.</item>
/// <item>The war's buildings: furnaces hum while they work.</item>
/// <item>Far fighting: the distant battle bed. The interface: a click per press, an answer per order (read from the battle's recording).</item>
/// </list>
/// Only the loudest few of each kind per tick are passed on (data/audio.json "hooks"). Its cues and lists are its own, filled again each tick:
/// nothing is allocated per tick.
/// </summary>
public sealed class Hearing
{
    private const float Dt = 1f / ISimView.TicksPerSecond;
    private enum Need : byte { None, Hit, Death }
    private sealed class Slot { public readonly Cue Cue = new(AudioData.Current.Sound("rifle"), 0, Vector3.Zero, 0, "battle"); public float Loud; public bool Used; public int Body; public Need Need;
        /// <summary>v0.3.1: the happening it came from (its kind, Other and What), so the bodies decide which of the new sounds it is.</summary>
        public HappeningKind Kind; public int Other; public ushort What; }

    private readonly ISoundOut _out; private readonly SoundBank _bank; private readonly HookData _k; private readonly DuckData _duck; private readonly SwarmData _swarmData;
    private readonly Slot[] _shots, _blasts, _hits, _debris, _deaths, _misc;
    private readonly Cue[] _send;
    private readonly SoundDef _rifle, _gun, _launcher, _rocketLaunch, _rocketFlight, _howitzer, _mortar, _blast155, _blast81, _grenade, _hitBody, _hitBug, _debrisAfter,
        _shellFlight, _humanDeath, _bugDeath, _bugMass, _glueSpray, _glueSplash, _fuelBurst, _fire, _builtOurs, _builtTheirs, _wrecked, _horn, _research,
        _heave, _dig, _cannon, _bodyThud, _truck, _plough, _tankEngine, _furnace, _uiClick, _uiOrder, _distant, _smoke, _gas,
        _sowerRipple, _sowerHowl, _sowerFar, _ploughWork, _ploughBite, _ploughDump, _heaveRumble, _bugGrow, _killMark;
    /// <summary>v0.1.2 (lasers W2, B16 4.1): each laser's shot by weapon (rifle, machine gun, marksman's, short gun, pistol), a bolt striking flesh, iron and the ground, a spent cartridge
    /// out and a new one in. Their takes wait for the owner's yes on the sound board (audio.json "waiting"): until then a laser shot plays today's rifle or machine gun, the rest nothing.</summary>
    private readonly SoundDef[] _lasers; private readonly SoundDef _boltFlesh, _boltIron, _boltGround, _cartridgeOut;
    private readonly PlayBugSound _bugs;
    /// <summary>v0.3.1 (v031-audio): the new sounds, each null while it waits for the owner's yes (data/audio.json "waiting"); kill_tear, kill_crunch and tunnel_burrow
    /// (made in v0.1.2, never played until now) are wired too.</summary>
    private readonly SoundDef? _chrismSpit, _chrismSkitter, _chargeRumble, _chargeRun, _chargeHit, _skid, _maulBite, _maulShake, _bladeSlash, _bladeRip, _biterSnip, _rifleSnap,
        _vehicleTip, _vehicleScrape, _killTear, _killCrunch, _tunnelBurrow;
    private readonly LoopSet? _scrapeLoops;
    private readonly LoopSet _engines, _machines, _fires, _far, _rocketLoops, _ploughLoops, _heaveLoops;
    private int _seed;
    /// <summary>The last time (battle seconds) a shot or a blast was heard: the soundtrack's "fighting" outside a war.</summary>
    private double _foughtAt = double.NegativeInfinity;
    public long Heard { get; private set; }
    public Listener Ears { get; set; }
    public PlayBugSound Bugs => _bugs;
    /// <summary>Loops kept now (checks).</summary>
    public int Loops => _bugs.Loops + (_scrapeLoops?.Count ?? 0) + _engines.Count + _machines.Count + _fires.Count + _far.Count + _rocketLoops.Count + _ploughLoops.Count + _heaveLoops.Count;

    // Bodies whose side decides the sound (hits, torn parts, deaths): ids wanted this tick and what was found.
    private readonly int[] _wantId; private readonly Side[] _wantSide; private int _wantN;
    // Per kind of body or place, worked out when the kinds change.
    private int _kindsSeen = -1; private SoundDef?[] _kindEngine = new SoundDef?[64]; private bool[] _kindBeadle = new bool[64], _kindLink = new bool[64];
    /// <summary>v0.3.1: per kind of body, what it is to the new sounds (<see cref="Who"/>).</summary>
    private Who[] _kindWho = new Who[64];
    private enum Who : byte { Other, Bug, Big, Blade, Biter, Medbug }
    /// <summary>v0.3.1: the big bugs that charge and maul (data/battle/kills.json charge.by), and the kill moves (kills.json moves, the rules' Move - 1).</summary>
    private static readonly string[] BigBugs = Dirtside.Sim.Battle.BattleData.Load().Kills.Charge?.By?.Select(c => c.Name).ToArray() ?? ["bug_bier", "bug_shoveller", "bug_guard"];
    private static Dirtside.Sim.Battle.BattleData.KillMove[] Moves => Crowd.KillClips.Moves;
    // v0.3.1: what the bodies say about the hits, torn parts and deaths of this tick (their bodies, the bugs that struck them, the bugs that hold them).
    private readonly Act[] _wantAct; private readonly ushort[] _wantKind; private readonly byte[] _wantMove; private readonly int[] _wantKiller; private readonly bool[] _wantAlive;
    private readonly ushort[] _strikerKind; private readonly float[] _strikerD;
    // v0.3.1: the bugs holding a man in a maul move (this tick and the last), and the vehicles tipping (Id, last tip).
    private int[] _maulNow = new int[32], _maulWas = new int[32]; private int _maulNowN, _maulWasN;
    private readonly int[] _tipId = new int[32]; private readonly float[] _tipWas = new float[32]; private readonly bool[] _tipSeen = new bool[32];
    private readonly int[] _scrIdx; private readonly float[] _scrD; private int _scrN;
    // Nearest vehicles and diggers this tick.
    private readonly int[] _engIdx, _digIdx; private readonly float[] _engD, _digD; private int _engN, _digN;
    // Fires burning: where and until when (battle seconds).
    private readonly double[] _fireX = new double[64], _fireZ = new double[64], _fireUntil = new double[64]; private int _fireNext;
    private readonly int[] _fireIdx; private readonly float[] _fireD; private int _fireN;
    // Rockets in flight (a launcher's, or a Sower's howling).
    private const int RocketSlots = 48;
    private readonly Vector3[] _rocketAt = new Vector3[RocketSlots], _rocketDir = new Vector3[RocketSlots]; private readonly double[] _rocketT0 = new double[RocketSlots]; private readonly bool[] _rocketOn = new bool[RocketSlots], _rocketSower = new bool[RocketSlots];
    // Sowers heard far off: when each last played its far take (one a ripple).
    private readonly int[] _sowerId = new int[8]; private readonly double[] _sowerAt = new double[8];
    // Ploughs at work: which, where, until when the work loop lasts, the last bite and dump (battle seconds).
    private readonly int[] _plId = new int[16]; private readonly Vector3[] _plAt = new Vector3[16]; private readonly double[] _plUntil = new double[16], _plBite = new double[16], _plDump = new double[16];
    private readonly int[] _plIdx; private readonly float[] _plD; private int _plN;
    // Moving tunnel heaves, where we watch: where and until when they rumble.
    private readonly double[] _hvX = new double[16], _hvZ = new double[16], _hvUntil = new double[16];
    private readonly int[] _hvIdx; private readonly float[] _hvD; private int _hvN;
    // Shells, buildings, yards: buffers of their own.
    private readonly ShellView[] _shellsNow = new ShellView[512];
    private readonly BuildingNow[] _buildings = new BuildingNow[2048];
    private readonly float[] _machD; private readonly Vector3[] _machAt; private readonly SoundDef?[] _machDef; private readonly long[] _machKey; private int _machN;
    private double _farHeat, _lastTick = double.NegativeInfinity; private long _tick;
    // The interface.
    private long _clicksSeen = -1, _killsSeen = -1; private BattleTape? _tape; private int _eventsSeen; private double _orderAt = double.NegativeInfinity;
    // Many deaths together: one mass take.
    private double _massFrom = double.NegativeInfinity, _massPlayed = double.NegativeInfinity; private int _massCount;

    private static Slot[] Make(int n) { var s = new Slot[n]; for (var i = 0; i < n; i++) s[i] = new Slot(); return s; }

    public Hearing(ISoundOut output, SoundBank bank)
    {
        var d = AudioData.Current; _out = output; _bank = bank; _k = d.Hooks; _duck = d.Duck; _swarmData = d.Swarm;
        _shots = Make(_k.Shots); _blasts = Make(_k.Blasts); _hits = Make(_k.Hits); _debris = Make(_k.Blasts); _deaths = Make(Math.Max(1, _swarmData.DeathsPerTick) * 2); _misc = Make(12);
        _send = new Cue[_shots.Length + _blasts.Length * 2 + _hits.Length + _deaths.Length + _misc.Length];
        _wantId = new int[(_hits.Length + _deaths.Length) * 3]; _wantSide = new Side[_wantId.Length]; // v0.3.1: room for the bugs that struck them and the bugs that hold them
        _wantAct = new Act[_wantId.Length]; _wantKind = new ushort[_wantId.Length]; _wantMove = new byte[_wantId.Length]; _wantKiller = new int[_wantId.Length]; _wantAlive = new bool[_wantId.Length];
        _strikerKind = new ushort[_hits.Length]; _strikerD = new float[_hits.Length];
        SoundDef S(string n) => d.Sound(n);
        (_rifle, _gun, _launcher, _rocketLaunch, _rocketFlight, _howitzer, _mortar) = (S("rifle"), S("machine_gun"), S("launcher"), S("rocket_launch"), S("rocket_flight"), S("howitzer_fire"), S("mortar_fire"));
        (_blast155, _blast81, _grenade, _hitBody, _hitBug, _debrisAfter, _shellFlight) = (S("blast_155"), S("blast_81"), S("blast_grenade"), S("hit_body"), S("hit_bug"), S("debris_after"), S("shell_flight"));
        (_humanDeath, _bugDeath, _bugMass, _glueSpray, _glueSplash, _fuelBurst, _fire) = (S("human_death"), S("bug_death"), S("bug_death_mass"), S("glue_spray"), S("glue_splash"), S("fuel_burst"), S("fire_loop"));
        (_builtOurs, _builtTheirs, _wrecked, _horn, _research, _heave) = (S("built_ours"), S("built_theirs"), S("wrecked"), S("horn"), S("research"), S("heave"));
        (_dig, _cannon, _bodyThud, _truck, _plough, _tankEngine) = (S("dig"), S("tank_cannon"), S("body_thud"), S("truck"), S("plough"), S("tank_engine"));
        _lasers = [S("laser_rifle"), S("laser_gun"), S("laser_marksman"), S("laser_short"), S("laser_pistol")]; (_boltFlesh, _boltIron, _boltGround, _cartridgeOut) = (S("bolt_hit_flesh"), S("bolt_hit_iron"), S("bolt_hit_ground"), S("cartridge_out"));
        (_furnace, _uiClick, _uiOrder, _distant) = (S("furnace"), S("ui_click"), S("ui_order"), S("distant_battle"));
        (_smoke, _gas, _killMark) = (S("smoke_burst"), S("bug_gas"), S("kill_mark"));
        (_sowerRipple, _sowerHowl, _sowerFar, _ploughWork, _ploughBite, _ploughDump, _heaveRumble, _bugGrow) = (S("sowerRipple"), S("sowerHowl"), S("sowerFar"), S("ploughWork"), S("ploughBite"), S("ploughDump"), S("heaveRumble"), S("bugGrow"));
        Array.Fill(_sowerId, -1); Array.Fill(_plId, -1); Array.Fill(_sowerAt, double.NegativeInfinity);
        SoundDef? L(string n) => d.Waiting.Contains(n) ? null : d.Sound(n); // v0.3.1: a sound still waiting for the owner's yes is null (plays nothing)
        (_chrismSpit, _chrismSkitter, _chargeRumble, _chargeRun, _chargeHit, _skid) = (L("chrism_spit"), L("chrism_skitter"), L("charge_rumble"), L("charge_run"), L("charge_hit"), L("skid"));
        (_maulBite, _maulShake, _bladeSlash, _bladeRip, _biterSnip, _rifleSnap) = (L("maul_bite"), L("maul_shake"), L("blade_slash"), L("blade_rip"), L("biter_snip"), L("rifle_snap"));
        (_vehicleTip, _vehicleScrape, _killTear, _killCrunch, _tunnelBurrow) = (L("vehicle_tip"), L("vehicle_scrape"), L("kill_tear"), L("kill_crunch"), L("tunnel_burrow"));
        Array.Fill(_tipId, -1);
        _scrIdx = new int[Math.Max(1, _k.Scrapes)]; _scrD = new float[_scrIdx.Length];
        if (_vehicleScrape is not null) _scrapeLoops = new LoopSet(_scrIdx.Length, _vehicleScrape);
        _bugs = new PlayBugSound(output);
        _engines = new LoopSet(Math.Max(1, _k.Engines), _truck); _machines = new LoopSet(Math.Max(1, _k.Machines), _furnace); _fires = new LoopSet(Math.Max(1, _k.Fires), _fire);
        _far = new LoopSet(1, _distant); _rocketLoops = new LoopSet(_rocketOn.Length, _rocketFlight);
        _ploughLoops = new LoopSet(Math.Max(1, _k.Ploughs), _ploughWork); _plIdx = new int[Math.Max(1, _k.Ploughs)]; _plD = new float[_plIdx.Length];
        _heaveLoops = new LoopSet(Math.Max(1, _k.Heaves), _heaveRumble); _hvIdx = new int[Math.Max(1, _k.Heaves)]; _hvD = new float[_hvIdx.Length];
        _engIdx = new int[Math.Max(1, _k.Engines)]; _engD = new float[_engIdx.Length]; _digIdx = new int[Math.Max(1, _k.Diggers)]; _digD = new float[_digIdx.Length];
        _fireIdx = new int[Math.Max(1, _k.Fires)]; _fireD = new float[_fireIdx.Length];
        _machD = new float[Math.Max(1, _k.Machines)]; _machAt = new Vector3[_machD.Length]; _machDef = new SoundDef?[_machD.Length]; _machKey = new long[_machD.Length];
    }

    /// <summary>A shot or a blast was heard in the last few seconds of battle time. A clock that went back (a new battle) forgets the old one's fighting.</summary>
    public bool FoughtLately(double now) { var d = now - _foughtAt; if (d < 0) { _foughtAt = double.NegativeInfinity; return false; } return d < AudioData.Current.Music.FightingWithin; }

    /// <summary>Once a frame: a click for each new press in any panel, an answer for each order the battle took (its recording), at most one per hooks.orderEvery seconds.</summary>
    public void Frame(double now)
    {
        var clicks = Ui.Clicks; if (_clicksSeen >= 0 && clicks != _clicksSeen) _out.Ui(_uiClick); _clicksSeen = clicks;
        var kills = DirectHud.Kills; if (_killsSeen >= 0 && kills != _killsSeen) _out.Ui(_killMark); _killsSeen = kills; // Build 5 (fp W1): the kill mark's sound
        var tape = BattleTape.Current; if (!ReferenceEquals(tape, _tape)) { _tape = tape; _eventsSeen = tape?.Events.Count ?? 0; return; }
        if (tape is null) return; var events = tape.Events; var ordered = false;
        for (; _eventsSeen < events.Count; _eventsSeen++) if (events[_eventsSeen].What == "order") ordered = true;
        if (ordered && (now - _orderAt >= _k.OrderEvery || now < _orderAt)) { _out.Ui(_uiOrder); _orderAt = now; }
    }

    /// <summary>Right after a tick, with its happenings. <paramref name="tickTime"/>: when the tick began (battle seconds).</summary>
    public void Tick(ISimView sim, double tickTime)
    {
        if (tickTime < _lastTick - 1) StopAll(); // a new battle: the old one's loops fade
        _tick++; _lastTick = tickTime; _beganWithin = sim is Net.RemoteWar guest ? guest.FreshSeconds : Dt; // v0.3.1: a guest's acts begin a frame at a time
        Clear(_shots); Clear(_blasts); Clear(_hits); Clear(_deaths); Clear(_misc); _wantN = 0;
        var war = sim as IWar; var atWar = war is { AtWar: true }; var kinds = sim.Kinds; Kinds(kinds);
        bool horn = false, research = false; var farNow = 0; var anyDeath = false;
        float earsX = Ears.Position.X, earsZ = Ears.Position.Z, farFrom2 = _k.DistantFrom * _k.DistantFrom;
        foreach (ref readonly var h in sim.Happenings)
        {
            if (atWar && war!.Hides(h)) continue; // Build 5 (item 14, fog): nothing of a bug where nobody of ours watches is heard
            if (h.Kind == HappeningKind.Heave && h.What == ushort.MaxValue) continue; // Build 5 (item 36): earth thrown up as each bug climbs out of a hole: the opening's heave and the bugs are heard, not each clod
            switch (h.Kind)
            {
                case HappeningKind.Shot:
                    _foughtAt = tickTime; if (Far2(h, earsX, earsZ) > farFrom2) farNow++;
                    if (h.What == 5) Offer(_misc, sim, tickTime, h, _glueSpray); // a bug's glue
                    else if (h.What == 6) Offer(_misc, sim, tickTime, h, _fuelBurst, -6); // the flamer
                    else if (h.What == 2) { Offer(_shots, sim, tickTime, h, _rocketLaunch); Rocket(sim, tickTime, h, false); }
                    else if (h.What == SalvoShot) Sower(sim, tickTime, h, earsX, earsZ); // the Sower's rocket off its rack
                    else if (Effects.EffectsPart.Laser(h)) Offer(_shots, sim, tickTime, h, LaserShot(h)); // v0.1.2 (lasers W2): by weapon, not by calibre
                    else if (h.Size is >= 5 and < 10) Offer(_shots, sim, tickTime, h, _rifle);
                    else if (h.Size is >= 10 and < 25) Offer(_shots, sim, tickTime, h, _gun);
                    else if (h.Size is > 85 and < 100) { Offer(_shots, sim, tickTime, h, _launcher); Rocket(sim, tickTime, h, false); }
                    else if (h.Size >= 120) Offer(_blasts, sim, tickTime, h, _howitzer);
                    else if (h.Size is >= 75 and <= 85) Offer(_shots, sim, tickTime, h, _mortar);
                    break;
                case HappeningKind.Blast:
                {
                    _foughtAt = tickTime; if (Far2(h, earsX, earsZ) > farFrom2) farNow++;
                    var name = h.What < BattleSim.Munitions.Length ? BattleSim.Munitions[h.What] : "";
                    if (name == "resin") { Offer(_misc, sim, tickTime, h, _glueSplash); break; }
                    if (name == "fuel_fire") { Offer(_misc, sim, tickTime, h, _fuelBurst); break; }
                    if (name == "rpg_pg7") RocketEnds(h, tickTime, false); else if (h.What == SalvoRocket) RocketEnds(h, tickTime, true);
                    Offer(_blasts, sim, tickTime, h, h.Size > 3 ? _blast155 : h.Size > 0.7f ? _blast81 : _grenade, ducks: h.Size >= _duck.TriggerKg);
                    break;
                }
                case HappeningKind.Cannon: _foughtAt = tickTime; Offer(_blasts, sim, tickTime, h, _cannon, ducks: true); break;
                case HappeningKind.Hit: Offer(_hits, sim, tickTime, h, _hitBody, need: Need.Hit); break;
                case HappeningKind.Bolt: BoltStruck(sim, tickTime, h); break; // v0.1.2 (lasers W2): the sizzle, ping or hiss where a bolt strikes (silent until the board's yes)
                case HappeningKind.PartOff: Offer(_hits, sim, tickTime, h, _hitBody, 3, need: Need.Hit); break;
                case HappeningKind.Death: anyDeath = true; Offer(_deaths, sim, tickTime, h, _humanDeath, need: Need.Death); break;
                case HappeningKind.Built: Offer(_misc, sim, tickTime, h, SideOf(war, atWar, kinds, h.What) == Side.Bugs ? _builtTheirs : _builtOurs); break;
                case HappeningKind.Wrecked: Offer(_misc, sim, tickTime, h, _wrecked); break;
                case HappeningKind.Fire: AddFire(h, tickTime); break;
                case HappeningKind.Spray: Offer(_misc, sim, tickTime, h, _glueSplash); break;
                case HappeningKind.Smoke: Offer(_misc, sim, tickTime, h, _smoke); break; // a smoke shell bursts
                case HappeningKind.Gas: Offer(_misc, sim, tickTime, h, _gas); break; // the bugs' gas: low and patient
                case HappeningKind.Unloaded: Offer(_misc, sim, tickTime, h, _builtTheirs, -6); break;
                case HappeningKind.Moulted: Offer(_misc, sim, tickTime, h, _builtTheirs, -3); break;
                case HappeningKind.Thrown: Offer(_misc, sim, tickTime, h, _bodyThud, 6 * (Math.Clamp(h.Size, 0, 1) - 1)); break;
                case HappeningKind.Heave:
                    if (h.From.Y == 0 && (h.From.X != 0 || h.From.Z != 0)) AddHeave(h, tickTime); // a heave on the move over a tunnel (only where watched: the rules give it only there, and the gate above)
                    else Offer(_misc, sim, tickTime, h, _heave, h.From.Y > 0 ? 4 : 0); // the head waiting under the hole, and the hole breaking open
                    break;
                case HappeningKind.Plough: PloughDid(sim, tickTime, h); break;
                case HappeningKind.Salve: if (_chrismSpit is not null) Offer(_misc, sim, tickTime, h, _chrismSpit); break; // v0.3.1 (plan 06 A.7): a Medbug's gob, on a patient or the ground
                case HappeningKind.Burrowed: if (_tunnelBurrow is not null) Offer(_misc, sim, tickTime, h, _tunnelBurrow); break; // v0.3.1 (plan 04): the Tunnel bug going under or coming up
                case HappeningKind.Horn: horn = true; break;
                case HappeningKind.Research: research = true; break;
            }
        }
        if (horn) _out.Ui(_horn);
        if (research) _out.Ui(_research);
        Bodies(sim, tickTime);
        Sides(sim, tickTime, anyDeath);
        Shells(sim, tickTime);
        Digging(sim, tickTime);
        Ploughs(sim, tickTime);
        Heaves(sim, tickTime, war, atWar);
        if (_tick % 10 == 0) { Fires(sim, tickTime); if (atWar) Machines(war!, sim); else _machines.StopAll(_out); }
        Rockets(tickTime);
        Distant(farNow);
        Send();
    }

    // ---- happenings

    /// <summary>v0.1.2 (lasers W2): whether a sound's new takes still wait for the owner's yes.</summary>
    private static bool Waits(SoundDef d) => AudioData.Current.Waiting.Contains(d.Name);

    /// <summary>A laser's shot: its own sound by weapon once the owner says yes to it; until then today's rifle (rifle, marksman's, short gun, pistol) or machine gun.</summary>
    private SoundDef LaserShot(in Happening h)
    {
        var w = Effects.FxBolts.WeaponOf(h.What); var own = _lasers[w]; return !Waits(own) ? own : w == Effects.FxBolts.Gun ? _gun : _rifle;
    }

    /// <summary>A bolt struck flesh or iron (landed on a body), or flew on to the ground (heard when it gets there). Nothing while the takes wait.</summary>
    private void BoltStruck(ISimView sim, double tickTime, in Happening h)
    {
        if ((h.What & BattleSim.BoltLanded) != 0) { if (!Waits(_boltFlesh)) Offer(_hits, sim, tickTime, h, BodyIron(sim, h.Body) ? _boltIron : _boltFlesh, -3); return; }
        if (h.Other >= 0 || Waits(_boltGround) || h.From.LengthSquared() < 1e-4f) return; var way = System.Numerics.Vector3.Normalize(h.From); var end = MathF.Max(0.5f, h.Size);
        var speed = sim is IChanging { Data: var d } ? (Effects.FxBolts.WeaponOf(h.What) switch { Effects.FxBolts.Gun => d.Gun.Bolt, Effects.FxBolts.Marksman => d.Marksman.Bolt, Effects.FxBolts.Shortgun => d.Shortgun.Bolt, _ => d.Rifle.Bolt })?.Speed ?? 220 : 220;
        Offer(_misc, sim, tickTime, h with { X = h.X + way.X * end, Z = h.Z + way.Z * end, Lift = 0.1f, At = h.At + end / MathF.Max(1, speed) * ISimView.TicksPerSecond }, _boltGround, -4);
    }

    /// <summary>Whether the body a bolt struck wears iron (a bug's iron, copper or heavy shell): the ping, not the sizzle.</summary>
    private static bool BodyIron(ISimView sim, int id)
    {
        foreach (ref readonly var b in sim.Bodies) if (b.Id == id) { var k = sim.Kinds[b.Kind]; return b.Side == Side.Bugs && b.Look < k.Looks.Count && k.Looks[b.Look] is "iron" or "copper" or "heavy"; }
        return false;
    }

    /// <summary>A laser man pulls his cartridge to reload (his reload starting): the empty's clack. Nothing while the takes wait.</summary>
    private void Reloads(ISimView sim, double tickTime, in BodyView b)
    {
        if (b.Act != Act.Reload || b.ActTime > 1f / ISimView.TicksPerSecond || b.Side != Side.Humans || Waits(_cartridgeOut)) return;
        Offer(_misc, sim, tickTime, new Happening(HappeningKind.Shot, 0.5f, b.Id, -1, 0, b.X, b.Z, 1.1f, default, 0), _cartridgeOut);
    }

    private static float Far2(in Happening h, float x, float z) { var dx = (float)h.X - x; var dz = (float)h.Z - z; return dx * dx + dz * dz; }

    private static void Clear(Slot[] slots) { foreach (var s in slots) { s.Used = false; s.Loud = 0; s.Need = Need.None; s.Body = -1; s.Other = -1; } }

    private void Offer(Slot[] best, ISimView sim, double tickTime, in Happening h, SoundDef def, float extraDb = 0, bool ducks = false, Need need = Need.None)
    {
        var at = new Vector3((float)h.X, sim.Ground(h.X, h.Z) + MathF.Max(h.Lift, 0.5f), (float)h.Z); /* map metres: the picture's origin moves */
        if (OfferAt(best, at, (float)tickTime + h.At / ISimView.TicksPerSecond, h.Body, def, extraDb, ducks, need) is { } s) { s.Kind = h.Kind; s.Other = h.Other; s.What = h.What; }
    }

    /// <summary>v0.3.1: a sound at a place and time (a body's act, not a happening): the slot it took, or null when it isn't among the loudest few.</summary>
    private Slot? OfferAt(Slot[] best, Vector3 at, float time, int body, SoundDef def, float extraDb = 0, bool ducks = false, Need need = Need.None)
    {
        var distance = Vector3.Distance(at, Ears.Position); var loud = Spatial.Gain(def, extraDb, distance, Ears.Zoom); if (loud < 0.0008f) return null;
        var k = 0; for (var i = 1; i < best.Length; i++) if (best[i].Loud < best[k].Loud) k = i; if (best[k].Used && best[k].Loud >= loud) return null;
        var s = best[k]; s.Used = true; s.Loud = loud; s.Need = need; s.Body = body; s.Kind = HappeningKind.Shot; s.Other = -1; s.What = 0; var cue = s.Cue;
        cue.Def = def; cue.Time = time; cue.Position = at; cue.Seed = _seed++ & 0xFFFFFF; cue.Label = "battle"; cue.GainDb = extraDb; cue.Pitch = 1; cue.Ducks = ducks && distance <= _duck.Within;
        return s;
    }

    /// <summary>v0.3.1: a sound where a body stands (its act began this tick): <paramref name="lift"/> metres above the ground there.</summary>
    private void AtBody(Slot[] best, ISimView sim, double tickTime, in BodyView b, SoundDef def, float lift = 0.5f, float extraDb = 0) =>
        OfferAt(best, new Vector3((float)b.X, sim.Ground(b.X, b.Z) + lift, (float)b.Z), (float)tickTime, b.Id, def, extraDb);

    private static Side SideOf(IWar? war, bool atWar, IReadOnlyList<KindInfo> kinds, int what)
    {
        if (atWar && what < war!.BuildingKinds.Count) return war.BuildingKinds[what].Side;
        return what < kinds.Count ? kinds[what].Side : Side.Humans;
    }

    /// <summary>The side of each struck or dead body decides its sound: ours plain, theirs wet and quiet. Many deaths close together within a second: one mass take.</summary>
    private void Sides(ISimView sim, double tickTime, bool anyDeath)
    {
        for (var k = 0; k < _hits.Length; k++)
        {
            var s = _hits[k]; if (!s.Used) continue;
            var w = WantOf(s.Body);
            if ((w < 0 ? Side.Humans : _wantSide[w]) == Side.Bugs) { s.Cue.Def = _hitBug; continue; }
            if (s.Kind == HappeningKind.Hit) { if (_chargeHit is not null && WantOf(s.Other) is var o and >= 0 && _wantSide[o] == Side.Bugs && _wantAct[o] is (Act.Charge or Act.Skid) && Is(_wantKind[o], Who.Big)) { s.Cue.Def = _chargeHit; s.Cue.GainDb = 0; } continue; } // v0.3.1: a charging big bug strikes him
            if (s.Kind == HappeningKind.PartOff && w >= 0 && Torn(k, s, w) is { } torn) { s.Cue.Def = torn; s.Cue.GainDb = 0; }
        }
        if (!anyDeath) return;
        // v0.3.1 (plan 07): a kill move's kill beat (a man dies in a bug's move): the crunch, with his death.
        if (_killCrunch is not null)
            foreach (var s in _deaths)
                if (s.Used && WantOf(s.Body) is var w and >= 0 && _wantSide[w] == Side.Humans && BugMove(_wantMove[w]))
                    OfferAt(_misc, s.Cue.Position, s.Cue.Time, s.Body, Gore.GorePart.Level > 0 ? _killCrunch : _hitBody);
        Slot? loudestBug = null; var bugsSent = 0;
        foreach (var s in _deaths)
        {
            if (!s.Used || Found(s.Body) != Side.Bugs) continue;
            s.Cue.Def = _bugDeath; _bugs.Died(s.Cue.Position);
            if (loudestBug is null || s.Loud > loudestBug.Loud) loudestBug = s;
            if (++bugsSent > _swarmData.DeathsPerTick) s.Used = false; // bug deaths are quiet and few
        }
        if (loudestBug is null) return;
        if (tickTime - _massFrom > 1 || tickTime < _massFrom) { _massFrom = tickTime; _massCount = 0; }
        var at = loudestBug.Cue.Position; var within = _k.MassWithin * _k.MassWithin;
        foreach (ref readonly var h in sim.Happenings)
            if (h.Kind == HappeningKind.Death) { var dx = (float)h.X - at.X; var dz = (float)h.Z - at.Z; if (dx * dx + dz * dz <= within) _massCount++; }
        if (_massCount < _swarmData.MassDeathCount) return;
        foreach (var s in _deaths) if (s.Used && s != loudestBug && ReferenceEquals(s.Cue.Def, _bugDeath)) s.Used = false; // one take stands for them all
        if (tickTime - _massPlayed > 1 || tickTime < _massPlayed) { _massPlayed = tickTime; loudestBug.Cue.Def = _bugMass; loudestBug.Used = true; }
        else loudestBug.Used = false;
    }

    private Side Found(int body) { for (var i = 0; i < _wantN; i++) if (_wantId[i] == body) return _wantSide[i]; return Side.Humans; }

    /// <summary>v0.3.1: what a part torn off one of ours sounds like (contract 5.4), or null for today's hit_body. The weapon (part 0): the rifle snapping. Torn by a bug
    /// (the bug the happening names, the bug that holds him, or a Blade bug or Biter striking right beside him): a big bug's maul bite, a Blade bug's rip of a living man,
    /// else the kill tear. At gore Off the tearing sounds play hit_body. A sound still waiting plays the one before it.</summary>
    private SoundDef? Torn(int slot, Slot s, int w)
    {
        if (s.What == 0) return _rifleSnap;
        var by = ushort.MaxValue; var bug = false;
        if (WantOf(s.Other) is var o and >= 0 && _wantSide[o] == Side.Bugs) { bug = true; by = _wantKind[o]; }
        if (!bug && _wantKiller[w] >= 0 && WantOf(_wantKiller[w]) is var h and >= 0 && _wantSide[h] == Side.Bugs) { bug = true; by = _wantKind[h]; }
        if (!bug && _strikerKind[slot] != ushort.MaxValue) { bug = true; by = _strikerKind[slot]; }
        if (!bug) return null;
        if (Gore.GorePart.Level <= 0) return _hitBody;
        var mv = _wantMove[w];
        if (Maul(mv) && Is(by, Who.Big)) return _maulBite ?? _killTear;
        if (mv == 0 && _wantAlive[w] && Is(by, Who.Blade)) return _bladeRip ?? _killTear;
        return _killTear;
    }

    /// <summary>v0.3.1: the kill moves a big bug mauls with (kills.json victim "maul").</summary>
    private static readonly bool[] MaulMoves = [.. Moves.Select(m => m.Victim == "maul")];
    private static bool Maul(byte move) => move >= 1 && move <= MaulMoves.Length && MaulMoves[move - 1];
    /// <summary>v0.3.1: the kill moves a bug makes (a bug named; not the solo Burning move, kills.json victim "fire", which a man dying by fire is given).</summary>
    private static readonly bool[] BugMoves = [.. Moves.Select(m => m.Bug != "" && m.Victim != "fire")];
    private static bool BugMove(byte move) => move >= 1 && move <= BugMoves.Length && BugMoves[move - 1];
    private bool Is(ushort kind, Who who) => kind < _kindsSeen && _kindWho[kind] == who;

    /// <summary>v0.3.1: a body whose act and kind the sounds need this tick: its place in the list (added, as an unseen bug, when there is room), -1 for none.</summary>
    private int Want(int id)
    {
        if (id < 0) return -1; var w = WantOf(id); if (w >= 0) return w; if (_wantN >= _wantId.Length) return -1;
        w = _wantN++; _wantId[w] = id; _wantSide[w] = Side.Bugs; _wantAct[w] = Act.Idle; _wantKind[w] = ushort.MaxValue; _wantMove[w] = 0; _wantKiller[w] = -1; _wantAlive[w] = false; return w;
    }

    private int WantOf(int id) { if (id < 0) return -1; for (var i = 0; i < _wantN; i++) if (_wantId[i] == id) return i; return -1; }

    private void Fill(int w, in BodyView b) { _wantSide[w] = b.Side; _wantAct[w] = b.Act; _wantKind[w] = b.Kind; _wantMove[w] = b.Move; _wantKiller[w] = b.Killer; _wantAlive[w] = b.Health > 0 && b.Act != Act.Dead; }

    // ---- bodies

    private void Kinds(IReadOnlyList<KindInfo> kinds)
    {
        if (kinds.Count == _kindsSeen) return;
        _kindsSeen = kinds.Count;
        if (_kindEngine.Length < kinds.Count) { _kindEngine = new SoundDef?[kinds.Count * 2]; _kindBeadle = new bool[kinds.Count * 2]; _kindLink = new bool[kinds.Count * 2]; _kindWho = new Who[kinds.Count * 2]; }
        for (var i = 0; i < kinds.Count; i++)
        {
            var n = kinds[i].Name; var place = kinds[i].IsPlace;
            _kindEngine[i] = place ? null : n switch { "truck" or "gun_truck" => _truck, "plough" => _plough, "howitzer_tank" or "battle_tank" or "ox" or "gun_tank" => _tankEngine, _ => null };
            _kindBeadle[i] = !place && n == "bug_beadle";
            _kindLink[i] = place && n is "psy_tower" or "hive";
            _kindWho[i] = place || kinds[i].Side != Side.Bugs ? Who.Other : n == "bug_chrism" ? Who.Medbug : Array.IndexOf(BigBugs, n) >= 0 ? Who.Big : n == "bug_hurrier" ? Who.Blade : n == "bug_biter" ? Who.Biter : Who.Bug; // v0.3.1
        }
    }

    /// <summary>One pass over the bodies: the sides asked for, the bugs (swarm, chitter, links), the nearest vehicles and diggers.</summary>
    private void Bodies(ISimView sim, double tickTime)
    {
        foreach (var s in _hits) if (s.Used) { Want(s.Body); Want(s.Other); } // v0.3.1: and who struck or tore (Other)
        foreach (var s in _deaths) if (s.Used) Want(s.Body);
        Array.Fill(_strikerKind, ushort.MaxValue); Array.Fill(_strikerD, _k.StrikeNear);
        (_maulNow, _maulWas) = (_maulWas, _maulNow); _maulWasN = _maulNowN; _maulNowN = 0; _scrN = 0; Array.Clear(_tipSeen);
        // Bugs: a body not in the list is a bug our side doesn't see (BattleSim.OnlyKnown gives the picture only the bugs we see; ours are always there).
        var ears = Ears; _bugs.Begin(ears, sim.Ground(ears.Position.X, ears.Position.Z), tickTime);
        _engN = _digN = 0; float engMost = _k.EngineWithin, digMost = _k.DigWithin;
        var bodies = sim.Bodies;
        for (var i = 0; i < bodies.Length; i++)
        {
            ref readonly var b = ref bodies[i];
            for (var w = 0; w < _wantN; w++) if (_wantId[w] == b.Id) Fill(w, b);
            if (b.Side == Side.Humans && b.Killer >= 0 && Maul(b.Move) && _maulNowN < _maulNow.Length) _maulNow[_maulNowN++] = b.Killer; // v0.3.1: a big bug mauls him (alive or dead)
            if (b.Health <= 0 || b.Act == Act.Dead || b.Kind >= _kindsSeen) continue;
            Reloads(sim, tickTime, b); // v0.1.2 (lasers W2)
            if (b.Side == Side.Bugs)
            {
                _bugs.Bug(b);
                if (_kindBeadle[b.Kind]) _bugs.Link(b.Born != 0 ? b.Born : b.Id, new Vector3((float)b.X, sim.Ground(b.X, b.Z) + 1f, (float)b.Z)); // v0.3.1 (v031-regroup): keyed by Born, so a Psybug that joins another household keeps its link loop
                BugActs(sim, tickTime, b); // v0.3.1
                continue;
            }
            if (_kindEngine[b.Kind] is not null) Vehicle(sim, tickTime, b, i, ears); // v0.3.1: tipping over, scraping
            if (_kindEngine[b.Kind] is not null && b.Within < 0) { var d = Dist(b.X, b.Z, ears); if (d <= engMost) Keep(_engIdx, _engD, ref _engN, i, d); }
            if (ReferenceEquals(_kindEngine[b.Kind], _plough)) for (var p = 0; p < _plId.Length; p++) if (_plId[p] == b.Id) { _plAt[p] = new Vector3((float)b.X, sim.Ground(b.X, b.Z) + 2f, (float)b.Z); break; } // a working Plough's loop goes where it is
            if (b.Act == Act.Dig) { var d = Dist(b.X, b.Z, ears); if (d <= digMost) Keep(_digIdx, _digD, ref _digN, i, d); }
        }
        foreach (ref readonly var p in sim.Places)
            if (p.Kind < _kindsSeen && _kindLink[p.Kind] && p.Built >= 1 && p.Health > 0) _bugs.Link(-1L - p.Id, new Vector3((float)p.X, sim.Ground(p.X, p.Z) + 2f, (float)p.Z));
        // v0.3.1: the bugs that hold the men torn this tick (a second look, only when there are some not seen yet).
        var first = _wantN; for (var w = 0; w < first; w++) if (_wantKiller[w] >= 0) Want(_wantKiller[w]);
        if (_wantN > first) for (var i = 0; i < bodies.Length; i++) for (var w = first; w < _wantN; w++) if (_wantId[w] == bodies[i].Id) Fill(w, bodies[i]);
        for (var k = 0; k < _tipId.Length; k++) if (!_tipSeen[k]) _tipId[k] = -1; // gone, or no longer heard
        if (_scrapeLoops is { } scrapes)
        {
            scrapes.Begin();
            for (var n = 0; n < _scrN; n++)
            {
                ref readonly var b = ref bodies[_scrIdx[n]];
                scrapes.Want(_out, b.Id, _vehicleScrape!, new Vector3((float)b.X, sim.Ground(b.X, b.Z) + 0.4f, (float)b.Z), MathF.Max(_k.ScrapeLeastDb, 20f * MathF.Log10(MathF.Min(1f, Slide(b) / _k.ScrapeFull))), 1f, seed: b.Id);
            }
            scrapes.End(_out);
        }
        _bugs.End(sim, Dt);
        _engines.Begin();
        for (var n = 0; n < _engN; n++)
        {
            ref readonly var b = ref bodies[_engIdx[n]]; var def = _kindEngine[b.Kind]!;
            var speed = Math.Clamp(b.Velocity.Length() / _k.EngineTopSpeed, 0f, 1f);
            _engines.Want(_out, b.Id, def, new Vector3((float)b.X, sim.Ground(b.X, b.Z) + 1.2f, (float)b.Z), _k.EngineIdleDb * (1f - speed), MathF.Pow(2f, def.PitchBySpeed * speed / 12f), seed: b.Id);
        }
        _engines.End(_out);
    }

    private static float Dist(double x, double z, in Listener l) { var dx = (float)x - l.Position.X; var dz = (float)z - l.Position.Z; return MathF.Sqrt(dx * dx + dz * dz); }

    /// <summary>Keeps the nearest few (sorted by distance) in fixed arrays.</summary>
    private static void Keep(int[] idx, float[] dist, ref int count, int i, float d)
    {
        var n = count; if (n == idx.Length && d >= dist[n - 1]) return; if (n < idx.Length) count++; else n--;
        while (n > 0 && dist[n - 1] > d) { idx[n] = idx[n - 1]; dist[n] = dist[n - 1]; n--; }
        idx[n] = i; dist[n] = d;
    }

    // ---- v0.3.1 (v031-audio; contract 5.4): the new sounds from the bodies' acts

    /// <summary>The act began this tick (its time is still under one tick). An online guest's bodies come a frame of ticks at a time: there an act began in the frame just shown
    /// (its time under the frame's length, heard once, on the frame's last tick), and on the ticks part way nothing begins.</summary>
    private bool Began(in BodyView b) => b.ActTime < _beganWithin - Dt * 0.001f;
    private float _beganWithin = Dt;

    /// <summary>A living bug's act: the charge's brace (a rumble; the chitter round it stops), its footfalls, its skid; a Medbug climbing on; a big bug's shakes while it mauls;
    /// a Blade bug's slash and a Biter's snip as each blow begins. A bug striking or cocked beside a man who loses a part is the one that tore it.</summary>
    private void BugActs(ISimView sim, double tickTime, in BodyView b)
    {
        var who = _kindWho[b.Kind];
        switch (b.Act)
        {
            case Act.Brace:
                _bugs.Brace(b.X, b.Z);
                if (Began(b) && _chargeRumble is not null) AtBody(_misc, sim, tickTime, b, _chargeRumble, 0.3f);
                break;
            case Act.Charge:
                if (who != Who.Big || _chargeRun is null) break;
                var speed = b.Velocity.Length(); var stride = _k.ChargeStride;
                if (Began(b) || MathF.Floor(b.ActTime * speed / stride) != MathF.Floor(MathF.Max(0f, b.ActTime - Dt) * speed / stride)) AtBody(_misc, sim, tickTime, b, _chargeRun, 0.2f);
                break;
            case Act.Skid:
                if (Began(b) && _skid is not null) AtBody(_misc, sim, tickTime, b, _skid, 0.2f);
                break;
            case Act.Board:
                if (Began(b) && who == Who.Medbug && _chrismSkitter is not null) AtBody(_misc, sim, tickTime, b, _chrismSkitter, 0.6f);
                break;
            case Act.Strike:
                if (who == Who.Big && Mauls(b.Id))
                {
                    var every = _k.ShakeEvery;
                    if (_maulShake is not null && (Began(b) || MathF.Floor(b.ActTime / every) != MathF.Floor((b.ActTime - Dt) / every))) AtBody(_misc, sim, tickTime, b, _maulShake, 1f);
                }
                else if (Began(b) && who == Who.Blade && _bladeSlash is not null) AtBody(_misc, sim, tickTime, b, _bladeSlash, 0.8f);
                else if (Began(b) && who == Who.Biter && _biterSnip is not null) AtBody(_misc, sim, tickTime, b, _biterSnip, 0.4f);
                Striker(b);
                break;
            case Act.Ready:
                Striker(b);
                break;
        }
    }

    /// <summary>Whether a bug holds a man in a maul move (seen this tick, or the last while this tick's pass is under way).</summary>
    private bool Mauls(int id) => Array.IndexOf(_maulNow, id, 0, _maulNowN) >= 0 || Array.IndexOf(_maulWas, id, 0, _maulWasN) >= 0;

    /// <summary>A bug striking or cocked: the nearest such within hooks.strikeNear of a man who lost a part this tick (with no bug named) is the one that tore it.</summary>
    private void Striker(in BodyView b)
    {
        for (var k = 0; k < _hits.Length; k++)
        {
            var s = _hits[k]; if (!s.Used || s.Kind != HappeningKind.PartOff) continue;
            var dx = (float)b.X - s.Cue.Position.X; var dz = (float)b.Z - s.Cue.Position.Z; var d = MathF.Sqrt(dx * dx + dz * dz);
            if (d <= _strikerD[k]) { _strikerD[k] = d; _strikerKind[k] = b.Kind; }
        }
    }

    /// <summary>How fast a vehicle slides: across its facing (shoved sideways), or at all while it lies on its side or roof.</summary>
    private static float Slide(in BodyView b) =>
        MathF.Abs(b.Tip) > 1f ? b.Velocity.Length() : MathF.Abs(b.Velocity.X * MathF.Cos(b.Yaw) - b.Velocity.Y * MathF.Sin(b.Yaw));

    /// <summary>A vehicle going over (its tip passing a right angle: on its side; a half turn: on its roof) and the nearest few sliding (a scrape loop each).</summary>
    private void Vehicle(ISimView sim, double tickTime, in BodyView b, int i, in Listener ears)
    {
        var tip = MathF.Abs(b.Tip); var k = Array.IndexOf(_tipId, b.Id);
        if (k < 0 && tip >= _k.TipFrom) { k = Array.IndexOf(_tipId, -1); if (k >= 0) { _tipId[k] = b.Id; _tipWas[k] = 0; } }
        if (k >= 0)
        {
            var was = _tipWas[k]; _tipWas[k] = tip; _tipSeen[k] = true;
            const float OnSide = MathF.PI / 2; var onRoof = _k.TipRoof;
            if (_vehicleTip is not null && (was < OnSide && tip >= OnSide || was < onRoof && tip >= onRoof)) AtBody(_misc, sim, tickTime, b, _vehicleTip, 1f);
            if (tip < _k.TipFrom) _tipId[k] = -1;
        }
        if (_scrapeLoops is null || Slide(b) < _k.ScrapeSpeed) return;
        var d = Dist(b.X, b.Z, ears); if (d <= _k.ScrapeWithin) Keep(_scrIdx, _scrD, ref _scrN, i, d);
    }

    /// <summary>A shovel goes in once each hooks.digEvery seconds of a digger's dig (his own rhythm, from when he began).</summary>
    private void Digging(ISimView sim, double tickTime)
    {
        var bodies = sim.Bodies; var every = _k.DigEvery;
        for (var n = 0; n < _digN; n++)
        {
            ref readonly var b = ref bodies[_digIdx[n]];
            if (MathF.Floor(b.ActTime / every) == MathF.Floor((b.ActTime - Dt) / every)) continue;
            Offer(_misc, sim, tickTime, new Happening(HappeningKind.Ground, 0, b.Id, -1, 0, b.X, b.Z, 0.3f, default, 0), _dig);
        }
    }

    // ---- shells, rockets, fires, machines, far fighting

    /// <summary>v0.3: the same incoming sound in an online guest's war, from the rounds in the air its side sees (shells and mortar bombs; the seconds until each lands).</summary>
    private void OnlineShells(Net.RemoteWar sim, double tickTime)
    {
        var n = sim.CopyRounds(_roundsNow); var before = _shellFlight.Before; var now = sim.Tick / (float)ISimView.TicksPerSecond;
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _roundsNow[i]; var mortar = r.Kind is RoundKind.Bomb or RoundKind.BombSmoke; if (!mortar && r.Kind is not (RoundKind.Shell or RoundKind.ShellSmoke)) continue;
            var seconds = r.Lands - now; if (seconds > before || seconds <= before - Dt) continue;
            Offer(_misc, sim, tickTime, new Happening(HappeningKind.Shot, 0, -1, -1, 0, r.ToX, r.ToZ, 6f, default, 0), _shellFlight, mortar ? -4 : 0);
        }
    }
    private readonly RoundView[] _roundsNow = new RoundView[512];

    /// <summary>The incoming sound of shells and mortar bombs, starting shell_flight.before seconds before each lands, where it lands.</summary>
    private void Shells(ISimView sim, double tickTime)
    {
        if (sim is Net.RemoteWar online) { OnlineShells(online, tickTime); return; } // v0.3: the online guest hears the rounds its side sees
        if (sim is not BattleSim bs) return;
        var n = bs.CopyShells(_shellsNow); var before = _shellFlight.Before;
        for (var i = 0; i < n; i++)
        {
            ref readonly var s = ref _shellsNow[i];
            if (s.What is not ("shell" or "mortar") || s.Seconds > before || s.Seconds <= before - Dt) continue;
            Offer(_misc, sim, tickTime, new Happening(HappeningKind.Shot, 0, -1, -1, 0, s.X, s.Z, 6f, default, 0), _shellFlight, s.What == "mortar" ? -4 : 0);
        }
    }

    private void Rocket(ISimView sim, double tickTime, in Happening h, bool sower)
    {
        var k = Array.IndexOf(_rocketOn, false); if (k < 0) return;
        _rocketOn[k] = true; _rocketSower[k] = sower; _rocketT0[k] = tickTime + h.At * Dt; _rocketDir[k] = h.From.LengthSquared() > 1e-6f ? Vector3.Normalize(h.From) : Vector3.UnitZ;
        _rocketAt[k] = new Vector3((float)h.X, sim.Ground(h.X, h.Z) + MathF.Max(h.Lift, 1.2f), (float)h.Z);
    }

    private Vector3 RocketAt(int k, double now) => _rocketAt[k] + _rocketDir[k] * (float)((_rocketSower[k] ? _k.SowerSpeed : _k.RocketSpeed) * Math.Max(0, now - _rocketT0[k]));

    /// <summary>A rocket burst: the flight of that kind (a launcher's or a Sower's) that would be nearest there ends.</summary>
    private void RocketEnds(in Happening h, double tickTime, bool sower)
    {
        var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < _rocketOn.Length; k++)
        {
            if (!_rocketOn[k] || _rocketSower[k] != sower) continue;
            var at = RocketAt(k, tickTime); var dx = at.X - (float)h.X; var dz = at.Z - (float)h.Z; var d = dx * dx + dz * dz;
            if (d < bd) { bd = d; best = k; }
        }
        if (best >= 0) _rocketOn[best] = false;
    }

    /// <summary>Each rocket's burn moves with it, from ignition to its end (a burst, or the most seconds it can fly).</summary>
    private void Rockets(double tickTime)
    {
        _rocketLoops.Begin();
        for (var k = 0; k < _rocketOn.Length; k++)
        {
            if (!_rocketOn[k]) continue;
            var sower = _rocketSower[k];
            if (tickTime - _rocketT0[k] > (sower ? _k.SowerMostSeconds : _k.RocketMostSeconds)) { _rocketOn[k] = false; continue; }
            _rocketLoops.Want(_out, k, sower ? _sowerHowl : _rocketFlight, RocketAt(k, tickTime), 0f, 1f, seed: k);
        }
        _rocketLoops.End(_out);
    }

    private void AddFire(in Happening h, double tickTime)
    {
        var k = _fireNext++ % _fireX.Length; _fireX[k] = h.X; _fireZ[k] = h.Z; _fireUntil[k] = tickTime + Math.Max(1, (int)h.What);
    }

    private void Fires(ISimView sim, double tickTime)
    {
        _fireN = 0; var ears = Ears;
        for (var i = 0; i < _fireX.Length; i++) if (_fireUntil[i] > tickTime) { var d = Dist(_fireX[i], _fireZ[i], ears); if (d <= _k.FireWithin) Keep(_fireIdx, _fireD, ref _fireN, i, d); }
        _fires.Begin();
        for (var n = 0; n < _fireN; n++) { var i = _fireIdx[n]; _fires.Want(_out, i, _fire, new Vector3((float)_fireX[i], sim.Ground(_fireX[i], _fireZ[i]) + 0.5f, (float)_fireZ[i]), seed: i); }
        _fires.End(_out);
    }

    private SoundDef? MachineSound(Purpose p) => p switch
    {
        Purpose.HandFurnace or Purpose.AdvancedFurnace => _furnace, _ => null,
    };

    private void KeepMachine(long key, SoundDef def, Vector3 at)
    {
        for (var i = 0; i < _machN; i++) if (_machKey[i] == key) return;
        var d = Vector3.Distance(at, Ears.Position); if (d > _k.MachineWithin) return;
        var n = _machN; if (n == _machD.Length && d >= _machD[n - 1]) return; if (n < _machD.Length) _machN++; else n--;
        while (n > 0 && _machD[n - 1] > d) { (_machD[n], _machAt[n], _machDef[n], _machKey[n]) = (_machD[n - 1], _machAt[n - 1], _machDef[n - 1], _machKey[n - 1]); n--; }
        (_machD[n], _machAt[n], _machDef[n], _machKey[n]) = (d, at, def, key);
    }

    /// <summary>The war's machines that work now hum: the furnaces.</summary>
    private void Machines(IWar war, ISimView sim)
    {
        _machN = 0; var kinds = war.BuildingKinds;
        var n = war.CopyBuildings(_buildings);
        for (var i = 0; i < n; i++)
        {
            ref readonly var b = ref _buildings[i];
            if (b.Side == Side.Bugs) { Grows(war, sim, b); continue; }
            if (b.Side != Side.Humans || b.Ruin || b.Built < 1 || b.Busy < 0.05f || b.Kind >= kinds.Count || MachineSound(kinds[b.Kind].Does) is not { } def) continue;
            KeepMachine(b.Number, def, new Vector3(b.X, sim.Ground(b.X, b.Z) + 1.5f, b.Z));
        }
        _machines.Begin();
        for (var i = 0; i < _machN; i++) _machines.Want(_out, _machKey[i], _machDef[i]!, _machAt[i], seed: (int)_machKey[i]);
        _machines.End(_out);
    }

    // ---- Build 5 (sound-final): the Sower, the Plough, the heave, the bugs' growing buildings

    /// <summary>The Shot's What when a Sower's rocket leaves the rack, and the Blast's What when it bursts (BattleSim.Rockets.cs SalvoShot, SalvoRocket).</summary>
    public const ushort SalvoShot = 11, SalvoRocket = 10;

    /// <summary>Is a Sower this far off (metres) heard as one far take of its whole ripple, rather than each launch and its howl?</summary>
    public static bool SowerHeardFar(float metres, HookData k) => metres > k.SowerFarFrom;

    /// <summary>A Sower's rocket off the rack: near, its launch and a howl that flies with it; far, the whole ripple as one far take, once a ripple for each Sower.</summary>
    private void Sower(ISimView sim, double tickTime, in Happening h, float earsX, float earsZ)
    {
        if (!SowerHeardFar(MathF.Sqrt(Far2(h, earsX, earsZ)), _k)) { Offer(_shots, sim, tickTime, h, _sowerRipple); Rocket(sim, tickTime, h, true); return; }
        var k = Array.IndexOf(_sowerId, h.Body);
        if (k >= 0 && tickTime >= _sowerAt[k] && tickTime - _sowerAt[k] < _k.SowerFarEvery) return; // this ripple's far take is already playing
        if (k < 0) { k = 0; for (var i = 1; i < _sowerAt.Length; i++) if (_sowerAt[i] < _sowerAt[k]) k = i; _sowerId[k] = h.Body; }
        _sowerAt[k] = tickTime; Offer(_misc, sim, tickTime, h, _sowerFar);
    }

    /// <summary>A Plough's arm: a scoop begins (its work loop goes on), the bite, the dump.</summary>
    private void PloughDid(ISimView sim, double tickTime, in Happening h)
    {
        var k = Array.IndexOf(_plId, h.Body);
        if (k < 0) { k = 0; for (var i = 1; i < _plUntil.Length; i++) if (_plUntil[i] < _plUntil[k]) k = i; (_plId[k], _plBite[k], _plDump[k]) = (h.Body, double.NegativeInfinity, double.NegativeInfinity); _plAt[k] = new Vector3((float)h.X, sim.Ground(h.X, h.Z) + 2f, (float)h.Z); }
        _plUntil[k] = Math.Max(_plUntil[k], tickTime + _k.PloughHold);
        if (h.What == 1) { _plBite[k] = tickTime; Offer(_misc, sim, tickTime, h, _ploughBite, h.Other == 1 ? -6 : 0); } // on the surface (a building, mending): dust only, quieter
        else if (h.What == 2) { _plDump[k] = tickTime; Offer(_misc, sim, tickTime, h, _ploughDump, h.Other == 1 ? -6 : 0); }
    }

    /// <summary>The work loop of the nearest Ploughs at work: quieter (hooks.ploughLowDb) but for the lift, from the bite to the dump, when it rises to full.</summary>
    private void Ploughs(ISimView sim, double tickTime)
    {
        _plN = 0; var ears = Ears;
        for (var i = 0; i < _plId.Length; i++)
        {
            if (_plId[i] < 0) continue; if (_plUntil[i] <= tickTime || _plUntil[i] > tickTime + _k.PloughHold * 2) { _plId[i] = -1; continue; } // done, or from a battle whose clock went back
            var d = Vector3.Distance(_plAt[i], ears.Position); if (d <= _k.PloughWithin) Keep(_plIdx, _plD, ref _plN, i, d);
        }
        _ploughLoops.Begin();
        for (var n = 0; n < _plN; n++)
        {
            var i = _plIdx[n]; var lifting = _plBite[i] > _plDump[i] && _plBite[i] <= tickTime;
            var rise = lifting ? Math.Clamp((float)((tickTime - _plBite[i]) / _k.PloughLift), 0f, 1f) : 0f;
            _ploughLoops.Want(_out, _plId[i], _ploughWork, _plAt[i], _k.PloughLowDb * (1f - rise), 1f + 0.06f * rise, seed: _plId[i]);
        }
        _ploughLoops.End(_out);
    }

    /// <summary>A heave on the move: the nearest one already rumbling within its travel moves there; else a new one.</summary>
    private void AddHeave(in Happening h, double tickTime)
    {
        var k = -1; var bd = 60.0 * 60.0; var oldest = 0;
        for (var i = 0; i < _hvX.Length; i++)
        {
            if (_hvUntil[i] < _hvUntil[oldest]) oldest = i;
            if (_hvUntil[i] <= tickTime) continue; var dx = _hvX[i] - h.X; var dz = _hvZ[i] - h.Z; var d = dx * dx + dz * dz; if (d < bd) { bd = d; k = i; }
        }
        if (k < 0) k = oldest;
        (_hvX[k], _hvZ[k], _hvUntil[k]) = (h.X, h.Z, tickTime + _k.HeaveHold);
    }

    /// <summary>The nearest moving heaves rumble, each only while somebody of ours watches the ground over it (the fog's gate, every tick).</summary>
    private void Heaves(ISimView sim, double tickTime, IWar? war, bool atWar)
    {
        _hvN = 0; var ears = Ears;
        for (var i = 0; i < _hvX.Length; i++)
        {
            if (_hvUntil[i] <= tickTime) continue; if (_hvUntil[i] > tickTime + _k.HeaveHold * 2) { _hvUntil[i] = 0; continue; }
            if (atWar && !war!.WatchedAt((float)_hvX[i], (float)_hvZ[i])) continue;
            var d = Dist(_hvX[i], _hvZ[i], ears); if (d <= _k.HeaveWithin) Keep(_hvIdx, _hvD, ref _hvN, i, d);
        }
        _heaveLoops.Begin();
        for (var n = 0; n < _hvN; n++) { var i = _hvIdx[n]; _heaveLoops.Want(_out, i, _heaveRumble, new Vector3((float)_hvX[i], sim.Ground(_hvX[i], _hvZ[i]) + 0.5f, (float)_hvZ[i]), seed: i); }
        _heaveLoops.End(_out);
    }

    /// <summary>A bug building still growing where somebody of ours watches it: a slow wet swell every hooks.growEvery seconds, each building on its own beat (called every ten ticks).</summary>
    private void Grows(IWar war, ISimView sim, in BuildingNow b)
    {
        if (b.Ruin || b.Built >= 1 || !b.Known || b.LastSeen || !war.WatchedAt(b.X, b.Z)) return;
        if (Dist(b.X, b.Z, Ears) > _k.GrowWithin) return;
        var every = _k.GrowEvery; var beat = (b.Number * 0.618034) % 1 * every; var now = _lastTick + beat; var was = now - 10 * Dt;
        if (Math.Floor(now / every) == Math.Floor(was / every)) return;
        Offer(_misc, sim, _lastTick, new Happening(HappeningKind.Built, 0, -1, -1, 0, b.X, b.Z, 0.5f, default, 0), _bugGrow);
    }

    /// <summary>Fighting heard from far off (beyond hooks.distantFrom metres): a low bed that swells with it and dies away.</summary>
    private void Distant(int farNow)
    {
        _farHeat = _farHeat * MathF.Exp(-Dt / _k.DistantFade) + farNow;
        _far.Begin();
        if (_farHeat >= 0.5) _far.Want(_out, 0, _distant, Ears.Position, MathF.Max(-30f, 20f * MathF.Log10((float)Math.Min(1, _farHeat / _k.DistantFull))), 1f, positional: false);
        _far.End(_out);
    }

    private void Send()
    {
        var n = 0;
        foreach (var s in _shots) if (s.Used) _send[n++] = s.Cue;
        foreach (var s in _hits) if (s.Used) _send[n++] = s.Cue;
        foreach (var s in _deaths) if (s.Used) _send[n++] = s.Cue;
        foreach (var s in _misc) if (s.Used) _send[n++] = s.Cue;
        // Falling dirt after a blast, until the blast's own layers play it (a blast still on its fallback plays no layers).
        var dirtLayer = _bank.Has("debris_dirt");
        for (var i = 0; i < _blasts.Length; i++)
        {
            var s = _blasts[i]; if (!s.Used) continue; _send[n++] = s.Cue;
            if (!(dirtLayer && !s.Cue.Def.Standing) && (ReferenceEquals(s.Cue.Def, _blast155) || ReferenceEquals(s.Cue.Def, _blast81))) { var dirt = _debris[i].Cue; dirt.CopyFrom(s.Cue); dirt.Def = _debrisAfter; dirt.Time = s.Cue.Time + _debrisAfter.After; dirt.Seed = s.Cue.Seed + 7; dirt.GainDb = ReferenceEquals(s.Cue.Def, _blast155) ? 0 : -7; dirt.Ducks = false; dirt.Label = "earth"; _send[n++] = dirt; }
        }
        if (n > 0) { _out.Add(_send.AsSpan(0, n)); Heard += n; }
    }

    /// <summary>Every loop fades out (a new battle).</summary>
    public void StopAll() { _scrapeLoops?.StopAll(_out); Array.Fill(_tipId, -1); _bugs.StopAll(); _engines.StopAll(_out); _machines.StopAll(_out); _fires.StopAll(_out); _far.StopAll(_out); _rocketLoops.StopAll(_out); _ploughLoops.StopAll(_out); _heaveLoops.StopAll(_out); Array.Clear(_rocketOn); Array.Clear(_fireUntil); Array.Fill(_plId, -1); Array.Clear(_hvUntil); Array.Fill(_sowerId, -1); Array.Fill(_sowerAt, double.NegativeInfinity); }
}
