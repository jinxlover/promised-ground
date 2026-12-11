namespace Dirtside.Sim.Battle;

/// <summary>v0.1.4 (note 9, the owner's shared storage): war.json "storage". Ship: the room the ship gives each pooled good; Depot: what each supply depot linked to it adds
/// (and what one not linked keeps on its own). Every good has its own room, so one good can never fill the base.</summary>
public sealed partial class BattleData
{
    public StorageData Storage = new();
    public sealed record StorageData(StoreRoomData? Ship = null, StoreRoomData? Depot = null);
    /// <summary>Room by good for the pooled goods: bulk goods and guns.</summary>
    public sealed record StoreRoomData(int Iron = 200, int Copper = 200, int Coal = 200, int Food = 200, int IronOre = 200, int Steel = 100, int Howitzer = 4, int Mortar = 6, /* v0.3.4 (contract; v034-stores) */ int Stone = 200)
    {
        public int Of(Good g) => Math.Max(0, g switch { Good.Iron => Iron, Good.Copper => Copper, Good.Coal => Coal, Good.Food => Food, Good.IronOre => IronOre, Good.Steel => Steel, Good.Howitzer => Howitzer, Good.Mortar => Mortar, Good.Stone => Stone, _ => 0 });
    }
}
