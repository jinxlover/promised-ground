using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>Build 4 (C0): no two deeds share a key, and no deed takes a key the game uses outside the list, in either layout. T is direct control, O fall back, I research.</summary>
public class KeyMapTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_two_deeds_share_a_key(bool wasd)
    {
        var map = new KeyMap(wasd); var seen = new Dictionary<string, string>();
        foreach (var (deed, _, _, _) in KeyMap.All)
        {
            var key = map[deed];
            Assert.False(seen.TryGetValue(key, out var other), $"{(wasd ? "WASD" : "Classic")}: {deed} and {other} both use {key}");
            Assert.DoesNotContain(key, KeyMap.Reserved(wasd));
            seen[key] = deed;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_4_keys_are_where_the_owner_put_them(bool wasd)
    {
        var map = new KeyMap(wasd);
        Assert.Equal(("T", "O", "I", "F10"), (map["direct"], map["back"], map["research"], map["hide"]));
    }
}
