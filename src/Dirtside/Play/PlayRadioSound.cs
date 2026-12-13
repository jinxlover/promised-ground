using Dirtside.Audio;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.3.10 (issue 92; docs/v0310/20-aircraft-plan.md 5.2 and 8.6): the radio's clicks for a sergeant's request (<see cref="RadioLine"/>, <see cref="AskNow"/>), and for nothing else: no voice, and the men's ordinary
/// comments stay silent. One click as the line comes up (two quick ones when a squad asks for a strike) with a breath of noise under it; one when it is sent, or the player drew his own; a flat one when nothing can
/// fly; a soft tail when it goes off the air unanswered. Heard through a pause, as the line is used there too. Looked at once a frame; nothing is made.
/// </summary>
public sealed class PlayRadioSound
{
    private enum Said : byte { Nothing, Open, Closed, Answered }

    private readonly ISoundOut _out; private readonly SoundDef _open, _urgent, _bed, _close, _yes, _no; private readonly AskNow[] _asks = new AskNow[1];
    private WeakReference<PlayContext>? _for; private int _number, _refused; private Said _said; private bool _sending;

    public PlayRadioSound(ISoundOut output)
    {
        var d = AudioData.Current; _out = output; (_open, _urgent, _bed, _close, _yes, _no) = (d.Sound("radio_open"), d.Sound("radio_urgent"), d.Sound("radio_bed"), d.Sound("radio_close"), d.Sound("radio_yes"), d.Sound("radio_no"));
    }

    public void Frame(PlayContext c)
    {
        if (_for is null) _for = new(c); else if (!_for.TryGetTarget(out var was) || !ReferenceEquals(was, c)) { _for.SetTarget(c); _number = _refused = 0; _said = Said.Nothing; _sending = false; } // another war: its requests are counted from one again
        if (c.War is not { AtWar: true } war || c.Me != Side.Humans) return; var line = RadioLine.Of(c); var a = war.CopyAsks(_asks) > 0 ? _asks[0] : default; var sending = line.Sending && line.Ask.Number == _number;
        if (a.Number != 0 && a.Number != _number && a.State == AskState.Asking)
        {
            if (!line.Stands || !line.OnAir || line.Ask.Number != a.Number) return; /* the window doesn't show it (yet): no click without a line */ _number = a.Number; _said = Said.Open; _refused = line.Refused; _sending = false;
            if (_out.Ui(line.Strike ? _urgent : _open)) _out.Ui(_bed); return;
        }
        if (_said is Said.Nothing or Said.Answered) return; var gone = a.Number != _number || a.State is AskState.Over or AskState.None;
        if (a.Number == _number && a.State is AskState.Sent or AskState.Answered || gone && (sending || _sending)) { _said = Said.Answered; _sending = false; _out.Ui(_yes); return; }
        if (line.Refused != _refused || _sending && !sending) _out.Ui(_no); _refused = line.Refused; _sending = sending; // nothing can fly; or it was sent, and the rules left it standing
        if (_said == Said.Open && (gone || war.Tick / (float)ISimView.TicksPerSecond >= a.Until)) { _said = Said.Closed; _out.Ui(_close); } if (gone) _said = Said.Answered;
    }
}
