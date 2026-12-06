// Bakes assets/anim/thrown_<way>.wlanim (the rifleman's skeleton), and <kind>_thrown_<way>.wlanim for any man whose skeleton differs. One thread, CPU only,
// a few seconds. Usage: dotnet run --project tools/thrownbake [-- out-folder]   (default: the repository's assets/anim)
using Dirtside.Anim;
using Dirtside.Assets;

var assets = AssetFolder.Find(); var outDir = args.Length > 0 ? args[0] : Path.Combine(assets, "anim"); Directory.CreateDirectory(outDir);
string[] men = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "worker"];
Skeleton Skin(string kind) => GlbLoader.Load(Path.Combine(assets, "models", kind + ".glb")).Skeleton ?? throw new InvalidDataException($"{kind}.glb has no skin");
var shared = Skin(men[0]); var watch = System.Diagnostics.Stopwatch.StartNew();
foreach (var kind in men)
{
    var skin = kind == men[0] ? shared : Skin(kind); var same = skin.Names.SequenceEqual(shared.Names) && skin.Parents.SequenceEqual(shared.Parents);
    if (kind != men[0] && same) { Console.WriteLine($"{kind}: same skeleton as {men[0]}, uses the shared clips"); continue; }
    var stand = AnimClip.Load(Path.Combine(assets, "anim", $"{kind}_idle.wlanim")); skin.Require(stand, kind + "_idle");
    for (var way = 0; way < ThrownClips.Ways.Length; way++)
    {
        var clip = ThrownClips.Bake(skin, stand, 0.4f, way, 7 + way); var name = kind == men[0] ? clip.Name : $"{kind}_{clip.Name}"; var path = Path.Combine(outDir, name + ".wlanim");
        ThrownClips.Write(clip, path); var back = AnimClip.Load(path); skin.Require(back, path);
        Console.WriteLine($"{name}: {back.FrameCount} frames ({back.Length:F2} s), hips from {back.Root[0].Y:F2} m to {back.Root[^1].Y:F2} m");
    }
}
Console.WriteLine($"done in {watch.Elapsed.TotalSeconds:F1} s"); return 0;
