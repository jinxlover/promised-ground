using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>
/// v0.3.8 (contract; the speed track's file after it): one share for every close-up effect, frame.hero (FrameConstants.Hero). It follows the zoom only:
/// 1 while the view is narrower than planet.json look.hero.near (40 m), 0 once it is wider than look.hero.far (80 m), eased between, and 1 in first person.
/// Low quality has none (Quality.HeroSteps 0). There is no cut-back for a busy card: the owner wants the close-up extras always full (11 Dec 2026).
/// Close-up effects multiply their steps or rays by x and skip their work at 0. Allocates nothing.
/// </summary>
public static class HeroShare
{
    /// <summary>The last frame's frame.hero (x the share, y m a rendered pixel at the focus, z camera-to-focus m, w the step scale), for the state line.</summary>
    public static Vector4 Last { get; private set; }

    /// <summary>v0.3.8 (air): the last frame stood at a body's eye (direct control: first person, over the shoulder, the scope, the gun tank's view). There the
    /// focus is the ground under the body, so frame.hero.z is the eye's height over it, not how far off the camera looks (LookSlots.Air leaves the dust out).</summary>
    public static bool Held { get; private set; }

    /// <summary>The share the zoom gives (0..1): 1 in first person, else 1 under <paramref name="near"/> m of view width, 0 over <paramref name="far"/>, smoothstep between.</summary>
    public static float ZoomShare(float viewWidth, bool firstPerson, float near, float far)
    {
        if (firstPerson) return 1f;
        var t = Math.Clamp((viewWidth - near) / MathF.Max(far - near, 1e-3f), 0f, 1f);
        return 1f - t * t * (3f - 2f * t);
    }

    /// <summary>Fills <paramref name="c"/>.Hero for this frame. Called once, by FrameRenderer, where it fills the frame constants (before the look slots).
    /// <paramref name="eye"/> is where the camera stands this frame (in first person, the eye; z is then from the eye to the commander's focus).</summary>
    public static void Update(ref FrameConstants c, OrbitCamera camera, Vector3 eye, int renderWidth, Quality quality, Dirtside.Sim.Battle.BattleData.HeroLook look)
    {
        var steps = MathF.Max(quality.HeroSteps, 0f);
        var share = ZoomShare(camera.ViewWidthMetres, camera.HasEye, look.Near, look.Far) * (steps > 0f ? 1f : 0f);
        c.Hero = new Vector4(share, camera.ViewWidthMetres / Math.Max(renderWidth, 1), Vector3.Distance(eye, camera.Focus), steps);
        Last = c.Hero;
        Held = camera.HasEye;
    }
}
