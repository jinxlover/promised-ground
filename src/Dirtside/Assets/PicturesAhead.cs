namespace Dirtside.Assets;

/// <summary>v0.3.11 (load): many pictures unpacked on every thread of the processor while the main thread sends them to the card, in the order they are given. Only so many wait unpacked at once
/// (a picture of 2048 pixels a side is 16 MB).</summary>
internal sealed class PicturesAhead : IDisposable
{
    private readonly string[] _files; private readonly Action<string, DecodedImage>? _seen; private readonly Task<DecodedImage>?[] _tasks; private readonly int _most; private int _begun, _taken; private volatile bool _stop;

    /// <param name="seen">Told of each picture on the thread that unpacked it.</param>
    public PicturesAhead(IEnumerable<string> files, Action<string, DecodedImage>? seen = null)
    {
        _files = [.. files]; _seen = seen; _tasks = new Task<DecodedImage>[_files.Length]; _most = Math.Clamp(Environment.ProcessorCount * 2, 8, 32); More();
    }

    private void More()
    {
        for (; _begun < _files.Length && _begun < _taken + _most; _begun++)
        {
            var file = _files[_begun];
            _tasks[_begun] = Task.Run(() => { if (_stop) throw new OperationCanceledException(); var image = TextureLoad.Decode(file); _seen?.Invoke(file, image); return image; });
        }
    }

    /// <summary>The next picture, waited for if it isn't ready. Throws what <see cref="TextureLoad.Decode"/> threw.</summary>
    public DecodedImage Next()
    {
        var i = _taken++; More(); var image = _tasks[i]!.GetAwaiter().GetResult(); _tasks[i] = null; return image;
    }

    /// <summary>Waits for what is still being unpacked: nobody reads on once this returns.</summary>
    public void Dispose() { _stop = true; foreach (var t in _tasks) if (t is not null) try { t.Wait(); } catch (AggregateException) { } }
}
