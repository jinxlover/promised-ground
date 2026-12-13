using Dirtside.Audio;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.3.10 (issue 92; docs/v0310/20-aircraft-plan.md 5.2 and 8.6): the radio's clicks for a sergeant's request (<see cref="RadioLine"/>, <see cref="AskNow"/>), and for nothing else: no voice, and the men's ordinary
/// comments stay silent. One click as the line comes up (two quick ones when a squad asks for a strike) with a breath of noise under it; one when it is sent, or the player drew his own; a flat one when nothing can
/// fly; a soft tail when it goes off the air unanswered. Heard through a pause, as the line is used there too; never while the line isn't on the screen (<see cref="RadioLine.Shown"/>). Looked at once a frame; nothing is made.
/// </summary>
public sealed class PlayRadioSound
{
    private enum Said : byte { Nothing, Open, Closed, Answered }

    private readonly ISoundOut _out; private readonly SoundDef _open, _urgent, _bed, _close, _yes, _no; private readonly AskNow[] _asks = new AskNow[1];
    private WeakReference<PlayContext>? _for; private int _number, _refused; private Said _said;
    /// <summary>Shown: the line was on the screen in the last frame. Pressed: Send was, a moment ago; Sending: and the rules haven't answered it, since SentAt (a tick).</summary>
    private bool _shown, _pressed, _sending; private long _sentAt;

    public PlayRadioSound(ISoundOut output)
    {
        var d = AudioData.Current; _out = output; (_open, _urgent, _bed, _close, _yes, _no) = (d.Sound("radio_open"), d.Sound("radio_urgent"), d.Sound("radio_bed"), d.Sound("radio_close"), d.Sound("radio_yes"), d.Sound("radio_no"));
    }

    public void Frame(PlayContext c)
    {
        if (_for is null) _for = new(c); else if (!_for.TryGetTarget(out var was) || !ReferenceEquals(was, c)) { _for.SetTarget(c); _number = _refused = 0; _said = Said.Nothing; _pressed = _sending = _shown = false; _sentAt = 0; } // another war: its requests are counted from one again
        if (c.War is not { AtWar: true } war || c.Me != Side.Humans) return; var line = RadioLine.Of(c); var a = war.CopyAsks(_asks) > 0 ? _asks[0] : default; var lately = line.Shown || _shown; _shown = line.Shown;
        if (a.Number != 0 && a.Number != _number && a.State == AskState.Asking)
        {
            if (!line.Shown || line.Ask.Number != a.Number) return; /* not on the screen (yet): no click without a line */ _number = a.Number; _said = line.OnAir ? Said.Open : Said.Closed; _refused = line.Refused; _pressed = _sending = false;
            if (line.OnAir && _out.Ui(line.Strike ? _urgent : _open)) _out.Ui(_bed); return; // off the air already: it is there because he lit the calls
        }
        if (_said is Said.Nothing or Said.Answered) return; var gone = a.Number != _number || a.State is AskState.Over or AskState.None;
        var pressed = line.Sending && line.Ask.Number == _number; if (pressed && !_pressed) { _sending = true; _sentAt = war.Tick; } _pressed = pressed;
        if (a.Number == _number && a.State is AskState.Sent or AskState.Answered || gone && _sending) { _said = Said.Answered; if (lately || _sending) _out.Ui(_yes); _sending = false; return; }
        // Nothing can fly; or it was sent, and the rules, that have gone on as long since, left it standing (a guest's order waits while the war is paused).
        var left = _sending && !pressed && war.Tick - _sentAt >= InterfaceData.Now.Radio.Answer * ISimView.TicksPerSecond; if (left) _sending = false; if (left || line.Refused != _refused) _out.Ui(_no); _refused = line.Refused;
        if (_said == Said.Open && (gone || war.Tick / (float)ISimView.TicksPerSecond >= a.Until)) { _said = Said.Closed; if (lately) _out.Ui(_close); } if (gone) _said = Said.Answered;
    }
}
