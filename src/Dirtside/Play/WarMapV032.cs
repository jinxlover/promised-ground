using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 contract (wave 0), E:/Dirtside-data/v032-prep/contract.md section 7. Owned by the contract; each track fills its hook in its own file. v032-playtest owns WarMap.cs itself.
public sealed partial class WarMap
{
    /// <summary>v032-guns (G04): our batteries', Sowers' and howitzer tanks' fire marks on the map (block, trip line, walk arrow), scaled by k; the Ours layer only. Called after AideLines.</summary>
    partial void FireLines(PlayContext c, IUi ui, IWar war, float k);
    /// <summary>v032-orbit (G01): each call on its way, an orange ring (a short stroke for a run), both sides. Called after FireLines.</summary>
    partial void CallRings(PlayContext c, IUi ui, IWar war, float k);
}
