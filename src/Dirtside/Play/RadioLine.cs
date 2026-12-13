using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 5.2, docs/CONTROLS.md 1n): a sergeant asks for an aircraft: one line over the small map, in a place kept for it, above the compass and the calls. Who asks for
// what, where by the nearest building, Look and Send with the seconds. The rules keep the one request (AskNow, issue 84) and say what Send would do (GuessCall of the very order Send gives, BattleSim.War.AsksLay.cs); nothing
// here decides. Without a request nothing is drawn. Send gives one AskSend for one click: never by itself, never twice for the same request, never with ours inside. No garbage in a frame: the words are made once a request, and again when he wants another load.
// His mark on both maps: WarMap.Asks.cs.

/// <summary>The request as the window holds it: for the line, the marks on both maps and the keys. One for each battle.</summary>
public sealed class RadioLine
{
    private static readonly ConditionalWeakTable<PlayContext, RadioLine> Each = new();
    public static RadioLine Of(PlayContext c) => Each.GetOrCreateValue(c);

    /// <summary>What the rules have now. Good only while <see cref="Stands"/>: somebody asks, and nobody has sent it or drawn a line of his own.</summary>
    public AskNow Ask { get; private set; } public bool Stands { get; private set; }
    /// <summary>The line is on the air: the first seconds of a request. Later it shows only while the calls are lit, or once the player has looked there.</summary>
    public bool OnAir { get; private set; } public float Left { get; private set; }
    /// <summary>Where the plate was drawn last, and whether it was in the last frame (the keys and the mouse answer only then); Draws: in this frame, for what must stand clear of it.</summary>
    public Vector2 At, Size; public bool Live, Draws; public float SendX;
    /// <summary>v0.3.10 (issue 92): the plate is on the screen now, asked between the keys and the drawing (the sound): not under the menu, which stops both, nor with the big map open or the interface hidden.</summary>
    public bool Shown => Live && !Draws;
    /// <summary>"Squad 4 asks for bombs" and "Quarry, north side"; its picture.</summary>
    public string Who { get; private set; } = ""; public string Where { get; private set; } = ""; public string Icon { get; private set; } = "";

    private readonly AskNow[] _asks = new AskNow[1]; private readonly GroupInfo[] _groups = new GroupInfo[512]; private int _wordsOf, _looked, _sent; private CraftLoad _wordsLoad; private long _sentAt;
    private CallGuess _said; private int _saidOf; private long _saidAt; private const int Every = 5; // ticks an answer is good for
    private static RadioLook Look_ => InterfaceData.Now.Radio;

    /// <summary>Each frame, before anybody draws it or reads its keys.</summary>
    public void Read(PlayContext c)
    {
        Stands = OnAir = false; if (c.War is not { } war || c.Me != Side.Humans || c.Speed > Look_.Speed || war.CopyAsks(_asks) == 0) return; var now = war.Tick / (float)ISimView.TicksPerSecond; var a = Ask = _asks[0];
        var until = a.Since + (c.Battle is IChanging { Data: { } d } ? d.Asks.Marked : FirstAsks.Marked); if (a.State != AskState.Asking || now >= MathF.Max(a.Until, until)) return; if (_wordsOf != a.Number || _wordsLoad != a.Load /* bugs came nearer: the cannon now, not bombs */) { _wordsOf = a.Number; _wordsLoad = a.Load; Words(c, war); }
        Stands = true; OnAir = now < a.Until; var end = OnAir ? a.Until : until; var from = OnAir ? a.Since : a.Until; Left = Math.Clamp((end - now) / MathF.Max(0.1f, end - from), 0, 1);
    }
    private static readonly BattleData.AsksData FirstAsks = new();

    /// <summary>The player went there: the line stays, and his own lies on the land, until the request is over.</summary>
    public bool Looked => _looked == Ask.Number;
    public bool Strike => Ask.What is AskWhat.Bombs or AskWhat.Smoke;
    public Vector2 Mid => new Vector2(Ask.X + Ask.ToX, Ask.Z + Ask.ToZ) / 2;
    public CallKind Kind => Strike ? CallKind.Strike : Ask.What == AskWhat.Billygoat ? CallKind.Cover : CallKind.Lift;

    /// <summary>The order Send gives: that request. His line and his load are the rules' own (Dir 0: no other load than he asks for now).</summary>
    private Order Sends => new(OrderKind.AskSend, Ask.Number);
    /// <summary>What the rules say of it, kept for five ticks. Nothing (CallAim.Unanswered): no answer yet.</summary>
    public CallGuess Guess(IWar war)
    {
        if (_saidOf == Ask.Number && war.Tick - _saidAt is >= 0 and < Every) return _said; _said = war.GuessCall(Sends); _saidOf = CallAim.Unanswered(_said) ? 0 : Ask.Number; _saidAt = war.Tick; return _said;
    }
    /// <summary>Ours stand in it now: Send is red, and a press on it looks there.</summary>
    public bool OursIn(in CallGuess g) => Strike && g.Ours > 0;
    /// <summary>It was sent a moment ago: the rules' answer is on its way.</summary>
    public bool Sending => _sent == Ask.Number && Environment.TickCount64 - _sentAt < (long)(Look_.Answer * 1000);

    /// <summary>v0.3.10 (issue 92): how often Send was pressed and nothing could fly: the radio's flat click (PlayRadioSound.cs).</summary>
    public int Refused { get; private set; }

    public void Look(PlayContext c)
    {
        if (!Stands) return; _looked = Ask.Number; var view = Look_.View; var least = MathF.Max(view.Length > 0 ? view[0] : 120, 2.5f * Vector2.Distance(new(Ask.X, Ask.Z), new(Ask.ToX, Ask.ToZ))); c.Go(Mid, Math.Clamp(c.Camera.ViewWidthMetres, least, MathF.Max(least, view.Length > 1 ? view[1] : 400))); c.Deeds.Did("radio look");
    }

    /// <summary>One click, one order. Ours in it: it isn't sent, the view goes there. It can't be flown: nothing. No answer from the host yet: it goes, as the rules look again before anything flies.</summary>
    public void Send(PlayContext c)
    {
        if (!Stands || Sending || c.War is not { } war) return; var g = Guess(war); if (OursIn(g)) { Look(c); return; } if (!g.Can && !CallAim.Unanswered(g)) { Refused++; return; } c.Battle.Give(Sends); _sent = Ask.Number; _sentAt = Environment.TickCount64; c.Deeds.Did("radio send");
    }

    // ---- The words, once for each request and load

    private static readonly string[] Ways = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];
    private static string Way(Vector2 d) => Ways[(int)MathF.Round((MathF.Atan2(d.X, -d.Y) / MathF.Tau + 1) * 8) % 8]; // north is up on both maps: toward smaller Z

    private void Words(PlayContext c, IWar war)
    {
        var name = "A squad"; var n = c.Battle.CopyGroups(_groups); for (var i = 0; i < n; i++) if (_groups[i].Number == Ask.Squad) { name = Commands.NameOf(_groups[i]); break; }
        Who = name + " asks for " + Ask.What switch { AskWhat.Smoke => "smoke", AskWhat.Billygoat => "a Billygoat", AskWhat.Wounded => "a Lifter Mach 1: wounded", AskWhat.Rounds => "a Lifter Mach 1: ammunition", _ => Ask.Load is CraftLoad.Crew or CraftLoad.Bombs ? "bombs" : Ask.Load == CraftLoad.Cannon ? "cannon fire" : CallAim.LoadName(c, Ask.Load).ToLowerInvariant() };
        Icon = Ask.What switch { AskWhat.Smoke => CallAim.LoadIcon(CraftLoad.Smoke), AskWhat.Billygoat => CraftHand.Icon(CraftKind.Billygoat), AskWhat.Wounded or AskWhat.Rounds => CraftHand.Icon(CraftKind.LifterMach1), _ => CallAim.LoadIcon(Ask.Load == CraftLoad.Crew ? CraftLoad.Bombs : Ask.Load) };
        // where: by the nearest building of ours that isn't a line or a pile; none near: from the ship
        var at = Mid; var best = Look_.Near; Where = ""; if (c.Sight is { } s) foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != Side.Humans || b.Ruin || b.Built <= 0 /* only drawn */ || b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (k.Does.IsLine() || k.Does == Purpose.Pile) continue; var d = at - new Vector2(b.X, b.Z); var off = MathF.Max(0, d.Length() - MathF.Max(k.HalfWide, k.HalfDeep)); if (off >= best) continue;
            best = off; Where = off < 5 ? k.Shown : $"{k.Shown}, {Way(d)} side";
        }
        if (Where != "" || !war.Building(war.War.Ours, out var ship)) return; var from = at - new Vector2(ship.X, ship.Z); var far = from.Length(); Where = string.Create(CultureInfo.InvariantCulture, $"{(far < 995 ? $"{MathF.Round(far / 10) * 10:0} m" : $"{far / 1000:0.0} km")} {Way(from)} of the ship");
    }
}

public sealed partial class CallMarks
{
    private int _radioOver; private string _radioKey = "", _radioLook = "", _radioSend = ""; // under the mouse: 1 the words and Look, 2 Send

    /// <summary>The mouse on the line, before anything behind it answers. True: it is.</summary>
    private bool RadioHit(PlayContext c, PlayInput input)
    {
        var r = RadioLine.Of(c); r.Read(c); _radioOver = 0; r.Live = r.Draws && r.Stands; r.Draws = false; if (!r.Live || input.OverPanel || input.Mouse.X < r.At.X || input.Mouse.Y < r.At.Y || input.Mouse.X >= r.At.X + r.Size.X || input.Mouse.Y >= r.At.Y + r.Size.Y) return false;
        _radioOver = input.Mouse.X >= r.SendX ? 2 : 1; input.OverPanel = true; if (input.LeftPressed) { if (_radioOver == 2) r.Send(c); else r.Look(c); input.LeftPressed = input.LeftReleased = false; } return true;
    }

    /// <summary>The line, while the bar of calls is there to stand over; and, once the player has looked or while the mouse is on it, what Send would do, on the land.</summary>
    private void Radio(PlayContext c, IUi ui, IWar war, CallAim aim)
    {
        var r = RadioLine.Of(c); if (!r.Stands || !BarShown(c, aim) || !(r.OnAir || aim.Bar || r.Looked)) return; var g = r.Guess(war); RadioPlate(c, ui, r, g, aim);
        if (aim.InHand >= 0 || !r.Looked && _radioOver == 0 || CallAim.Unanswered(g)) return; AirPicture(c, ui, war, new Flight(r.Kind, r.Ask.Load, false, false, 0, "call.ask", r.Who), g, "", r.Mid);
    }

    private void RadioPlate(PlayContext c, IUi ui, RadioLine r, in CallGuess g, CallAim aim)
    {
        var look = InterfaceData.Now.Radio; var rts = InterfaceData.Now.Rts; var measure = ui is Ui u ? u.Measurer : null; var ours = r.OursIn(g); var known = !CallAim.Unanswered(g); var says = ours ? CallAim.OursThere : known && !g.Can ? g.Why ?? "" : ""; var can = !ours && (g.Can || !known) && !r.Sending;
        float pad = look.Pad, big = look.Words, small = look.Small, tall = big * 1.25f + small * 1.25f, pic = tall, buttons = look.Look + look.Send + pad; float Wide(string s, float size) => measure?.Invoke(s, size) ?? s.Length * size * 0.55f;
        // as wide as its words and never less than the map; what is too long for it is written smaller. Its foot stays where it is: over the compass and over the calls' name
        var words = MathF.Max(Wide(r.Who, big), Wide(r.Where, small)); var most = MathF.Max(aim.MapSize.X, MathF.Min(look.Widest, ui.Size.X - 2 * aim.MapAt.X)); var wide = Math.Clamp(4 * pad + pic + words + buttons, aim.MapSize.X, most); var room = MathF.Max(40, wide - 4 * pad - pic - buttons);
        var size = new Vector2(wide, tall + 2 * pad + (says == "" ? 0 : small * 1.25f)); var at = new Vector2(aim.MapAt.X, aim.MapAt.Y - 33 - MathF.Max(16, rts.Compass) - rts.CompassGap - size.Y); if (at.Y < MathF.Max(UiStyle.PanelsY, WarPanels.MakeBarBottom) + 2) return; // a window so low that it would lie on the Make bar: the mark on the map is still there
        r.At = at; r.Size = size; r.Draws = true; c.Labels.Keep(at, size); ui.Box(at - new Vector2(1.5f), size + new Vector2(3), aim.Bar ? Orange : new Vector4(0, 0, 0, 0.9f), 3); ui.Box(at, size, Dark with { W = 0.9f }, 3); ui.Box(new Vector2(at.X, at.Y + size.Y - look.Line), new Vector2(size.X * r.Left, look.Line), r.OnAir ? Orange : Ui.Dim, 0);
        ui.Icon(r.Icon, at + new Vector2(pad), pic); var x = at.X + 2 * pad + pic; Fit(r.Who, at.Y + pad, big, Bone); Fit(r.Where, at.Y + pad + big * 1.25f, small, Ui.Dim with { W = 1 }); if (says != "") ui.TextAt(new Vector2(at.X + pad, at.Y + pad + tall), says, Red, small);
        // Look and Send, each with its number; under Send the seconds
        var send = new Vector2(at.X + size.X - pad - look.Send, at.Y + pad); var see = new Vector2(send.X - pad - look.Look, send.Y); r.SendX = send.X - pad / 2; var key = c.Map["calls"]; if (!ReferenceEquals(key, _radioKey)) { _radioKey = key; var shown = KeyMap.Shown(key); _radioLook = "Look there\nKeys: " + shown + ", 9"; _radioSend = "Send it\nKeys: " + shown + ", 0"; }
        Press(see, look.Look, "9", "Look", "", true, _radioOver == 1, Bone); Press(send, look.Send, "0", r.Sending ? "Sent" : "Send", g.Can && !ours ? Commands.AimWords(g.Seconds, true, false) : "", can, _radioOver == 2, ours ? Red : can ? Bone : Ui.Dim);
        ui.Call("radio.look", see, new Vector2(look.Look, tall)); ui.Call("radio.send", send, new Vector2(look.Send, tall)); ui.Hint(see, new Vector2(look.Look, tall), _radioLook); ui.Hint(send, new Vector2(look.Send, tall), says != "" ? says : _radioSend);

        void Fit(string text, float y, float letters, Vector4 ink) { var w = Wide(text, letters); ui.TextAt(new Vector2(x, y), text, ink, w > room ? MathF.Max(9, letters * room / w) : letters); }
        void Press(Vector2 p, float w, string number, string name, string under, bool on, bool over, Vector4 ink)
        {
            ui.Box(p, new Vector2(w, tall), new Vector4(1, 1, 1, over && on ? UiStyle.HoverTo : UiStyle.HoverFrom), 3); ui.TextAt(p + new Vector2(4, 1), number, aim.Bar ? Orange : Bone with { W = 0.8f }, aim.Bar ? 15 : 12); var mid = p.X + w / 2 + 4;
            ui.TextAt(new Vector2(mid, p.Y + (under == "" ? tall / 2 : big * 0.62f)), name, ink, big, middle: true); if (under != "") ui.TextAt(new Vector2(mid, p.Y + big * 1.25f + small * 0.62f), under, Orange, small, middle: true);
        }
    }
}

public sealed partial class Commands
{
    /// <summary>With the calls lit and a sergeant's line showing: 9 looks there, 0 sends it. Otherwise both are groups. One press, then the bar goes out, as after a call's number.</summary>
    private static void RadioKeys(PlayContext c, CallAim aim, PlayInput input)
    {
        var r = RadioLine.Of(c); if (!aim.Bar || input.Shift || !r.Live) return; if (input.Take(NumberNames[9])) r.Look(c); else if (input.Take(NumberNames[0])) r.Send(c); else return; aim.Bar = false; aim.LitFor = 0;
    }
}
