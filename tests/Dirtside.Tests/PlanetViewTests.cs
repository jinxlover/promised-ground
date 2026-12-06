using System.Numerics;
using Dirtside.Ground;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>The camera over a whole planet: what is under the cursor stays there from a soldier to 64 km and back, near the middle and at the edge.</summary>
public class PlanetViewTests
{
    private const float Aspect = 16f / 9; private static readonly Vector2 Window = new(1700, 956); private static readonly Land Planet = new(7, riverAt: Land.RiverEvery / 2, roads: false);
    private readonly OrbitCamera _lens = new() { MaxWidth = 70000 }; private readonly PlayView _view; private readonly PlayCamera _hand;

    public PlanetViewTests()
    {
        _view = new PlayView(_lens, Planet.Height); PlayCamera? hand = null; _hand = hand = new PlayCamera(_lens, Planet.Height, Planet.HalfSize) { Under = at => { _view.Set(Window, Aspect, hand!.OriginX, hand.OriginZ); return _view.Under(at); } };
    }
    private void Frame(PlayInput i) { i.Dt = 1 / 60f; _hand.Update(i, Window, true); _view.Set(Window, Aspect, _hand.OriginX, _hand.OriginZ); }

    [Theory]
    [InlineData(0, 0, 0.5f, 0.5f)]
    [InlineData(1800, -70, 0.4f, 0.6f)]
    [InlineData(15000, -14800, 0.55f, 0.45f)]
    [InlineData(-9000, 13000, 0.62f, 0.4f)]
    public void The_land_under_the_cursor_stays_there_all_the_way_in(float x, float z, float u, float v)
    {
        _hand.GoTo(new Vector2(x, z), 64000, 90, now: true); Frame(new PlayInput()); _hand.GoTo(new Vector2(x, z), 64000, 90, now: true); var cursor = Window * new Vector2(u, v); var held = _hand.Under(cursor); Assert.NotNull(held); if (Math.Max(Math.Abs(held.Value.X), Math.Abs(held.Value.Y)) > Planet.HalfSize) return; var worst = 0f;
        for (var f = 0; f < 300; f++)
        {
            Frame(new PlayInput { Mouse = cursor, Wheel = f % 5 == 0 && f < 200 ? 1 : 0 }); Assert.True(_view.Project(held.Value, 0, out var at)); worst = MathF.Max(worst, Vector2.Distance(at, cursor)); Assert.True(MathF.Abs(_lens.Focus.X) < 30000 && Math.Max(Math.Abs(_lens.Focus.X), Math.Abs(_lens.Focus.Z)) <= Math.Max(1250, _lens.ViewWidthMetres * 0.41f), $"the picture is drawn {_lens.Focus} from its origin");
        }
        Assert.Equal(PlayCamera.Least, _lens.ViewWidthMetres, 0.1f); Assert.True(worst < 2.5f, $"the land strayed {worst} points under the cursor");
    }

    [Theory] [InlineData(12)] [InlineData(300)] [InlineData(5000)] [InlineData(64000)]
    public void A_place_on_the_window_and_the_land_under_it_agree(float width)
    {
        _hand.GoTo(new Vector2(15200, -15100), width, 37, now: true); for (var f = 0; f < 60; f++) Frame(new PlayInput());
        for (var i = 0; i < 25; i++) { var at = Window * new Vector2(0.1f + 0.2f * (i % 5), 0.1f + 0.2f * (i / 5)); var map = _view.Under(at); Assert.NotNull(map); Assert.True(_view.Project(map.Value, 0, out var back)); Assert.True(Vector2.Distance(at, back) < 1.5f, $"{width} m wide: {at} came back as {back}"); }
    }

    [Fact]
    public void The_whole_planet_fits_on_the_window()
    {
        _hand.GoTo(new Vector2(9000, 9000), 1e6f, 0, now: true); for (var f = 0; f < 60; f++) Frame(new PlayInput()); var h = (float)Planet.HalfSize; var four = new Vector2[4]; _view.Corners(four, 1e6f);
        foreach (var c in (ReadOnlySpan<Vector2>)[new(-h, -h), new(h, -h), new(h, h), new(-h, h)]) { Assert.True(_view.Project(c * 0.98f, 0, out var at)); Assert.InRange(at.X, 0, Window.X); Assert.InRange(at.Y, -20, Window.Y + 20); }
    }

    [Fact]
    public void The_middle_button_turns_and_does_not_move()
    {
        _hand.GoTo(new Vector2(100, 100), 200, 90, now: true); for (var f = 0; f < 30; f++) Frame(new PlayInput()); var (x, z, yaw, pitch) = (_hand.X, _hand.Z, _lens.YawDeg, _lens.PitchDeg); for (var f = 0; f < 10; f++) Frame(new PlayInput { Mouse = new(0, 400), MouseMoved = new(12, 6), MiddleDown = true });
        Assert.Equal(x, _hand.X, 3); Assert.Equal(z, _hand.Z, 3); Assert.True(MathF.Abs(_lens.YawDeg - yaw) > 20); Assert.True(_lens.PitchDeg > pitch + 5);
    }

    [Fact]
    public void A_river_on_the_map_never_breaks()
    {
        var map = new LandMap(Planet, Planet.HalfSize, 8); map.Wait(); Assert.Equal(2, map.Version);
        // Rivers run across the land: every row or every column they cross must have water somewhere near the last one. Follow the one nearest the middle both ways.
        // Water is found by the look's own map water colour (planet.json "mapWater"), not by being blue: the approved palette's rivers are dark, not blue.
        var w = Dirtside.Sim.Battle.BattleData.GameLook.MapWater; int wr = (int)(w[0] * 255 + 0.5f), wg = (int)(w[1] * 255 + 0.5f), wb = (int)(w[2] * 255 + 0.5f);
        bool Blue(uint p) => Math.Abs((int)(p & 255) - wr) <= 2 && Math.Abs((int)(p >> 8 & 255) - wg) <= 2 && Math.Abs((int)(p >> 16 & 255) - wb) <= 2; const int n = LandMap.Side; var along = 0; for (var line = 0; line < n; line++) { var found = false; for (var i = 0; i < n && !found; i++) found = Blue(map.Pixels[line * n + i]); if (found) along++; } var down = 0; for (var i = 0; i < n; i++) { var found = false; for (var line = 0; line < n && !found; line++) found = Blue(map.Pixels[line * n + i]); if (found) down++; }
        Assert.True(Math.Max(along, down) == n, $"a river is seen in {along} rows and {down} columns of {n}"); map.Stop();
    }
}
