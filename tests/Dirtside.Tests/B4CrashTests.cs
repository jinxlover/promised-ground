using System.Numerics;
using Dirtside.Audio;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 4, final pass: the picture side's crash check, in a war (the rules' side is Dirtside.Sim.Tests B4CrashTests). T takes a man of the squad in hand through all
/// three views (his eyes, over the shoulder, back to commanding) while he walks and fires, and the music, fed the same signal the game feeds it, starts calm and goes to battle
/// once bugs are on our men. It asks only that nothing throws and each state is reached; nothing here is about how it looks or plays.</summary>
public class B4CrashTests
{
    [Fact]
    public void TCyclesThreeViewsInAWarAndTheMusicGoesToBattle()
    {
        using var sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 3, Bugs: 120, Stock: 10));
        var camera = new OrbitCamera { ViewWidthMetres = 300 }; var chosen = new HashSet<int>();
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = sim, Camera = camera, Setup = new PlaySetup(),
            Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => -1, Chosen = chosen,
        };
        var hand = new PlayCamera(camera, sim.Ground, sim.HalfSize) { Under = _ => null }; using var part = new DirectPart(c) { Hand = hand };
        for (var t = 0; t < 20; t++) sim.Step();
        var g = new GroupInfo[256]; var n = sim.CopyGroups(g); var squad = g[..n].First(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad && x.Able > 2); chosen.Add(squad.Number);
        var input = new PlayInput { Dt = 1 / 60f };
        var music = new Playlist(AudioData.Current.Music); Assert.NotEmpty(music.Music.Calm); Assert.NotEmpty(music.Music.Battle);
        var left = 0f; var moods = new HashSet<Playlist.Mood>();
        void Frame(string[]? pressed = null, string[]? held = null, bool fire = false)
        {
            input.Pressed.Clear(); if (pressed is not null) input.Pressed.AddRange(pressed); input.Held.Clear(); if (held is not null) foreach (var h in held) input.Held.Add(h);
            input.MouseMoved = new Vector2(3, 0); input.LeftDown = fire; part.Steer(c, input); sim.Step(); part.Place(c, 1, input.Dt);
            var fighting = sim.AtWar ? sim.End == BattleEnd.None && !sim.Quiet(out _) : false; // as PlayApp.Fighting() asks it
            left -= 1 / 20f; if (music.Step(1 / 20f, fighting, false, left) is { } change) { moods.Add(change.Mood); left = 200; }
        }
        Frame(); Assert.Equal(DirectView.None, c.Direct);
        Frame(["T"]); Assert.Equal(DirectView.First, c.Direct); Assert.True(c.DirectBody >= 0, "T took nobody"); Assert.Equal(c.DirectBody, sim.Steering().Body);
        for (var t = 0; t < 40; t++) Frame(held: ["W"], fire: t % 3 == 0);
        Frame(["T"]); Assert.Equal(DirectView.Shoulder, c.Direct); for (var t = 0; t < 40; t++) Frame(held: ["A", "W"], fire: t % 4 == 0);
        Frame(["T"]); Assert.Equal(DirectView.None, c.Direct); Assert.Equal(-1, sim.Steering().Body); Assert.False(hand.Held, "the commander's view didn't come back");
        Assert.Contains(Playlist.Mood.Calm, moods);

        // Bugs put on the squad: the war is no longer quiet, and the music goes to battle.
        var put = -1; for (var i = 0; i < sim.Puttable.Count; i++) if (sim.Puttable[i].Name == "Blade bugs") put = i; Assert.True(put >= 0, "no Blade bugs to put");
        n = sim.CopyGroups(g); squad = g[..n].First(x => x.Number == squad.Number); sim.Do(new Cheat(CheatKind.Put, put, 10, squad.X + 30, squad.Z));
        for (var t = 0; t < 20 * 30 && !moods.Contains(Playlist.Mood.Battle); t++) Frame();
        Assert.Contains(Playlist.Mood.Battle, moods);
    }
}
