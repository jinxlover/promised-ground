using Dirtside.Assets;

namespace Dirtside.Gfx;

/// <summary>
/// v0.3.11 (load): pictures of models that stay on the card between two battles. A picture that is torn down gives them here; the next one takes what it wants, by name, instead of unpacking it
/// and sending it again; what it didn't take goes once it stands (<see cref="Clear"/>). So the card never holds more than it would have, but for the moment in between, and not even then when it
/// is short of memory (MeshPass.LoadSets). It belongs to the <see cref="GpuContext"/> and goes with it. The main thread's only.
/// </summary>
public sealed class CardKeep
{
    private readonly Dictionary<string, Texture[]> _idle = [];

    public int Count => _idle.Count;
    /// <summary>The pictures of this name, the caller's own from now on, or null.</summary>
    public Texture[]? Take(string name) => _idle.Remove(name, out var had) ? had : null;
    /// <summary>Nobody draws with these now, but the next battle may.</summary>
    public void Give(string name, Texture[] pictures)
    {
        if (_idle.TryAdd(name, pictures)) return;
        foreach (var t in pictures) t.Dispose();
    }
    public void Clear()
    {
        foreach (var set in _idle.Values) foreach (var t in set) t.Dispose();
        _idle.Clear();
    }
}
