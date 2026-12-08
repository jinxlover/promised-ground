using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

/// <summary>
/// v0.1.2 (cutaway W3, plan B17 3.5 and the owner's board answers 80-82): seeing inside a building. One model per building, cut by a height: the place
/// shaders drop everything above it in a thin dithered band and draw the inner faces of the walls dark, so the cut reads as solid wall tops; the shadows keep
/// the whole building. A building is cut only when the camera is close (interface.json cutaway.from) and it is in sight now (never in fog), and either our men
/// are inside it or it is picked (chosen, or under the mouse with Alt). The cut sits a little above the highest floor with our men on it (the ground floor when
/// only picked); Floor up / Floor down step it while a building is chosen. It eases (cutaway.ease). Ruins are already open and never cut.
/// The rules here are plain (no graphics card): <see cref="PlacesPart"/> draws with them, the crowd asks <see cref="Room"/>, the checks (CutAwayTests) call them.
/// Heights are in the model's own metres (its rooms file's frame); a model drawn at another size scales them.
/// </summary>
public static class CutAway
{
    // ---- What the player asks for (CutAwayKeys writes these on the main thread; PlacesPart reads them).
    /// <summary>The building in hand (<see cref="BuildingNow.Number"/>), or -1.</summary>
    public static int Chosen { get; set; } = -1;
    /// <summary>The building under the mouse while Alt is held, or -1.</summary>
    public static int Hover { get; set; } = -1;
    /// <summary>Floors stepped up (+) or down (-) from where the cut would sit, for the chosen building. Clamped by <see cref="PlacesPart"/> to the floors it has.</summary>
    public static int Steps { get; set; }

    /// <summary>The table of enterable buildings drawn now (swapped whole, never changed in place but for its heights), read by the crowd's threads.</summary>
    public static CutTable Table { get => _table; set => _table = value ?? CutTable.Empty; }
    private static volatile CutTable _table = CutTable.Empty;

    // ---- Plain rules.

    /// <summary>Whether a building is drawn cut away. <paramref name="metres"/>: from the camera; <paramref name="from"/>: interface.json cutaway.from;
    /// <paramref name="watched"/>: somebody of ours sees it now (a building in fog never cuts); <paramref name="open"/>: a ruin, nothing to cut.</summary>
    public static bool Shows(float metres, float from, bool watched, bool oursInside, bool picked, bool open) =>
        !open && watched && (oursInside || picked) && float.IsFinite(metres) && metres < from;

    /// <summary>The floor (index into the rooms file's floors) a body at <paramref name="lift"/> model metres stands on: the highest floor at or under his feet.</summary>
    public static int LevelOf(ReadOnlySpan<float> floors, float lift)
    {
        var level = 0; if (!float.IsFinite(lift)) return 0;
        for (var i = 0; i < floors.Length; i++) if (floors[i] <= lift + 0.5f) level = i;
        return level;
    }

    /// <summary>The height of the cut for a floor: <paramref name="above"/> over it, never into the floor above (a quarter metre under it); the floors' count or
    /// more is the whole building (<paramref name="top"/>). Always 0..top.</summary>
    public static float HeightOf(ReadOnlySpan<float> floors, int level, float above, float top)
    {
        top = float.IsFinite(top) ? MathF.Max(0, top) : 0; if (floors.Length == 0 || level >= floors.Length) return top; level = Math.Max(0, level);
        var h = floors[level] + (float.IsFinite(above) ? MathF.Max(0, above) : 0); if (level + 1 < floors.Length) h = MathF.Min(h, floors[level + 1] - 0.25f);
        return float.IsFinite(h) ? Math.Clamp(h, 0, top) : top;
    }

    /// <summary>The floor the cut sits over: the highest with our men (or the ground floor when only picked), stepped by the player, at most the floors' count (whole).</summary>
    public static int LevelFor(int oursLevel, int steps, int floors) => Math.Clamp(Math.Max(0, oursLevel) + steps, 0, Math.Max(0, floors));

    /// <summary>The steps the player may take from <paramref name="oursLevel"/>: from the ground floor to the whole building, no further.</summary>
    public static int ClampSteps(int steps, int oursLevel, int floors) { var from = Math.Max(0, oursLevel); return Math.Clamp(steps, -from, Math.Max(0, floors) - from); }

    /// <summary>The cut eased toward what it wants over about <paramref name="ease"/> seconds (99 % of the way), always within 0..top. Not finite: settles at once.</summary>
    public static float Ease(float now, float want, float dt, float ease, float top)
    {
        top = float.IsFinite(top) ? MathF.Max(0, top) : 0; want = float.IsFinite(want) ? Math.Clamp(want, 0, top) : top;
        if (!float.IsFinite(now)) return want; if (!(dt > 0) || !float.IsFinite(dt)) return Math.Clamp(now, 0, top);
        var k = ease > 1e-4f && float.IsFinite(ease) ? 1 - MathF.Exp(-dt * 4.6f / ease) : 1; var n = now + (want - now) * k; if (MathF.Abs(want - n) < 0.005f) n = want;
        return Math.Clamp(n, 0, top);
    }

    /// <summary>A place instance's cut (<see cref="PlaceInstance.Cut"/>): none (all 0) when the cut is at the top. Heights in the building model's own metres; a piece drawn
    /// inside it at the same size (eggs, the flag, the heart) passes <paramref name="from"/>, its own height in the building.</summary>
    public static Vector4 Instance(float height, float top, float band, float from = 0) =>
        height < top - 0.002f && float.IsFinite(height) && float.IsFinite(from) ? new Vector4(height - from, MathF.Max(0.01f, float.IsFinite(band) ? band : 0), 1, 0) : default;

    /// <summary>Whether the rules' buildings (flag, eggs, fog, garrison) are copied again this tick: every quarter second (5 ticks), at once after <paramref name="last"/>
    /// long.MinValue (never copied, or the table made anew), and when the clock went back (a load).</summary>
    public static bool CopyDue(long tick, long last) => last == long.MinValue || tick < last || tick - last >= 5;

    /// <summary>For the crowd: a body in a room (BodyView.Where 6) of building <paramref name="within"/>. False when the building is not drawn (or has no rooms).
    /// <paramref name="floorY"/>: the building's foot in the picture (heights there: the foot plus the body's Lift); <paramref name="above"/>: he stands above its cut and is not drawn.
    /// Safe from the crowd's threads; allocates nothing.</summary>
    public static bool Room(int within, float lift, out float floorY, out bool above)
    {
        var t = Table; var i = t.Find(within); if (i < 0) { floorY = 0; above = false; return false; }
        ref readonly var e = ref t.Items[i]; floorY = e.Foot; above = e.Cut < e.Top - 0.002f && lift >= (e.Cut - 0.6f) * e.Size; return true;
    }

    /// <summary>The building drawn cut away now (<see cref="BuildingNow.Number"/>), for anyone who asks (the labels, the hover). Main thread.</summary>
    public static bool IsCut(int number) { var t = Table; var i = t.Find(number); return i >= 0 && t.Items[i].Cut < t.Items[i].Top - 0.002f; }

    /// <summary>v0.1.3 (look, playtest #7): the floor a building is cut at now (0 the ground floor) and how many floors it has; false when it is drawn whole (not cut, or not drawn).
    /// For the chosen Warren's panel. Main thread.</summary>
    public static bool FloorShown(int number, out int floor, out int floors)
    {
        var t = Table; var i = t.Find(number); floor = 0; floors = 0; if (i < 0) return false; ref readonly var e = ref t.Items[i]; floors = e.Floors?.Length ?? 0;
        if (floors == 0 || !(e.Cut < e.Top - 0.002f)) return false; floor = LevelOf(e.Floors, e.Cut - 0.3f); return true;
    }

    /// <summary>The enterable building whose footprint is under a map point, or -1 (for Alt and the mouse).</summary>
    public static int At(float x, float z)
    {
        var t = Table; var best = -1; var bestD = float.MaxValue;
        for (var i = 0; i < t.Count; i++) { ref readonly var e = ref t.Items[i]; var d = (float)((e.X - x) * (e.X - x) + (e.Z - z) * (e.Z - z)); if (d < e.Radius * e.Radius && d < bestD) { bestD = d; best = e.Id; } }
        return best;
    }
}

/// <summary>v0.1.2 (cutaway W3): one enterable building as drawn. Foot: its foot in the picture (y); Top: its model's height; Cut: the cut now (Top: whole), model metres.
/// OursLevel: the highest floor with our men on it (-1 none); Ours: our men are in it (BuildingNow.Inside, ours); Flag, EggsGone: from the rules (rooms W4); Near: within cutaway.from of the camera.</summary>
public struct CutEntry
{
    public int Id, OursLevel; public Side Side; public double X, Z; public float Foot, Top, Size, Radius, Cut; public float[] Floors; public bool Open, Ours, Watched, Flag, Near; public uint EggsGone; public RoomFile? Rooms;
}

/// <summary>v0.1.2 (cutaway W3): the enterable buildings drawn now, found by their number (open addressing, a power of two at least twice their count). Made anew only when
/// the places change; the heights inside change each frame.</summary>
public sealed class CutTable
{
    public static readonly CutTable Empty = new(0);
    public readonly CutEntry[] Items; public int Count; private readonly int[] _slots; private readonly int _mask;
    public CutTable(int most)
    {
        Items = new CutEntry[Math.Max(1, most)]; var n = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(4, most * 2)); _slots = new int[n]; _mask = n - 1; Array.Fill(_slots, -1);
    }
    /// <summary>Adds one; false when full or the number is there already.</summary>
    public bool Add(in CutEntry e)
    {
        if (Count >= Items.Length || Find(e.Id) >= 0) return false; var h = Hash(e.Id) & _mask; while (_slots[h] >= 0) h = (h + 1) & _mask; _slots[h] = Count; Items[Count++] = e; return true;
    }
    /// <summary>Its index in <see cref="Items"/>, or -1.</summary>
    public int Find(int id)
    {
        if (Count == 0) return -1; var h = Hash(id) & _mask;
        for (var n = 0; n <= _mask; n++) { var s = _slots[h]; if (s < 0) return -1; if (Items[s].Id == id) return s; h = (h + 1) & _mask; }
        return -1;
    }
    private static int Hash(int id) => (int)((uint)id * 2654435761u >> 7);
}

/// <summary>v0.1.2 (cutaway W3): Floor up / Floor down (C0's deeds, PageUp / PageDown) while a building is chosen, and the building under the mouse with Alt.
/// Nothing is drawn here; <see cref="CutAway"/> keeps what was asked.</summary>
public sealed class CutAwayKeys : IPlayPart
{
    public CutAwayKeys(PlayContext c) { CutAway.Chosen = c.ChosenBuilding; CutAway.Hover = -1; CutAway.Steps = 0; }
    public string Name => "cutaway";
    public int Order => 96;

    public void Update(PlayContext c, PlayInput input)
    {
        if (c.ChosenBuilding != CutAway.Chosen) { CutAway.Chosen = c.ChosenBuilding; CutAway.Steps = 0; }
        CutAway.Hover = input.Alt && !input.OverPanel && !c.MapOpen && c.Ground(input.Mouse) is { } at ? CutAway.At(at.X, at.Y) : -1;
        if (c.ChosenBuilding < 0 || c.BarOpen) return;
        if (input.Take(c.Map["floorup"])) CutAway.Steps++;
        if (input.Take(c.Map["floordown"])) CutAway.Steps--;
        // v0.1.3 (look, #7): a building not cut just now (far, or in fog) still keeps the steps within its floors, so the first look in starts where the player left it.
        if (c.War is { } w && w.Building(c.ChosenBuilding, out var b) && b.Floors > 0) CutAway.Steps = Math.Clamp(CutAway.Steps, -b.Floors, b.Floors);
    }

    public void Draw(PlayContext c, IUi ui) { }

    public void Dispose() { CutAway.Chosen = CutAway.Hover = -1; CutAway.Steps = 0; }
}
