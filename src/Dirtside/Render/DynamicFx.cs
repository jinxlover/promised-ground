using System.Numerics;
using Dirtside.Assets;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>
/// The small blasts made at load (grenade, autocannon, RPG, 81 mm mortar; <see cref="DynamicBlasts"/>): a seeded,
/// fixed-step grid fluid sim, ported from the exp/dynamic-explosions experiment (e423950) with these changes: a small
/// fixed grid (40 x 56 x 40) whose voxel scales with the munition's size, so every type costs the same; settings per
/// munition kind (box from the blast radius, fire, dirt, life); Froude scaling of speeds and times with size; only the
/// puffs and jets active at a step are visited (the experiment looped over all of them in every cell, every step);
/// a disk cache (%LOCALAPPDATA%) keyed by kind, seed and settings. Semi-Lagrangian advection of velocity, density and temperature;
/// buoyancy and dirt weight; cooling; divergence-free curl-noise turbulence; vorticity confinement; wind growing with
/// height; ground boundary that turns downward flow sideways. Deterministic: fixed dt, ordered RNG, each cell written by
/// exactly one thread.
/// </summary>
public static class DynamicFx
{
    /// <summary>Bump when the sim changes, so old cache files are not used.</summary>
    public const int CodeVersion = 5;
    public const int NX = 40, NY = 56, NZ = 40;
    public const float Fps = 16f;
    private const int Sub = 3;
    private const float VortEps = 0.35f;
    private const float DensityMax = 1.25f, TemperatureMax = 4500f;
    /// <summary>The experiment's box width (24 m), which its puff and jet numbers were made for.</summary>
    private const float DesignWidth = 24f;

    public static string CacheFolder { get; set; } = Path.Combine(Homes.Cache, "dynamic");
    /// <summary>The public download brings them made (tools/publish_itch.py).</summary>
    private static string Shipped(string path) => Path.Combine(AppContext.BaseDirectory, "assets", "volumes", "dynamic", Path.GetFileName(path));

    /// <summary>Straight-edge check of the last simulation per asset: share of the smoke in the outer side band at the
    /// last frame (high = it pressed against the box sides, which can read as a flat wall).</summary>
    public static readonly Dictionary<string, float> EdgeShare = [];

    static int I(int x, int y, int z) => x + NX * (y + NY * z);

    public static string CachePath(string asset)
    {
        var (kind, seed) = DynamicBlasts.Parse(asset);
        var spec = DynamicBlasts.SpecFor(kind);
        var key = FormattableString.Invariant($"{spec.BoxWidth:F3}_{spec.Life:F3}_{spec.Fire:F2}_{spec.Dirt:F2}_{NX}x{NY}x{NZ}_{Fps}_{Sub}");
        uint h = 2166136261;
        foreach (var c in key)
            h = (h ^ c) * 16777619;
        return Path.Combine(CacheFolder, FormattableString.Invariant($"{kind}_{seed}_v{CodeVersion}_{h:x8}.wlvol"));
    }

    /// <summary>The asset's sequence from the cache, or simulated now (and cached); Cached tells which.</summary>
    public static (VolumeSequence Sequence, bool Cached) Load(string asset)
    {
        var path = CachePath(asset);
        if (Shipped(path) is var shipped && File.Exists(shipped))
            return (VolumeFile.Load(shipped), true);
        if (File.Exists(path))
        {
            try
            {
                return (VolumeFile.Load(path), true);
            }
            catch (AssetException)
            {
                // A damaged cache file is simply made again.
            }
        }
        var (kind, seed) = DynamicBlasts.Parse(asset);
        var seq = Simulate(DynamicBlasts.SpecFor(kind), seed, asset);
        try
        {
            Directory.CreateDirectory(CacheFolder);
            VolumeFile.Save(path, seq);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Dynamic blast cache not written ({e.Message}); it is simulated again next time.");
        }
        return (seq, false);
    }

    public static VolumeSequence Simulate(DynamicBlasts.Spec spec, int seed, string name = "dynamic", Vector2? windAtTop = null)
    {
        var n = NX * NY * NZ;
        var voxel = spec.BoxWidth / NX;
        var L = spec.BoxWidth / DesignWidth * 1.15f; // length scale against the experiment's design (round 2: fuller cloud)
        var tS = MathF.Sqrt(L);                  // Froude: times and speeds scale with the square root of size
        var wind = (windAtTop ?? new Vector2(3f, 0.6f)) * tS;
        var frames = Math.Max(8, (int)MathF.Round(spec.Life * Fps / 8f) * 8);
        var u = new float[n]; var v = new float[n]; var w = new float[n];
        var d = new float[n]; var t = new float[n];
        var u2 = new float[n]; var v2 = new float[n]; var w2 = new float[n];
        var d2 = new float[n]; var t2 = new float[n];
        var rng = new Random(seed);

        // Curl noise: curl of a sum of random sine waves (analytic, so exactly divergence-free); wavelengths scale with size.
        var waves = Enumerable.Range(0, 24).Select(_ =>
        {
            var k = new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1);
            k = Vector3.Normalize(k) * (0.6f + rng.NextSingle() * rng.NextSingle() * 5f) / L;
            var a = new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1);
            return (k, a: a / (k.Length() * L), phase: rng.NextSingle() * 6.283f);
        }).ToArray();
        Vector3 Curl(Vector3 p)
        {
            var c = Vector3.Zero;
            foreach (var (k, a, ph) in waves)
                c += Vector3.Cross(k, a) * MathF.Cos(Vector3.Dot(k, p) + ph);
            return c;
        }

        var centre = new Vector3(NX * 0.5f, 0f, NZ * 0.5f) * voxel;
        // Lopsided clumps of many overlapping puffs (no filled dome to read as a box).
        var clumps = Enumerable.Range(0, 3 + rng.Next(3)).Select(_ =>
        {
            var a = rng.NextSingle() * 6.283f; var r = 1f + rng.NextSingle() * 3.2f;
            return (c: new Vector3(MathF.Cos(a) * r, 1.2f + rng.NextSingle() * 4.5f, MathF.Sin(a) * r) * L, size: (1.6f + rng.NextSingle() * 1.8f) * L);
        }).Prepend((c: new Vector3(0, 1.2f, 0) * L, size: 2.2f * L)).ToArray();
        var lobes = Enumerable.Range(0, 90 + rng.Next(40)).Select(_ =>
        {
            var cl = clumps[rng.Next(clumps.Length)];
            var o = new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1) * cl.size;
            var rel = cl.c + o; rel.Y = MathF.Max(0.5f * L, rel.Y);
            var p = centre + rel;
            var r = new Vector2(rel.X, rel.Z).Length() / L; var hgt = rel.Y / L;
            var core = 1f - Math.Clamp((r + hgt * 0.5f) / 7f, 0f, 1f);
            var heat = (1500f + core * core * 3600f + rng.NextSingle() * 500f) * spec.Fire;
            return (p, rad: (0.6f + rng.NextSingle() * rng.NextSingle() * 1.4f) * L, heat: MathF.Min(heat, TemperatureMax),
                kick: (4f + rng.NextSingle() * 8f) * tS, delay: rng.NextSingle() * 0.18f * (0.3f + hgt / 7.5f) * tS,
                dens: (0.8f + rng.NextSingle() * 0.5f) * (1f - 0.65f * core));
        }).ToArray();
        var jetCount = (int)MathF.Round((9 + rng.Next(7)) * spec.Dirt);
        var jets = Enumerable.Range(0, 15).Select(_ =>
        {
            var ang = rng.NextSingle() * 6.283f; var tilt = 0.08f + rng.NextSingle() * 0.6f;
            var dir = new Vector3(MathF.Cos(ang) * MathF.Sin(tilt), MathF.Cos(tilt), MathF.Sin(ang) * MathF.Sin(tilt));
            return (dir, speed: (26f + rng.NextSingle() * 16f) * tS, dur: (0.25f + rng.NextSingle() * 0.3f) * tS, rad: (0.45f + rng.NextSingle() * 0.45f) * L);
        }).Take(jetCount).ToArray();
        var lobeWindow = 0.08f * tS;
        var fade = Math.Max(4, NX / 6);

        var data = new byte[(long)n * 2 * frames];
        var dt = 1f / (Fps * Sub);
        var time = 0f; var massRef = 0f;
        for (var frame = 0; frame < frames; frame++)
        {
            for (var s = 0; s < Sub; s++, time += dt)
            {
                var tNow = time;
                var activeLobes = lobes.Where(l => tNow - l.delay >= 0f && tNow - l.delay <= lobeWindow).ToArray();
                var activeJets = jets.Where(j => tNow <= j.dur).ToArray();
                // 1. Sources and forces (cell-local).
                Parallel.For(0, NZ, z =>
                {
                    for (var y = 0; y < NY; y++)
                    for (var x = 0; x < NX; x++)
                    {
                        var i = I(x, y, z);
                        var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * voxel;
                        foreach (var l in activeLobes)
                        {
                            var age = tNow - l.delay;
                            var off = p - l.p; var q = off.Length() / (l.rad * (1f + age * 4f / tS));
                            if (q >= 1f) continue;
                            var q2 = q * q; var f = 1f - q2 * q2;
                            var bn = Hash(x, y, z, seed);
                            d[i] = MathF.Max(d[i], l.dens * f);
                            t[i] = MathF.Max(t[i], l.heat * f * (0.55f + 0.45f * bn));
                            var dirn = off.LengthSquared() > 1e-6f ? Vector3.Normalize(off) : Vector3.UnitY;
                            var kv = dirn * l.kick * f + new Vector3(0, 4f * tS * f, 0);
                            u[i] += (kv.X - u[i]) * 0.5f; v[i] += (kv.Y - v[i]) * 0.5f; w[i] += (kv.Z - w[i]) * 0.5f;
                        }
                        foreach (var j in activeJets)
                        {
                            var off = p - centre - new Vector3(0, 0.3f * L, 0);
                            var along = Vector3.Dot(off, j.dir);
                            if (along < 0f || along > 4.0f * L) continue;
                            var perp = (off - j.dir * along).Length();
                            if (perp > j.rad) continue;
                            var f = (1f - perp / j.rad) * Hash(x, y, z, seed + 7);
                            d[i] = MathF.Max(d[i], 1.25f * f);
                            t[i] = MathF.Max(t[i] * 0.5f, 700f * f);
                            var jv = j.dir * j.speed;
                            u[i] = jv.X; v[i] = jv.Y; w[i] = jv.Z;
                        }
                        var hot = t[i];
                        var dirt = hot < 900f ? d[i] * spec.Dirt : 0f;
                        v[i] += dt * (MathF.Min(hot, 2500f) * 0.0022f - dirt * 9f);
                        if (d[i] > 0.005f)
                        {
                            var c = Curl(p - new Vector3(0, tNow * 1.2f * tS, 0));
                            var amp = 22f * MathF.Min(1f, d[i] * 4f);
                            u[i] += dt * amp * c.X; v[i] += dt * amp * c.Y; w[i] += dt * amp * c.Z;
                        }
                        var h = MathF.Min(1f, 0.25f + y / (float)NY * 2.5f);
                        var drag = dt * 1.2f / tS;
                        u[i] += (wind.X * h - u[i]) * drag * 1.5f;
                        w[i] += (wind.Y * h - w[i]) * drag * 1.5f;
                        v[i] *= 1f - dt * 1.5f / tS; u[i] *= 1f - dt * 1.4f / tS; w[i] *= 1f - dt * 1.4f / tS;
                        if (y <= 1 && v[i] < 0f)
                        {
                            var spill = -v[i] * 0.6f;
                            var r = new Vector2(p.X - centre.X, p.Z - centre.Z);
                            if (r.LengthSquared() > 1e-4f) { r = Vector2.Normalize(r); u[i] += r.X * spill; w[i] += r.Y * spill; }
                            v[i] = 0f;
                        }
                    }
                });
                // 1b. Vorticity confinement (billows and curls that advection blurs away).
                Parallel.For(1, NZ - 1, z =>
                {
                    for (var y = 1; y < NY - 1; y++)
                    for (var x = 1; x < NX - 1; x++)
                    {
                        var i = I(x, y, z); const int sy = NX, sz = NX * NY;
                        var ox = (w[i + sy] - w[i - sy]) - (v[i + sz] - v[i - sz]);
                        var oy = (u[i + sz] - u[i - sz]) - (w[i + 1] - w[i - 1]);
                        var oz = (v[i + 1] - v[i - 1]) - (u[i + sy] - u[i - sy]);
                        u2[i] = ox; v2[i] = oy; w2[i] = oz; t2[i] = MathF.Sqrt(ox * ox + oy * oy + oz * oz);
                    }
                });
                Parallel.For(2, NZ - 2, z =>
                {
                    for (var y = 2; y < NY - 2; y++)
                    for (var x = 2; x < NX - 2; x++)
                    {
                        var i = I(x, y, z); const int sy = NX, sz = NX * NY;
                        if (d[i] < 0.01f) continue;
                        var g = new Vector3(t2[i + 1] - t2[i - 1], t2[i + sy] - t2[i - sy], t2[i + sz] - t2[i - sz]);
                        var gl = g.Length(); if (gl < 1e-5f) continue;
                        var f = Vector3.Cross(g / gl, new Vector3(u2[i], v2[i], w2[i])) * (VortEps / (2f * voxel));
                        u[i] += dt * f.X; v[i] += dt * f.Y; w[i] += dt * f.Z;
                    }
                });
                // 2. Semi-Lagrangian advection (back-trace, trilinear), cooling, slow thinning.
                Parallel.For(0, NZ, z =>
                {
                    for (var y = 0; y < NY; y++)
                    for (var x = 0; x < NX; x++)
                    {
                        var i = I(x, y, z);
                        var sx = x - dt * u[i] / voxel; var sy = y - dt * v[i] / voxel; var sz = z - dt * w[i] / voxel;
                        u2[i] = Sample(u, sx, sy, sz); v2[i] = Sample(v, sx, sy, sz); w2[i] = Sample(w, sx, sy, sz);
                        var dd = Sample(d, sx, sy, sz); var tt = Sample(t, sx, sy, sz);
                        tt *= MathF.Exp(-dt * (2.2f + tt / 1400f) / tS); // a brief flash: small charges burn out in tenths of a second
                        dd *= MathF.Exp(-dt * 0.03f);
                        if (x == 0 || y == NY - 1 || z == 0 || x == NX - 1 || z == NZ - 1) { dd *= 0.8f; tt *= 0.5f; }
                        d2[i] = dd; t2[i] = tt;
                    }
                });
                // Advection of an unprojected field leaks mass: once the sources stop, hold the total to a slow decay.
                float mass = 0; for (var i = 0; i < n; i++) mass += d2[i];
                if (tNow < 0.45f * tS) massRef = mass;
                else if (mass > 1e-3f) { massRef *= MathF.Exp(-dt * 0.08f / tS); var k = massRef / mass; for (var i = 0; i < n; i++) d2[i] = MathF.Min(DensityMax, d2[i] * k); }
                (u, u2) = (u2, u); (v, v2) = (v2, v); (w, w2) = (w2, w); (d, d2) = (d2, d); (t, t2) = (t2, t);
            }
            var off0 = (long)frame * n * 2;
            for (var i = 0; i < n; i++)
            {
                // Soft fade toward the box walls so the grid's edges never show as flat sides.
                int x = i % NX, y = i / NX % NY, z = i / (NX * NY);
                var e = MathF.Min(MathF.Min(Fade(x, NX, fade), Fade(z, NZ, fade)), MathF.Min(1f, (NY - 1 - y) / (float)fade));
                e = e * e * (3f - 2f * e);
                data[off0 + 2 * i] = (byte)Math.Clamp(d[i] * e * 2.1f / DensityMax * 255f + 0.5f, 0f, 255f); // dense, opaque lumps (the experiment read thin)
                data[off0 + 2 * i + 1] = (byte)Math.Clamp(t[i] * e / TemperatureMax * 255f + 0.5f, 0f, 255f);
            }
        }
        // Straight-edge check: share of the smoke within the fade band at the sides on the last frame.
        float sum = 0, band = 0;
        for (var i = 0; i < n; i++)
        {
            int x = i % NX, z = i / (NX * NY);
            var m = Math.Min(Math.Min(x, NX - 1 - x), Math.Min(z, NZ - 1 - z));
            sum += d[i];
            if (m < fade) band += d[i];
        }
        lock (EdgeShare)
            EdgeShare[name] = sum > 0 ? band / sum : 0f;
        return new VolumeSequence(NX, NY, NZ, frames, Fps, voxel, DensityMax, TemperatureMax, data);
    }

    static float Fade(int c, int n, int band) => Math.Clamp(MathF.Min(c, n - 1 - c) / (float)band, 0f, 1f);

    static float Hash(int x, int y, int z, int seed)
    {
        var h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(seed * 2654435761u);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65535f;
    }

    static float Sample(float[] f, float x, float y, float z)
    {
        x = Math.Clamp(x, 0f, NX - 1.001f); y = Math.Clamp(y, 0f, NY - 1.001f); z = Math.Clamp(z, 0f, NZ - 1.001f);
        int x0 = (int)x, y0 = (int)y, z0 = (int)z;
        float fx = x - x0, fy = y - y0, fz = z - z0;
        var i = I(x0, y0, z0);
        const int sy = NX, sz = NX * NY;
        var c00 = f[i] + (f[i + 1] - f[i]) * fx;
        var c10 = f[i + sy] + (f[i + sy + 1] - f[i + sy]) * fx;
        var c01 = f[i + sz] + (f[i + sz + 1] - f[i + sz]) * fx;
        var c11 = f[i + sy + sz] + (f[i + sy + sz + 1] - f[i + sy + sz]) * fx;
        var c0 = c00 + (c10 - c00) * fy; var c1 = c01 + (c11 - c01) * fy;
        return c0 + (c1 - c0) * fz;
    }
}
