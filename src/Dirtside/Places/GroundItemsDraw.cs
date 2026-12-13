using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.1.2 (sergeant W5; B18 3.5): the men's things lying on the ground (IWar.CopyGround, asked twice a second): each pile drawn with its item's own model (tools/blender/items/build_items.py:
// assets/places/item_<name>.place), turned by its place so a pile never looks laid by a ruler. A kind whose model is missing isn't drawn. Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    private KindDraw?[] _itemDraw = []; private bool _itemsLoaded; private GroundView[] _groundNow = new GroundView[512]; private int _groundN, _groundHash; private long _groundAt = -100;

    /// <summary>The item models, once, by item number (items.json list order, from 1).</summary>
    private void LoadItems(LiveContext c)
    {
        _itemsLoaded = true; if (c.Sim is not Sim.Battle.IChanging { Data: { } d }) return; var list = d.Items.List ?? []; _itemDraw = new KindDraw?[list.Length + 1];
        for (var k = 0; k < list.Length; k++) { var file = list[k].Name; if (PlaceModel.Exists(file)) _itemDraw[k + 1] = Load(file); }
    }

    private void GroundItems(LiveContext c)
    {
        if (_war is null) return; if (!_itemsLoaded) LoadItems(c); if (_itemDraw.Length == 0) return;
        if (c.Sim.Tick - _groundAt >= 10 || c.Sim.Tick < _groundAt)
        {
            _groundAt = c.Sim.Tick; _groundN = _war.CopyGround(_groundNow); if (_groundN == _groundNow.Length && _groundNow.Length < 1 << 14) { Array.Resize(ref _groundNow, _groundNow.Length * 2); _groundN = _war.CopyGround(_groundNow); }
            var hash = _groundN; for (var i = 0; i < _groundN; i++) hash = hash * 31 + _groundNow[i].Item * 7 + (int)(_groundNow[i].X * 4) + (int)(_groundNow[i].Z * 4) * 3;
            if (hash != _groundHash) { _groundHash = hash; foreach (var k in _itemDraw) Changed(k); }
        }
        for (var i = 0; i < _groundN; i++)
        {
            ref readonly var g = ref _groundNow[i]; if (g.Item >= _itemDraw.Length || _itemDraw[g.Item] is not { } k || g.Count == 0) continue;
            var seed = ((uint)(i * 2654435761u ^ (uint)(g.X * 13) ^ (uint)(g.Z * 7)) >> 8) / 16777216f; var at = new Vector3((float)(g.X - c.OriginX), c.Sim.Ground(g.X, g.Z) + Ground.StripGround.Over(g.X, g.Z) /* v0.3.10 (v0310-picture) */, (float)(g.Z - c.OriginZ));
            Add(k, Piece(at, seed * MathF.Tau, seed));
        }
    }
}
