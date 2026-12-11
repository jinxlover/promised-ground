using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.4 contract (wave 0): the building panel's hooks for other tracks than the file's owner (v034-hand owns WarPanels.cs). v034-garrison implements MusterPanel in
// Play/WarPanels.Muster.cs with the ship panel's own Tile/MakeClicks code (so the hand's production letters reach it).
public sealed partial class WarPanels
{
    /// <summary>A standing Muster hall's part of its panel (v034-garrison): its Make tiles, its queue, its meeting point.</summary>
    partial void MusterPanel(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
}
