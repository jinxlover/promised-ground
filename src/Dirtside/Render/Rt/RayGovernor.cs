using Dirtside.Live;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT (T6): the rungs rays add to the film governor's ladder (a card with rays) (docs/rt/PLAN.md section 1, "What scales down"), put before render scale and bug count.
/// Every rung changes only numbers in <see cref="RayBudget"/>, and every one may change between two frames of the film (the shaders read the numbers each frame).
/// The film's frames are told the current numbers through <see cref="Budget"/>, which <see cref="ShowcaseRt"/> hands to the renderer after every frame.
/// Every rung is taken only while the card itself is over its limit (<see cref="GovernorStep.CardOver"/>): the first stills (8 December 2026) showed the
/// governor spending all six on a frame held up by the processor, with the card at 13 ms, for nothing the frame could use.
/// Fog sun rays (the plan's rung 3) are not here: <see cref="RayBudget.FogEvery"/> is planet.json look.air.fogEvery, a look number. Sun rays past 600 m are already the start.
/// </summary>
public sealed class RayGovernor
{
    /// <summary>T7: a ray rung is taken only while the card is over its limit by less than this (ms). Bench round 1 (8 December 2026): all six rungs
    /// together saved 0.1-0.5 ms a shot (round-1 stills with them down against the bench with them up), while the slow shots were 4-9 ms over on
    /// smoke, flames and depth of field; a rung was held in 84% of the film's frames for nothing the frame could use.</summary>
    public const double Reach = 1.0;

    /// <summary>The numbers the next frame is drawn with.</summary>
    public RayBudget Budget { get; private set; }
    public RayBudget Start { get; }
    public IReadOnlyList<GovernorStep> Steps { get; }

    public RayGovernor(RayBudget start)
    {
        Budget = Start = start; var steps = new List<GovernorStep>();
        // Each rung keeps what it changed, so giving it back puts back exactly those numbers and no others.
        void Add(string name, bool card, Func<RayBudget, bool> worth, Func<RayBudget, RayBudget> down, Func<RayBudget, RayBudget, RayBudget> back)
        {
            if (!worth(Budget)) return; RayBudget? before = null; var after = down(Budget); Budget = after; // walk the start forward so the next rung is judged from here
            steps.Add(new GovernorStep(name, true, card, () => { before = Budget; Budget = down(Budget); }, () => { if (before is { } b) Budget = back(Budget, b); before = null; }, CardOver: true, Reach: Reach));
        }
        Add("ambient rays shorter (AO 1.2 m, bounce 20 m), bounce on every other pixel", true, b => b.AoDistance > 1.2f || b.GiDistance > 20 || b.GiEvery < 2,
            b => b with { AoDistance = Math.Min(b.AoDistance, 1.2f), GiDistance = Math.Min(b.GiDistance, 20), GiEvery = 2 },
            (b, was) => b with { AoDistance = was.AoDistance, GiDistance = was.GiDistance, GiEvery = was.GiEvery });
        Add("one shadowed light a pixel", true, b => b.LightShadows > 1, b => b with { LightShadows = 1 }, (b, was) => b with { LightShadows = was.LightShadows });
        Add("close-up bodies 30,000 triangles", false, b => b.HeroTriangles > 30_000, b => b with { HeroTriangles = 30_000 }, (b, was) => b with { HeroTriangles = was.HeroTriangles });
        Add("close-up bodies none (all posed stand-ins)", false, b => b.HeroTriangles > 0, b => b with { HeroTriangles = 0 }, (b, was) => b with { HeroTriangles = was.HeroTriangles });
        Add("bodies off screen cast within 80 m", false, b => b.CrowdRange > 80, b => b with { CrowdRange = 80 }, (b, was) => b with { CrowdRange = was.CrowdRange });
        Add("moving things cast within 100 m of the focus", true, b => b.SunStillBeyond > 100, b => b with { SunStillBeyond = 100 }, (b, was) => b with { SunStillBeyond = was.SunStillBeyond });
        Budget = start; Steps = steps;
    }
}
